using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Stops every tap on the screen while an animation must finish first
/// (the key flying into the chest, the chest opening...).
///
///   InputBlocker.Block(this);    // nothing can be clicked
///   InputBlocker.Unblock(this);  // clicks work again
///
/// It is an invisible full-screen picture on top of every canvas. More than one animation can
/// block at the same time: clicks come back when the last one unblocks.
/// </summary>
public static class InputBlocker
{
    private static readonly HashSet<Object> owners = new HashSet<Object>();
    private static GameObject blocker;

    public static bool IsBlocked => owners.Count > 0;

    public static void Block(Object owner)
    {
        if (owner == null)
            return;
        owners.Add(owner);
        Refresh();
    }

    public static void Unblock(Object owner)
    {
        owners.Remove(owner);
        owners.RemoveWhere(o => o == null);   // an owner destroyed without unblocking
        Refresh();
    }

    private static void Refresh()
    {
        if (owners.Count == 0)
        {
            if (blocker != null)
                blocker.SetActive(false);
            return;
        }

        if (blocker == null)
            blocker = CreateBlocker();
        blocker.SetActive(true);
    }

    private static GameObject CreateBlocker()
    {
        var go = new GameObject("Input Blocker", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        Object.DontDestroyOnLoad(go);

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // above every other canvas

        var image = new GameObject("Blocker", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(go.transform, false);
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.sizeDelta = Vector2.zero;
        image.color = new Color(0f, 0f, 0f, 0f);   // invisible, but still catches the taps
        image.raycastTarget = true;
        return go;
    }
}
