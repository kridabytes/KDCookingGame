using System;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Base for the Pause and Not Enough Boost popups.
///
/// The popup has two parts:
///   • Dim    – the dark full-screen background. It only fades, so its edges never show.
///   • Window – the popup itself. It pops in / out with <see cref="PopupAnimation"/>.
///
/// Everything runs on unscaled time, so it animates while the game is paused (timeScale 0).
/// </summary>
public abstract class AnimatedPopup : MonoBehaviour
{
    private const float DimAlpha = 0.75f;
    private const float DimFadeTime = 0.25f;

    [Header("Popup parts")]
    [SerializeField] protected Image dim;
    [SerializeField] protected GameObject window;

    public bool IsOpen { get; private set; }

    protected virtual void Awake()
    {
        if (dim != null) dim.gameObject.SetActive(false);
        if (window != null) window.SetActive(false);
    }

    protected void ShowPopup()
    {
        IsOpen = true;

        if (dim != null)
        {
            dim.DOKill();
            dim.gameObject.SetActive(true);
            dim.color = WithAlpha(dim.color, 0f);
            dim.DOFade(DimAlpha, DimFadeTime).SetUpdate(true).SetLink(dim.gameObject);
        }

        if (window != null)
            PopupAnimation.Show(window);

        Vibrate();
    }

    protected void HidePopup(Action onHidden = null)
    {
        if (!IsOpen)
        {
            onHidden?.Invoke();
            return;
        }
        IsOpen = false;

        if (dim != null)
        {
            dim.DOKill();
            dim.DOFade(0f, DimFadeTime).SetUpdate(true).SetLink(dim.gameObject)
               .OnComplete(() => dim.gameObject.SetActive(false));
        }

        if (window != null)
            PopupAnimation.Hide(window, onHidden);
        else
            onHidden?.Invoke();
    }

    protected static void Vibrate()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
    }

    /// <summary>A quick "pressed" bounce on a button or picture.</summary>
    protected static void Punch(Transform t, float strength = 0.12f)
    {
        if (t == null)
            return;
        t.DOKill(true);
        t.DOPunchScale(Vector3.one * strength, 0.3f, 6, 0.6f).SetUpdate(true).SetLink(t.gameObject);
    }

    /// <summary>Small left-right shake: "you can't do that".</summary>
    protected static void Shake(Transform t)
    {
        if (t == null)
            return;
        t.DOKill(true);
        t.DOShakePosition(0.35f, new Vector3(14f, 0f, 0f), 18, 0f).SetUpdate(true).SetLink(t.gameObject);
    }

    private static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }
}
