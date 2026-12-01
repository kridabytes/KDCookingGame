using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// Keeps customers' order bubbles out from under the Goal panel at the top of the screen.
    /// The Goal panel is screen UI and the bubbles stand in the world above the customers, so
    /// how close they come depends on the screen shape: on some phones the panel covered the
    /// order. When a bubble appears it is measured on screen and, if it reaches the panel,
    /// moved down just enough to be fully visible.
    /// </summary>
    public static class GoalUiSpace
    {
        /// <summary>Gap kept between the panel and a bubble, in screen pixels.</summary>
        private const float GapPixels = 6f;

        private static RectTransform goalUi;

        /// <summary>Called by TargetManager with the Goal panel of the Play screen.</summary>
        public static void Register(RectTransform goal)
        {
            goalUi = goal;
        }

        /// <summary>
        /// Moves <paramref name="bubble"/> down when it overlaps the Goal panel.
        /// <paramref name="restLocalPos"/> is its normal position (so it never drifts lower and lower).
        /// </summary>
        public static void KeepBelowGoal(Transform bubble, Vector3 restLocalPos)
        {
            if (bubble == null)
                return;
            bubble.localPosition = restLocalPos;

            if (goalUi == null || !goalUi.gameObject.activeInHierarchy)
                return;

            Canvas.ForceUpdateCanvases();

            Rect goal;
            if (!ScreenRect(goalUi, CameraOf(goalUi), out goal))
                return;

            Camera bubbleCam = CameraOf(bubble);
            Rect bubbleRect;
            if (bubbleCam == null || !ScreenRect(bubble, bubbleCam, out bubbleRect))
                return;

            bool sideBySide = bubbleRect.xMax <= goal.xMin || bubbleRect.xMin >= goal.xMax;
            float overlap = bubbleRect.yMax - (goal.yMin - GapPixels);
            if (sideBySide || overlap <= 0f)
                return;

            // Screen pixels -> world distance at the bubble's depth.
            Vector3 screen = bubbleCam.WorldToScreenPoint(bubble.position);
            Vector3 lowered = bubbleCam.ScreenToWorldPoint(new Vector3(screen.x, screen.y - overlap, screen.z));
            bubble.position += lowered - bubble.position;
        }

        /// <summary>Screen rectangle around every visible picture inside <paramref name="root"/>.</summary>
        private static bool ScreenRect(Transform root, Camera cam, out Rect rect)
        {
            bool any = false;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            Vector3[] corners = new Vector3[4];

            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.enabled || g.color.a <= 0.01f)
                    continue;
                g.rectTransform.GetWorldCorners(corners);
                foreach (Vector3 c in corners)
                {
                    Vector2 p = cam != null ? (Vector2)cam.WorldToScreenPoint(c) : (Vector2)c;
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                any = true;
            }

            rect = any ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : default;
            return any;
        }

        /// <summary>The camera that draws this UI (null for a screen overlay canvas).</summary>
        private static Camera CameraOf(Transform t)
        {
            Canvas canvas = t.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                Canvas root = canvas.rootCanvas;
                if (root.renderMode == RenderMode.ScreenSpaceOverlay)
                    return null;
                if (root.worldCamera != null)
                    return root.worldCamera;
            }

            // A world canvas without a camera set: the camera that draws its layer.
            Camera best = null;
            int layerBit = 1 << t.gameObject.layer;
            foreach (Camera cam in Camera.allCameras)
                if ((cam.cullingMask & layerBit) != 0 && (best == null || cam.depth > best.depth))
                    best = cam;
            return best != null ? best : Camera.main;
        }
    }
}
