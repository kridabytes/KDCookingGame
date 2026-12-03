using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using DG.Tweening;

namespace MultiTechStudio.Cooking2D
{
/// <summary>
/// The key chest (lockObj) at the end of a truck's levels popup (Levels01..04).
///
///   - It collects the keys won in THIS truck's levels and shows "have / need"
///     (need = all keys this truck's levels give, see <see cref="TruckKeys"/>).
///   - Not full: it wiggles; tapping it opens the "Unlock New Level" popup (Find the next key).
///   - Full: it pulses; tapping it opens the chest, closes the popup and the next truck
///     unlocks on Home with its animation.
///   - Next truck already open: tapping it goes to the next truck's levels.
///   - Truck 4 (last): it only collects.
/// </summary>
public class LevelButtonMain : MonoBehaviour
{
    public bool isChest = false;

    [Tooltip("Old setting, not used by the truck chests any more (they count their own truck's keys).")]
    [SerializeField]
    private int keysNeed = 15;

    [SerializeField]
    private GameObject lockObj;

    [SerializeField]
    private TextMeshProUGUI keyTxt;

    [Tooltip("Empty space under the chest at the end of the levels scroll view, so it is fully visible.")]
    [SerializeField]
    private int chestBottomSpace = 80;

    private bool isUnlocked = true;
    private bool canUnlock = false;
    private bool opening;

    void Start()
    {
        isUnlocked = PlayerPrefs.GetInt(this.name + "Unlocked", 0) != 0;
    }

    private void OnEnable()
    {
        // Runs every time the levels popup opens, so the key count is always fresh.
        CancelInvoke(nameof(CheckUnlocked));
        Invoke(nameof(CheckUnlocked), 0.2f);
    }

    private void OnDisable()
    {
        // Switched off in the middle of the chest animation: give the clicks back.
        if (opening)
        {
            opening = false;
            InputBlocker.Unblock(this);
        }
    }

    /// <summary>Refreshes every chest (called when a levels popup opens).</summary>
    public static void RefreshAll()
    {
        foreach (LevelButtonMain btn in FindObjectsByType<LevelButtonMain>(FindObjectsSortMode.None))
            btn.RefreshLock();
    }

    // ---- Chest at the end of a levels popup (Levels01..04) ----

    /// <summary>True when lockObj is the chest at the end of a levels popup's scroll view.</summary>
    public bool IsPopupChest => lockObj != null && lockObj.GetComponentInParent<UnityEngine.UI.ScrollRect>(true) != null;

    /// <summary>The truck (0..3) whose levels popup this chest is in. -1 = not in a levels popup.</summary>
    public int Truck => lockObj != null ? TruckKeys.TruckOf(lockObj.transform) : -1;

    /// <summary>Keys this chest needs (all keys of its truck).</summary>
    public int NextNeed()
    {
        int truck = Truck;
        return truck >= 0 ? TruckKeys.NeedFor(truck) : keysNeed;
    }

    // ---- Used by KeyCollectFx (key fly animation after a level win) ----
    public int KeysNeed => NextNeed();
    public GameObject LockObj => lockObj;
    public RectTransform KeyTargetRect => lockObj != null ? lockObj.GetComponent<RectTransform>() : null;

    private int ShownKeys()
    {
        int truck = Truck;
        return truck >= 0 ? TruckKeys.ShownFor(truck) : KeyCollectFx.ShownKeys;
    }

    /// <summary>Shows "keys/need" on the chest. <paramref name="bounce"/> = a key just landed here.</summary>
    public void ShowKeyCount(bool bounce)
    {
        ShowKeyCount(ShownKeys(), bounce);
    }

    public void ShowKeyCount(int keys, bool bounce)
    {
        if (keyTxt == null)
            return;
        int need = NextNeed();
        keyTxt.text = need > 0 ? Mathf.Min(keys, need) + "/" + need : keys.ToString();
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

    /// <summary>Re-checks the chest (after the flying key has landed, or when the popup opens).</summary>
    public void RefreshLock()
    {
        CheckUnlocked();
    }

    // ---- Chest animations ----
    private const string IdleTweenId = "LockIdle";
    private const string HitTweenId = "LockHit";
    private Vector3 lockBaseScale = Vector3.one;
    private bool lockScaleSaved;

    /// <summary>Gentle wiggle while the chest waits for keys.</summary>
    private void StartLockIdle()
    {
        if (lockObj == null)
            return;
        Transform t = lockObj.transform;
        SaveLockScale();
        StopLockIdle();

        Sequence s = DOTween.Sequence().SetId(t.GetInstanceID() + IdleTweenId).SetLink(lockObj);
        s.Append(t.DOLocalRotate(new Vector3(0, 0, 6f), 0.18f).SetEase(Ease.OutSine));
        s.Append(t.DOLocalRotate(new Vector3(0, 0, -6f), 0.36f).SetEase(Ease.InOutSine));
        s.Append(t.DOLocalRotate(new Vector3(0, 0, 3f), 0.25f).SetEase(Ease.InOutSine));
        s.Append(t.DOLocalRotate(Vector3.zero, 0.2f).SetEase(Ease.InSine));
        s.AppendInterval(1.4f);
        s.SetLoops(-1);
    }

    /// <summary>Chest is full: it pulses and shakes to say "tap me".</summary>
    private void StartReadyPulse()
    {
        if (lockObj == null)
            return;
        Transform t = lockObj.transform;
        SaveLockScale();
        StopLockIdle();

        Sequence s = DOTween.Sequence().SetId(t.GetInstanceID() + IdleTweenId).SetLink(lockObj);
        s.Append(t.DOScale(lockBaseScale * 1.15f, 0.25f).SetEase(Ease.OutQuad));
        s.Join(t.DOLocalRotate(new Vector3(0, 0, 8f), 0.12f).SetEase(Ease.OutSine));
        s.Append(t.DOLocalRotate(new Vector3(0, 0, -8f), 0.2f).SetEase(Ease.InOutSine));
        s.Append(t.DOLocalRotate(Vector3.zero, 0.12f).SetEase(Ease.InSine));
        s.Join(t.DOScale(lockBaseScale, 0.25f).SetEase(Ease.InOutSine));
        s.AppendInterval(0.5f);
        s.SetLoops(-1);
    }

    private void StopLockIdle()
    {
        if (lockObj == null)
            return;
        DOTween.Kill(lockObj.transform.GetInstanceID() + IdleTweenId);
        lockObj.transform.localRotation = Quaternion.identity;
        if (lockScaleSaved)
            lockObj.transform.localScale = lockBaseScale;
    }

    private void SaveLockScale()
    {
        if (lockScaleSaved || lockObj == null)
            return;
        lockBaseScale = lockObj.transform.localScale;
        lockScaleSaved = true;
    }

    /// <summary>The chest bounces when a flying key drops into it.</summary>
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
        if (!isActiveAndEnabled || lockObj == null)
            return;

        if (IsPopupChest)
        {
            lockObj.SetActive(true);
            MakeChestFit();
            HookChestClick();
            if (opening)
                return;
            ShowKeyCount(false);

            int truck = Truck;
            bool full = truck >= 0 && TruckKeys.IsChestFull(truck);
            bool hasNext = truck >= 0 && truck + 1 < TruckKeys.TruckCount;
            bool nextOpen = hasNext && TruckKeys.IsUnlocked(truck + 1);

            if (KeyCollectFx.IsPlaying)
                StopLockIdle();               // a key is flying here: keep still
            else if (full && hasNext && !nextOpen)
                StartReadyPulse();            // tap me: opens the next truck
            else if (full || nextOpen)
                StopLockIdle();               // done
            else
                StartLockIdle();              // still collecting
            return;
        }

        // ---- Old lock (not inside a levels popup) ----
        if (!isUnlocked && keysNeed > 0)
        {
            int _keys = KeyCollectFx.ShownKeys;
            if (keyTxt != null)
                keyTxt.text = _keys + "/" + keysNeed;
            int _no = transform.childCount;
            for (int i = 0; i < _no; i++)
                transform.GetChild(i).gameObject.SetActive(false);
            lockObj.SetActive(true);
            if (!canUnlock && !KeyCollectFx.IsPlaying && keysNeed <= UiManager.TotalKey)
            {
                canUnlock = true;
                StopLockIdle();
                lockObj.transform.DOPunchRotation(new Vector3(0, 0, 10), 1).SetEase(Ease.InOutQuad).SetLoops(-1);
            }
            else if (!canUnlock)
            {
                StartLockIdle();
            }
        }
        else
        {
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
        if (opening || KeyCollectFx.IsPlaying)
            return;

        int truck = Truck;
        int need = NextNeed();
        int have = ShownKeys();
        bool hasNext = truck >= 0 && truck + 1 < TruckKeys.TruckCount;

        if (need > 0 && have < need)
        {
            // Still collecting: "Unlock New Level - you have x/y - Find".
            PlayKeyHit();
            KeyUnlockPopup.Open(have, need, lockObj.GetComponentInParent<UnityEngine.UI.ScrollRect>());
            return;
        }

        if (!hasNext)
        {
            PlayKeyHit();   // last truck: nothing more to open
            return;
        }

        if (TruckKeys.IsUnlocked(truck + 1))
        {
            // Already opened before: go to the next truck's levels.
            PlayKeyHit();
            if (UiManager.Instance != null)
                UiManager.Instance.OpenTruckLevels(truck + 1);
            return;
        }

        StartCoroutine(OpenChest(truck));
    }

    /// <summary>Chest shakes, bursts open, popup closes, the next truck unlocks on Home.</summary>
    private IEnumerator OpenChest(int truck)
    {
        opening = true;
        InputBlocker.Block(this);   // no taps until the chest animation is over
        TruckKeys.SetUnlocked(truck + 1);
        StopLockIdle();
        SaveLockScale();

        Transform t = lockObj.transform;
        DOTween.Kill(t.GetInstanceID() + HitTweenId);
        t.localScale = lockBaseScale;
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

        // 1. Build-up: the chest shakes harder and swells.
        Sequence s = DOTween.Sequence().SetId(t.GetInstanceID() + HitTweenId).SetLink(lockObj).SetUpdate(true);
        s.Append(t.DOShakeRotation(0.7f, new Vector3(0, 0, 22f), 24, 90, false));
        s.Join(t.DOScale(lockBaseScale * 1.25f, 0.7f).SetEase(Ease.InQuad));
        s.Append(t.DOScale(new Vector3(lockBaseScale.x * 1.15f, lockBaseScale.y * 0.8f, lockBaseScale.z), 0.08f));
        yield return s.WaitForCompletion();

        // 2. Burst: flash, light rays, stars, keys and confetti fly out.
        UnlockFx.ChestBurst(KeyTargetRect);
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Medium);
        Sequence pop = DOTween.Sequence().SetId(t.GetInstanceID() + HitTweenId).SetLink(lockObj).SetUpdate(true);
        pop.Append(t.DOScale(lockBaseScale * 1.55f, 0.12f).SetEase(Ease.OutQuad));
        pop.Append(t.DOScale(lockBaseScale, 0.4f).SetEase(Ease.OutElastic));
        yield return pop.WaitForCompletion();

        // 3. Let the player enjoy the burst before going back to Home.
        yield return new WaitForSecondsRealtime(0.6f);

        t.localRotation = Quaternion.identity;
        t.localScale = lockBaseScale;
        opening = false;
        InputBlocker.Unblock(this);

        // Back to Home: the new truck plays its unlock animation there.
        if (UiManager.Instance != null)
            UiManager.Instance.CloseTruckLevels(truck);
        CheckUnlocked();
    }
}
}
