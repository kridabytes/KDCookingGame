using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Red dot on the Home ice cream button: "your ice cream is ready, come and collect it".
///
/// It shows (pops in, then pulses) as soon as the machine has made a batch the player can
/// collect, and goes away when the player collects it (IceCreamManager.IsClaimReady).
///
/// No scene setup needed: when the scene loads it finds the Home button that opens the ice cream
/// popup (UiManager.OpenIceCreemPopup) and puts itself on it. To place it by hand instead, add this
/// component to the button; the automatic one then is not added.
/// </summary>
[DisallowMultipleComponent]
public class IceCreamReadyDot : MonoBehaviour
{
    [Tooltip("Dot size as a part of the button height.")]
    [SerializeField] private float sizeOfButton = 0.3f;

    private GameObject dot;
    private bool shown;

    private void Start()
    {
        dot = MakeDot();
        shown = false;
        Refresh(false);
    }

    private void Update()
    {
        Refresh(true);
    }

    private void Refresh(bool animate)
    {
        IceCreamManager manager = IceCreamManager.Instance;
        bool ready = manager != null && manager.IsClaimReady;
        if (ready == shown || dot == null)
            return;
        shown = ready;

        Transform t = dot.transform;
        t.DOKill();

        if (ready)
        {
            dot.SetActive(true);
            t.localScale = animate ? Vector3.zero : Vector3.one;
            Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(dot);
            if (animate)
                s.Append(t.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2f));
            // Keeps pulsing until collected, so the player notices it.
            s.Append(t.DOScale(1.18f, 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
        }
        else if (animate)
        {
            t.DOScale(0f, 0.2f).SetEase(Ease.InBack).SetUpdate(true).SetLink(dot)
             .OnComplete(() => dot.SetActive(false));
        }
        else
        {
            dot.SetActive(false);
        }
    }

    private GameObject MakeDot()
    {
        var go = new GameObject("Ready Dot", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.SetAsLastSibling();   // above the icon

        float height = ((RectTransform)transform).rect.height;
        float size = height > 1f ? Mathf.Clamp(height * sizeOfButton, 26f, 56f) : 36f;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(-size * 0.35f, -size * 0.35f);

        Image image = go.GetComponent<Image>();
        image.sprite = TruckLevelsPopup.DotSprite();
        image.raycastTarget = false;   // taps still go to the button

        go.SetActive(false);
        return go;
    }

    // ------------------------------------------------------------------ automatic setup

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnStart()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Install();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

    /// <summary>Puts the dot on the outermost Home button that opens the ice cream popup.</summary>
    private static void Install()
    {
        if (FindFirstObjectByType<IceCreamReadyDot>(FindObjectsInactive.Include) != null)
            return;   // already placed (by hand or earlier)

        UiManager ui = FindFirstObjectByType<UiManager>(FindObjectsInactive.Include);
        if (ui == null || ui.allCanvas == null || ui.allCanvas.home == null)
            return;

        Button best = null;
        foreach (Button b in ui.allCanvas.home.GetComponentsInChildren<Button>(true))
        {
            if (!OpensIceCreamPopup(b))
                continue;
            if (best == null || best.transform.IsChildOf(b.transform))
                best = b;   // the icon itself, not a part inside it
        }

        if (best != null)
            best.gameObject.AddComponent<IceCreamReadyDot>();
    }

    private static bool OpensIceCreamPopup(Button button)
    {
        var onClick = button.onClick;
        for (int i = 0; i < onClick.GetPersistentEventCount(); i++)
            if (onClick.GetPersistentMethodName(i) == nameof(UiManager.OpenIceCreemPopup))
                return true;
        return false;
    }
}
