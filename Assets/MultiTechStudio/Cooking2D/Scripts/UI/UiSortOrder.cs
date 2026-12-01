using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// Draws a UI panel with its own sort order. Everything in the Play canvas is drawn at
    /// order 0, while every customer's order bubble has its own canvas at order 1, so the
    /// bubbles used to cover the Goal panel. This lifts the panel above them.
    /// </summary>
    public class UiSortOrder : MonoBehaviour
    {
        [Tooltip("Customers' order bubbles use 1 and the counter 5; the Before Play panel uses 10 and hints 40.")]
        public int sortingOrder = 8;

        private void OnEnable()
        {
            Apply();
        }

        public void Apply()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null)
                canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;

            // A canvas of its own needs its own raycaster, or its buttons stop working.
            if (GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();
        }
    }
}
