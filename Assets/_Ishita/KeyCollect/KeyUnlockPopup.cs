using System.Collections;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Unlock New Level" popup, opened when the player taps the chest (lockObj) at the end of a
/// levels popup before enough keys are collected.
///
///     Unlock New Level
///     You have:  [key] 2/15
///     [ Find [key] ]
///
/// Find: closes this popup and scrolls the levels list to the player's current level, so they
/// can go and win more keys.
///
/// Built by Tools > Key Unlock > Build Popup (it is a normal scene object: move, resize and
/// restyle it freely in the scene; the script only needs the references below).
/// </summary>
public class KeyUnlockPopup : MonoBehaviour
{
    public static KeyUnlockPopup Instance { get; private set; }

    [Header("Shown / hidden with the popup animation")]
    public GameObject panel;

    [Header("Texts")]
    public Text titleText;
    public Text youHaveText;
    public Text keyCountText;
    public Text findText;

    [Header("Buttons")]
    public Button findButton;
    public Button closeButton;
    [Tooltip("Optional: tapping the dark background also closes the popup.")]
    public Button backgroundButton;

    [Header("Find")]
    public float findScrollTime = 0.6f;

    private int findTruck = -1;   // truck (0..3) of the chest that opened this popup


    private void Awake()
    {
        Instance = this;
        if (panel != null)
            panel.SetActive(false);

        if (findButton != null) findButton.onClick.AddListener(OnFind);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (backgroundButton != null) backgroundButton.onClick.AddListener(Close);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Opens the popup. <paramref name="from"/> = the levels scroll view the chest is in.</summary>
    public static void Open(int have, int need, ScrollRect from)
    {
        if (Instance == null)
            Instance = FindFirstObjectByType<KeyUnlockPopup>(FindObjectsInactive.Include);
        if (Instance == null)
        {
            Debug.LogWarning("[KeyUnlockPopup] Not in the scene. Run Tools > Key Unlock > Build Popup.");
            return;
        }
        // The levels list (its ScrollRect) always sits in Levels01, also when it shows truck 2..4,
        // so ask the popup which truck it shows; else Find always went to truck 1's levels.
        TruckLevelsPopup shared = TruckLevelsPopup.Get();
        int shownTruck = shared != null ? shared.ShownTruck : -1;
        Instance.findTruck = shownTruck >= 0 ? shownTruck
                           : from != null ? TruckKeys.TruckOf(from.transform) : -1;
        Instance.Show(have, need, from);
    }

    private void Show(int have, int need, ScrollRect from)
    {
        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        if (titleText != null) GameText.Set(titleText, "ui_unlock_new_level", "Unlock New Level");
        if (youHaveText != null) GameText.Set(youHaveText, "ui_you_have", "You have:");
        if (findText != null) GameText.Set(findText, "ui_find", "Find");
        if (keyCountText != null) keyCountText.text = have + "/" + need;

        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
        PopupAnimation.Show(panel);
    }

    public void Close()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
        PopupAnimation.Hide(panel);
    }

    // ------------------------------------------------------------------ Find

    private void OnFind()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
        PopupAnimation.Hide(panel, () => StartCoroutine(GoToCurrentLevel()));
    }

    private IEnumerator GoToCurrentLevel()
    {
        LevelButton btn = NextKeyLevelButton(findTruck);
        if (btn == null)
            yield break;
        Debug.Log($"[KeyUnlockPopup] Find -> level {System.Array.IndexOf(LevelManager.Instance.allLevelButtons, btn) + 1} " +
                  $"(level configs {string.Join(",", btn.levelNo ?? new int[0])}, done {btn.levelNoDone}/3)");

        // The current level is in another levels popup (e.g. still on truck 1): open that one.
        if (!btn.gameObject.activeInHierarchy)
        {
            GameObject popup = OpenPopupContaining(btn.transform);
            if (popup == null)
                yield break;
            yield return null;   // let the popup and its layout appear
        }

        ScrollRect scroll = btn.GetComponentInParent<ScrollRect>();
        if (scroll != null)
        {
            Canvas.ForceUpdateCanvases();
            float t = 0f;
            float start = scroll.verticalNormalizedPosition;
            float startH = scroll.horizontalNormalizedPosition;
            Vector2 want = NormalizedFor(scroll, (RectTransform)btn.transform);
            scroll.StopMovement();
            while (t < findScrollTime)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / findScrollTime);
                float e = -(Mathf.Cos(Mathf.PI * k) - 1f) / 2f;
                if (scroll.vertical) scroll.verticalNormalizedPosition = Mathf.Lerp(start, want.y, e);
                if (scroll.horizontal) scroll.horizontalNormalizedPosition = Mathf.Lerp(startH, want.x, e);
                yield return null;
            }
        }

        // Clear "here it is": the level pulses 3 times, and its key icon pops too.
        Transform look = btn.transform;
        look.DOKill(true);
        Vector3 baseScale = look.localScale;
        Sequence pulse = DOTween.Sequence().SetUpdate(true).SetLink(look.gameObject).SetTarget(look);
        for (int i = 0; i < 3; i++)
        {
            pulse.Append(look.DOScale(baseScale * 1.25f, 0.18f).SetEase(Ease.OutQuad));
            pulse.Append(look.DOScale(baseScale, 0.22f).SetEase(Ease.InOutSine));
        }
        pulse.OnKill(() => { if (look != null) look.localScale = baseScale; });

        if (btn.keyImg != null && btn.keyImg.activeInHierarchy)
        {
            Transform keyT = btn.keyImg.transform;
            keyT.DOKill(true);
            keyT.DOPunchRotation(new Vector3(0, 0, 25f), 1.1f, 8, 0.5f).SetUpdate(true);
        }
    }

    /// <summary>
    /// Where the player can win a key next: from the level the player has reached, the first
    /// level that still has a not-played part whose reward is a Key.
    /// If no level ahead gives a key, the level the player has reached.
    /// </summary>
    private static LevelButton NextKeyLevelButton(int truck = -1)
    {
        LevelManager lm = LevelManager.Instance;
        LevelButton current = CurrentLevelButton();
        if (lm == null || current == null || lm.allLevelConfigs == null)
            return current;

        // Chest of a truck: only that truck's levels can fill it.
        if (truck >= 0 && TruckKeys.TruckOf(current.transform) != truck)
        {
            LevelButton first = null;
            foreach (LevelButton b in lm.allLevelButtons)
            {
                if (b != null && TruckKeys.TruckOf(b.transform) == truck)
                {
                    first = b;
                    break;
                }
            }
            if (first != null)
                current = first;
        }

        int start = System.Array.IndexOf(lm.allLevelButtons, current);
        for (int i = Mathf.Max(0, start); i < lm.allLevelButtons.Length; i++)
        {
            LevelButton b = lm.allLevelButtons[i];
            if (b == null || b.levelNo == null)
                continue;
            if (truck >= 0 && TruckKeys.TruckOf(b.transform) != truck)
                continue;
            for (int s = Mathf.Max(0, b.levelNoDone); s < b.levelNo.Length; s++)
            {
                int config = b.levelNo[s];
                if (config >= 0 && config < lm.allLevelConfigs.Length
                    && lm.allLevelConfigs[config] != null
                    && lm.allLevelConfigs[config].rewardType == MultiTechStudio.Cooking2D.RewardType.Key)
                    return b;
            }
        }
        return current;
    }

    /// <summary>
    /// The button of the level the player plays NEXT: the first level that is not finished yet
    /// (not all of its stars done). LevelManager.LevelIndex can't be used: it keeps the level
    /// that was last opened / played, so after winning level 9 it still pointed at level 9.
    /// </summary>
    private static LevelButton CurrentLevelButton()
    {
        LevelManager lm = LevelManager.Instance;
        if (lm == null || lm.allLevelButtons == null || lm.allLevelButtons.Length == 0)
            return null;

        LevelButton last = null;
        foreach (LevelButton b in lm.allLevelButtons)
        {
            if (b == null)
                continue;
            last = b;
            int total = b.isLevelDone != null && b.isLevelDone.Length > 0 ? b.isLevelDone.Length : 3;
            if (b.levelNoDone < total)
                return b;   // first level that still has something to play
        }
        return last;        // everything finished: the last level
    }

    /// <summary>Opens the levels popup (Levels01..04) holding <paramref name="t"/> and closes the others.</summary>
    private GameObject OpenPopupContaining(Transform t)
    {
        UiManager ui = UiManager.Instance;
        if (ui == null)
            return null;

        // One popup for every truck: open it on the truck of that level.
        TruckLevelsPopup shared = TruckLevelsPopup.Get();
        int truck = TruckKeys.TruckOf(t);
        if (shared != null && truck >= 0)
        {
            ui.OpenTruckLevels(truck);
            return shared.gameObject;
        }

        GameObject[] popups = { ui.level1open, ui.level2open, ui.level3open, ui.level4open };
        GameObject found = null;
        foreach (GameObject p in popups)
        {
            if (p != null && t.IsChildOf(p.transform))
                found = p;
        }
        if (found == null)
            return null;

        foreach (GameObject p in popups)
        {
            if (p != null && p != found && p.activeSelf)
                p.SetActive(false);
        }
        found.SetActive(true);
        return found;
    }

    /// <summary>Scroll position (0..1) that puts <paramref name="target"/> in the middle of the view.</summary>
    private static Vector2 NormalizedFor(ScrollRect scroll, RectTransform target)
    {
        RectTransform content = scroll.content;
        RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        Vector3 local = content.InverseTransformPoint(target.TransformPoint(target.rect.center));
        Rect cr = content.rect, vr = view.rect;

        Vector2 result = new Vector2(scroll.horizontalNormalizedPosition, scroll.verticalNormalizedPosition);
        float overY = cr.height - vr.height;
        if (overY > 0.5f)
            result.y = 1f - Mathf.Clamp01((cr.yMax - local.y - vr.height * 0.5f) / overY);
        float overX = cr.width - vr.width;
        if (overX > 0.5f)
            result.x = Mathf.Clamp01((local.x - cr.xMin - vr.width * 0.5f) / overX);
        return result;
    }
}
