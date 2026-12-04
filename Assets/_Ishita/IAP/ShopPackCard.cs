using System;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One shop card (prefab: Resources/ShopPackCard). The shop clones it for every pack of the
/// open tab (Coins, Diamond, Booster, Bundles) and calls <see cref="Setup"/>.
/// The card shows only what the pack gives: coins and/or diamonds and/or the 5 boosters.
/// </summary>
public class ShopPackCard : MonoBehaviour
{
    public Image background;
    public Text title;

    [Header("Currency rows (first = main, second = used when a pack has coins AND diamonds)")]
    public Image mainIcon;
    public Text mainAmount;
    public Image secondIcon;
    public Text secondAmount;

    [Header("Booster rows: Combo Extender, Helping Hand, Double Profit, Super Cooker, Instant Cook")]
    public GameObject[] boosterRows;
    public Image[] boosterIcons;
    public TMPro.TMP_Text[] boosterAmounts;

    [Header("Buy")]
    public Button buyButton;
    public Text priceText;

    [Header("Sprites")]
    public Sprite coinSprite;
    public Sprite diamondSprite;

    /// <summary>Booster type of each row in <see cref="boosterRows"/>.</summary>
    public static readonly BoosterType[] RowTypes =
    {
        BoosterType.ComboExtender, BoosterType.HelpingHand, BoosterType.DoubleProfit,
        BoosterType.SuperCooker, BoosterType.InstantCook
    };

    public ConsumbleItem Pack { get; private set; }

    // Where the prefab puts things (Setup moves them, so it always starts from these).
    private bool saved;
    private Vector2 mainIconPos, mainAmountPos;
    private Vector2[] rowPos;

    private void Save()
    {
        if (saved) return;
        saved = true;
        if (mainIcon != null) mainIconPos = mainIcon.rectTransform.anchoredPosition;
        if (mainAmount != null) mainAmountPos = mainAmount.rectTransform.anchoredPosition;
        rowPos = new Vector2[boosterRows != null ? boosterRows.Length : 0];
        for (int i = 0; i < rowPos.Length; i++)
            if (boosterRows[i] != null)
                rowPos[i] = ((RectTransform)boosterRows[i].transform).anchoredPosition;
    }

    /// <param name="titleText">Title shown on top (already localized).</param>
    /// <param name="price">Price label on the buy button.</param>
    /// <param name="onBuy">Runs when the buy button is tapped.</param>
    public void Setup(ConsumbleItem pack, string titleText, string price, Action<ShopPackCard> onBuy)
    {
        Save();
        Pack = pack;
        name = pack.id;

        if (title != null) title.text = titleText;
        if (priceText != null) priceText.text = price;

        bool coins = pack.rewardCoins > 0;
        bool diamonds = pack.rewardDiamonds > 0;
        bool boosters = pack.boosterAmount > 0;

        // ---- Coins / diamonds
        // main row = coins if there are coins, else diamonds; second row = diamonds when both.
        SetRow(mainIcon, mainAmount, coins || diamonds,
            coins ? coinSprite : diamondSprite, coins ? pack.rewardCoins : pack.rewardDiamonds);
        SetRow(secondIcon, secondAmount, coins && diamonds, diamondSprite, pack.rewardDiamonds);

        if (coins && diamonds)
        {
            float top = boosters ? 85f : 55f, gap = boosters ? 50f : 90f, s = boosters ? 0.8f : 1.1f;
            Place(mainIcon, mainAmount, top, s);
            Place(secondIcon, secondAmount, top - gap, s);
        }
        else if (coins || diamonds)
        {
            if (boosters) Place(mainIcon, mainAmount, mainIconPos.y, 1f);
            else Place(mainIcon, mainAmount, 10f, 1.25f, 1.25f); // only one thing: show it big
        }

        // ---- Boosters: "×N" of every booster. No coins/diamonds: the rows move up into the free space.
        float shift = coins || diamonds ? 0f : 60f;
        for (int i = 0; boosterRows != null && i < boosterRows.Length; i++)
        {
            if (boosterRows[i] == null) continue;
            boosterRows[i].SetActive(boosters);
            ((RectTransform)boosterRows[i].transform).anchoredPosition = rowPos[i] + new Vector2(0f, shift);
            if (boosterAmounts != null && i < boosterAmounts.Length && boosterAmounts[i] != null)
                boosterAmounts[i].text = "×" + pack.boosterAmount;
        }

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => onBuy?.Invoke(this));
        }
    }

    private static void SetRow(Image icon, Text amount, bool on, Sprite sprite, int value)
    {
        if (icon != null)
        {
            icon.gameObject.SetActive(on);
            if (on && sprite != null) { icon.sprite = sprite; icon.preserveAspect = true; }
        }
        if (amount != null)
        {
            amount.gameObject.SetActive(on);
            if (on) amount.text = value.ToString("N0");
        }
    }

    private void Place(Image icon, Text amount, float y, float scale, float spread = 1f)
    {
        if (icon != null)
        {
            icon.rectTransform.anchoredPosition = new Vector2(mainIconPos.x * spread, y);
            icon.transform.localScale = Vector3.one * scale;
        }
        if (amount != null)
        {
            amount.rectTransform.anchoredPosition = new Vector2(mainAmountPos.x * spread, y);
            amount.transform.localScale = Vector3.one * scale;
        }
    }

    /// <summary>The booster pictures and the "from" spot of each, for the fly-to-Play animation.</summary>
    public Sprite BoosterSprite(int row)
    {
        return boosterIcons != null && row < boosterIcons.Length && boosterIcons[row] != null
            ? boosterIcons[row].sprite : null;
    }

    /// <summary>Soft pop-in when the list opens (cards come in one after another).</summary>
    public void PlayEntrance(float delay)
    {
        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        transform.DOKill();
        group.DOKill();
        group.alpha = 0f;
        transform.localScale = Vector3.one * 0.85f;
        group.DOFade(1f, 0.25f).SetDelay(delay).SetUpdate(true).SetLink(gameObject);
        transform.DOScale(1f, 0.35f).SetDelay(delay).SetEase(Ease.OutBack, 1.6f).SetUpdate(true).SetLink(gameObject);
    }

    /// <summary>Little "pressed" bounce on the buy button.</summary>
    public void PunchBuy()
    {
        if (buyButton == null) return;
        Transform t = buyButton.transform;
        t.DOKill(true);
        t.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6, 0.6f).SetUpdate(true).SetLink(t.gameObject);
    }
}
