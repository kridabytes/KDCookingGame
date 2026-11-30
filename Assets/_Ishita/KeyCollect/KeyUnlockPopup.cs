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
        LevelButton btn = CurrentLevelButton();
        if (btn == null)
            yield break;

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

        // Small bounce so the eye finds the level.
        Transform look = btn.transform;
        look.DOComplete();
        look.DOPunchScale(Vector3.one * 0.2f, 0.5f, 6, 0.6f).SetUpdate(true);
    }

    /// <summary>The map button of the level the player plays next.</summary>
    private static LevelButton CurrentLevelButton()
    {
        LevelManager lm = LevelManager.Instance;
        if (lm == null || lm.allLevelButtons == null || lm.allLevelButtons.Length == 0)
            return null;
        int index = Mathf.Clamp(LevelManager.LevelIndex / 3, 0, lm.allLevelButtons.Length - 1);
        return lm.allLevelButtons[index];
    }

    /// <summary>Opens the levels popup (Levels01..04) holding <paramref name="t"/> and closes the others.</summary>
    private GameObject OpenPopupContaining(Transform t)
    {
        UiManager ui = UiManager.Instance;
        if (ui == null)
            return null;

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
