using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using DG.Tweening;

namespace MultiTechStudio.Cooking2D
{
public class LevelButtonMain : MonoBehaviour
{
    public bool isChest = false;

    [SerializeField]
    private int keysNeed = 15;

    [SerializeField]
    private GameObject lockObj;

    [SerializeField]
    private TextMeshProUGUI keyTxt;

    private bool isUnlocked = true;
    private bool canUnlock = false;

    // Start is called before the first frame update
    void Start()
    {
          
            isUnlocked = PlayerPrefs.GetInt(this.name + "Unlocked", 0) == 0 ? false : true;
    }

    private void OnEnable()
    {
        // Runs every time the levels popup opens, so the key count is always fresh.
        CancelInvoke(nameof(CheckUnlocked));
        Invoke(nameof(CheckUnlocked), 0.2f);
    }

    [Tooltip("Empty space under the chest at the end of the levels scroll view, so it is fully visible.")]
    [SerializeField]
    private int chestBottomSpace = 80;

    // ---- Chest at the end of a levels popup (Levels01..04) ----

    /// <summary>
    /// True when lockObj is the chest at the end of a levels popup's scroll view.
    /// That chest collects the keys for the NEXT truck and shows "keys / next truck's need".
    /// </summary>
    public bool IsPopupChest => lockObj != null && lockObj.GetComponentInParent<UnityEngine.UI.ScrollRect>(true) != null;

    /// <summary>Keys the next truck needs (the smallest keysNeed bigger than this one's). 0 = last truck.</summary>
    public int NextNeed()
    {
        int best = 0;
        foreach (LevelButtonMain btn in FindObjectsByType<LevelButtonMain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (btn.keysNeed <= keysNeed)
                continue;
            if (best == 0 || btn.keysNeed < best)
                best = btn.keysNeed;
        }
        return best;
    }

    // ---- Used by KeyCollectFx (key fly animation after a level win) ----
    public int KeysNeed => keysNeed;
    public GameObject LockObj => lockObj;
    public RectTransform KeyTargetRect => lockObj != null ? lockObj.GetComponent<RectTransform>() : null;

    /// <summary>Shows "keys/need" on the lock. <paramref name="bounce"/> = the key just landed here.</summary>
    public void ShowKeyCount(int keys, bool bounce)
    {
        if (keyTxt == null)
            return;
        int need = IsPopupChest ? NextNeed() : keysNeed;
        if (need > 0)
            keyTxt.text = keys + "/" + need;
        else
            keyTxt.text = keys.ToString();
        if (bounce)
        {
            keyTxt.transform.DOComplete();
            keyTxt.transform.DOPunchScale(Vector3.one * 0.3f, 0.35f, 6, 0.6f);
            Color baseColor = keyTxt.color;
            keyTxt.DOKill();
            keyTxt.color = new Color(0.45f, 1f, 0.45f, baseColor.a);
            DOTween.To(() => keyTxt.color, c => keyTxt.color = c, baseColor, 0.4f)
                .SetDelay(0.15f).SetTarget(keyTxt).SetLink(keyTxt.gameObject)
                .OnKill(() => keyTxt.color = baseColor);
        }
    }

    /// <summary>Re-checks the lock after the flying key has landed.</summary>
    public void RefreshLock()
    {
        CheckUnlocked();
    }

    // ---- Lock animations ----
    private const string IdleTweenId = "LockIdle";
    private const string HitTweenId = "LockHit";
    private Vector3 lockBaseScale = Vector3.one;
    private bool lockScaleSaved;

    /// <summary>Gentle wiggle while the lock waits for keys (plays all the time).</summary>
    private void StartLockIdle()
    {
        if (lockObj == null || canUnlock)
            return;
        Transform t = lockObj.transform;
        SaveLockScale();
        DOTween.Kill(t.GetInstanceID() + IdleTweenId);

        t.localRotation = Quaternion.identity;
        Sequence s = DOTween.Sequence().SetId(t.GetInstanceID() + IdleTweenId).SetLink(lockObj);
        s.Append(t.DOLocalRotate(new Vector3(0, 0, 6f), 0.18f).SetEase(Ease.OutSine));
        s.Append(t.DOLocalRotate(new Vector3(0, 0, -6f), 0.36f).SetEase(Ease.InOutSine));
        s.Append(t.DOLocalRotate(new Vector3(0, 0, 3f), 0.25f).SetEase(Ease.InOutSine));
        s.Append(t.DOLocalRotate(Vector3.zero, 0.2f).SetEase(Ease.InSine));
        s.AppendInterval(1.4f);
        s.SetLoops(-1);
    }

    private void StopLockIdle()
    {
        if (lockObj == null)
            return;
        DOTween.Kill(lockObj.transform.GetInstanceID() + IdleTweenId);
        lockObj.transform.localRotation = Quaternion.identity;
    }

    private void SaveLockScale()
    {
        if (lockScaleSaved || lockObj == null)
            return;
        lockBaseScale = lockObj.transform.localScale;
        lockScaleSaved = true;
    }

    /// <summary>The lock bounces when a flying key drops into it.</summary>
    public void PlayKeyHit()
    {
        if (lockObj == null)
            return;
        Transform t = lockObj.transform;
        SaveLockScale();
        DOTween.Kill(t.GetInstanceID() + HitTweenId);
        t.localScale = lockBaseScale;

        Sequence s = DOTween.Sequence().SetId(t.GetInstanceID() + HitTweenId).SetLink(lockObj);
        s.Append(t.DOScale(new Vector3(lockBaseScale.x * 1.22f, lockBaseScale.y * 0.85f, lockBaseScale.z), 0.08f).SetEase(Ease.OutQuad));
        s.Append(t.DOScale(new Vector3(lockBaseScale.x * 0.9f, lockBaseScale.y * 1.15f, lockBaseScale.z), 0.12f).SetEase(Ease.OutQuad));
        s.Append(t.DOScale(lockBaseScale, 0.35f).SetEase(Ease.OutElastic));
        s.OnKill(() => { if (t != null) t.localScale = lockBaseScale; });
    }

    private void CheckUnlocked()
    {
        if (IsPopupChest)
        {
            // Chest at the end of a levels popup: always visible, gently wiggling,
            // and shows the keys collected for the next truck.
            lockObj.SetActive(true);
            MakeChestFit();
            HookChestClick();
            ShowKeyCount(KeyCollectFx.ShownKeys, false);
            StartLockIdle();
            return;
        }

        if (!isUnlocked && keysNeed > 0)//keysNeed > UiManager.TotalKey)
        {
            int _keys = KeyCollectFx.ShownKeys; // old number while a key is still flying here
            keyTxt.text = _keys + "/" + keysNeed;
            int _no = transform.childCount;
            for (int i = 0; i < _no; i++)
            {
                transform.GetChild(i).gameObject.SetActive(false);
            }
            lockObj.SetActive(true);
            if (!canUnlock && !KeyCollectFx.IsPlaying && keysNeed <= UiManager.TotalKey)
            {
                canUnlock = true;
                StopLockIdle();
                UnlockAnimation();
            }
            else if (!canUnlock)
            {
                StartLockIdle();
            }
        }
        else
        {
            //GameManager.instance.upgradeManager.SetAllUnlock(LevelManager.Instance.allLevelConfigs[keysNeed]);
            lockObj.SetActive(false);
        }
    }

    /// <summary>
    /// Keeps the chest inside the scroll view: clipped by its mask (no drawing outside the popup)
    /// and with enough space under it so it is fully visible when scrolled to the bottom.
    /// </summary>
    private void MakeChestFit()
    {
        foreach (UnityEngine.UI.MaskableGraphic g in lockObj.GetComponentsInChildren<UnityEngine.UI.MaskableGraphic>(true))
            g.maskable = true;

        var grid = lockObj.transform.parent != null ? lockObj.transform.parent.GetComponent<UnityEngine.UI.LayoutGroup>() : null;
        if (grid != null && grid.padding.bottom < chestBottomSpace)
        {
            grid.padding.bottom = chestBottomSpace;
            UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)grid.transform);
        }
    }

    private bool chestClickHooked;

    /// <summary>Tapping the chest before all keys are collected opens the "Unlock New Level" popup.</summary>
    private void HookChestClick()
    {
        if (chestClickHooked || lockObj == null)
            return;
        chestClickHooked = true;

        bool any = false;
        foreach (UnityEngine.UI.Button b in lockObj.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            if (b.name.Contains("Upgrade"))
                continue; // the Upgrade button keeps its own job
            b.onClick.AddListener(OnChestClicked);
            any = true;
        }

        if (!any)
        {
            // No button on the chest yet: make the chest picture itself tappable.
            var graphic = lockObj.GetComponentInChildren<UnityEngine.UI.Graphic>(true);
            var button = lockObj.AddComponent<UnityEngine.UI.Button>();
            button.transition = UnityEngine.UI.Selectable.Transition.None;
            if (graphic != null)
            {
                graphic.raycastTarget = true;
                button.targetGraphic = graphic;
            }
            button.onClick.AddListener(OnChestClicked);
        }
    }

    private void OnChestClicked()
    {
        int need = NextNeed();
        int have = KeyCollectFx.ShownKeys;
        if (need <= 0 || have >= need)
            return;

        PlayKeyHit();
        KeyUnlockPopup.Open(have, need, lockObj.GetComponentInParent<UnityEngine.UI.ScrollRect>());
    }

    private void SetUnLocked()
    {
        StopLockIdle();
        lockObj.transform.DOKill();
        int _no = transform.childCount;
        for (int i = 0; i < _no; i++)
        {
            transform.GetChild(i).gameObject.SetActive(true);
        }
        lockObj.SetActive(false);
        Extensions.DiamondAdder(keysNeed);
    }

    private void UnlockAnimation()
    {
        // if (isChest)
        lockObj.transform.DOPunchRotation(new Vector3(0, 0, 10), 1).SetEase(Ease.InOutQuad).SetLoops(-1);
        GameManager.instance.uiAnimationManager.KeyToTransformAnimation(lockObj.transform.GetComponent<RectTransform>());
        // GameManager.instance.uiAnimationManager.KeyToTransformAnimation(lockObj.transform.GetComponent<RectTransform>(), () => SetUnLocked());
    }

    public void OnMouseDown()
    {
        if (canUnlock)
        {
            PlayerPrefs.SetInt(this.name + "Unlocked", 1);
            isUnlocked = true;
            SetUnLocked();
        }
    }
}
}
