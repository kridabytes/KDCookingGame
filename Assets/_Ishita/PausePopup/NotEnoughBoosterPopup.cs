using System;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Not Enough Boost" popup: buy 3 of a booster for 100 diamonds.
///
/// The Home top bar (coins / diamonds) is brought in front while it is open, so the player sees what they have.
/// Not enough diamonds → the diamond shop opens. As soon as the diamonds arrive (bought or from
/// an ad) the booster is bought, the shop closes and the player is back in the Pause popup with
/// the booster picked. Closing the shop without buying just returns here.
/// </summary>
public class NotEnoughBoosterPopup : AnimatedPopup
{
    [Header("Price")]
    [SerializeField] private int diamondPrice = 100;
    [SerializeField] private int boostersPerBuy = 3;

    [Header("Booster")]
    [SerializeField] private Text titleText;
    [SerializeField] private Text boosterNameText;
    [SerializeField] private Image boosterIcon;
    [SerializeField] private Text amountText;
    [SerializeField] private Text descriptionText;

    [Header("Buttons")]
    [SerializeField] private Button buyButton;
    [SerializeField] private Text priceText;
    [SerializeField] private Button closeButton;

    [Header("Shop")]
    [Tooltip("Sort order the shop popups get while they are opened from here, so they show above this popup.")]
    [SerializeField] private int shopSortingOrder = 45;

    private BoosterType booster;
    private Action<BoosterType> onBought;
    private bool waitingForDiamonds;

    /// <summary>The popup in the scene (used by the Pause popup and the Levels01 booster buttons).</summary>
    public static NotEnoughBoosterPopup Instance { get; private set; }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    protected override void Awake()
    {
        base.Awake();
        Instance = this;

        // Popups built before used their own coins / diamonds bar; the Home top bar is shown now.
        Transform oldBar = window != null ? window.transform.Find("TopBar") : null;
        if (oldBar != null)
            Destroy(oldBar.gameObject);
        if (buyButton != null) buyButton.onClick.AddListener(OnBuy);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
    }

    /// <summary>Shows the offer for <paramref name="type"/>; <paramref name="bought"/> is called after a purchase.</summary>
    public void Open(BoosterType type, Action<BoosterType> bought)
    {
        booster = type;
        onBought = bought;
        waitingForDiamonds = false;

        BoosterData data = BoosterManager.instance != null ? BoosterManager.instance.Find(type) : null;
        if (titleText != null) titleText.text = "Not Enough Boost";
        if (boosterNameText != null) boosterNameText.text = BoosterTexts.Name(type);
        if (descriptionText != null) descriptionText.text = BoosterTexts.Description(type);
        if (amountText != null) amountText.text = "x" + boostersPerBuy;
        if (priceText != null) priceText.text = diamondPrice.ToString();
        if (boosterIcon != null)
        {
            boosterIcon.sprite = BoosterTexts.Icon(data);
            boosterIcon.preserveAspect = true;
        }

        ShowPopup();
        TopBarSpotlight.Hold(this);   // the player sees their coins and diamonds (Home > panel > Top)
        PlayIconIdle();
    }

    public void Close()
    {
        if (!IsOpen)
            return;
        waitingForDiamonds = false;
        Vibrate();
        CloseShop();
        Hide();
    }

    private void Hide(Action onHidden = null)
    {
        TopBarSpotlight.Release(this);
        HidePopup(onHidden);
    }

    private void OnDisable()
    {
        TopBarSpotlight.Release(this);
    }

    // ------------------------------------------------------------------ buying

    private void OnBuy()
    {
        Punch(buyButton.transform);
        Vibrate();

        if (UiManager.TotalDiamond >= diamondPrice)
        {
            Buy();
            return;
        }

        // Not enough diamonds: open the diamond shop and buy as soon as they arrive.
        waitingForDiamonds = true;
        Text diamonds = PersistentCanvas.instance != null ? PersistentCanvas.instance.diamondTxt : null;
        Shake(diamonds != null ? diamonds.transform.parent : null);
        OpenShop();
    }

    private void Buy()
    {
        waitingForDiamonds = false;
        Extensions.DiamondReducer(diamondPrice);
        if (BoosterManager.instance != null)
            BoosterManager.instance.UnlockGiveBooster(booster, boostersPerBuy);   // also saves to the cloud

        BoosterType bought = booster;
        Action<BoosterType> callback = onBought;
        onBought = null;

        // The booster jumps for joy, then the popup closes and the Pause popup has it picked.
        if (boosterIcon != null)
        {
            Transform t = boosterIcon.transform;
            t.DOKill(true);
            DOTween.Sequence().SetUpdate(true).SetLink(boosterIcon.gameObject)
                .Append(t.DOScale(1.3f, 0.18f).SetEase(Ease.OutQuad))
                .Join(t.DOLocalRotate(new Vector3(0, 0, 12f), 0.18f))
                .Append(t.DOScale(1f, 0.25f).SetEase(Ease.OutBack))
                .Join(t.DOLocalRotate(Vector3.zero, 0.25f))
                .AppendInterval(0.15f)
                .OnComplete(() => Hide(() => callback?.Invoke(bought)));
        }
        else
        {
            Hide(() => callback?.Invoke(bought));
        }
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        KeepShopOnTop();

        // Diamonds bought in the shop (or from its ad): finish the purchase for the player.
        if (waitingForDiamonds && UiManager.TotalDiamond >= diamondPrice)
        {
            CloseShop();
            Buy();
        }
    }

    private void PlayIconIdle()
    {
        if (boosterIcon == null)
            return;
        Transform t = boosterIcon.transform;
        t.DOKill();
        t.localScale = Vector3.one;
        t.localRotation = Quaternion.identity;
        t.DOScale(1.06f, 0.7f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
         .SetUpdate(true).SetLink(boosterIcon.gameObject);
    }

    // ------------------------------------------------------------------ diamond shop

    /// <summary>
    /// Opens the diamond shop. The shop lives on the main overlay canvas, under this popup,
    /// so it (and its "watch an ad" follow-up) is lifted above while it is used from here.
    /// </summary>
    private void OpenShop()
    {
        IAPScript shop = IAPScript.Instance;
        if (shop == null)
        {
            Debug.LogWarning("[NotEnoughBoosterPopup] No IAPScript in the scene: can't open the diamond shop.");
            waitingForDiamonds = false;
            return;
        }

        // Open first: Unity ignores overrideSorting set on an inactive canvas,
        // so lifting before opening left the shop hidden behind this popup on the first tap.
        shop.DiamondIAPClick();
        shopLifted = true;
        KeepShopOnTop();
    }

    private bool shopLifted;

    /// <summary>
    /// Shop popups that are open get lifted above this popup, and their Animators (the shop window
    /// and its Close button scale in from 0) run on real time, because the game is paused (timeScale 0).
    /// Called every frame while lifted, so the "watch an ad" popup opened later is lifted too.
    /// </summary>
    private void KeepShopOnTop()
    {
        IAPScript shop = IAPScript.Instance;
        if (!shopLifted || shop == null)
            return;
        foreach (GameObject panel in new[] { shop.iapPanel, shop.watchAdPanel })
        {
            if (panel == null || !panel.activeInHierarchy)
                continue;
            Canvas canvas = panel.GetComponent<Canvas>();
            if (canvas == null || !canvas.overrideSorting || canvas.sortingOrder != shopSortingOrder)
                LiftAbovePopup(panel, true);
            foreach (Animator animator in panel.GetComponentsInChildren<Animator>(true))
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
    }

    private void CloseShop()
    {
        shopLifted = false;
        IAPScript shop = IAPScript.Instance;
        if (shop == null)
            return;

        if (shop.iapPanel != null && shop.iapPanel.activeSelf)
            PopupAnimation.Hide(shop.iapPanel, () => LiftAbovePopup(shop.iapPanel, false));
        else
            LiftAbovePopup(shop.iapPanel, false);

        if (shop.watchAdPanel != null && shop.watchAdPanel.activeSelf)
            PopupAnimation.Hide(shop.watchAdPanel, () => LiftAbovePopup(shop.watchAdPanel, false));
        else
            LiftAbovePopup(shop.watchAdPanel, false);
    }

    private void LiftAbovePopup(GameObject shopPopup, bool lift)
    {
        if (shopPopup == null)
            return;

        Canvas canvas = shopPopup.GetComponent<Canvas>();
        if (canvas == null)
        {
            if (!lift)
                return;
            canvas = shopPopup.AddComponent<Canvas>();
        }
        if (lift && shopPopup.GetComponent<GraphicRaycaster>() == null)
            shopPopup.AddComponent<GraphicRaycaster>();

        canvas.overrideSorting = lift;
        if (lift)
            canvas.sortingOrder = shopSortingOrder;
    }
}
