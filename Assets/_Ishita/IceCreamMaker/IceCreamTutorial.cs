using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// One-time ice cream tutorial.
    ///
    /// The first level the player plays after getting ice cream (claimed or bought):
    ///  1. the first customer is already standing in the middle of the counter, with the
    ///     patience bar almost empty (10%) and the order shown;
    ///  2. the game waits (no other customers, no level clock, nothing else can be tapped);
    ///  3. a hand and "Tap the ice cream!" point at the ice cream button;
    ///  4. the ice cream flies to the customer, the bar fills up and the game goes on.
    /// </summary>
    public class IceCreamTutorial : MonoBehaviour
    {
        private const string DoneKey = "IceCreamTutorialDone";
        private const float StartFill = 0.1f;

        /// <summary>The tutorial is on screen: the level waits.</summary>
        public static bool IsRunning { get; private set; }

        /// <summary>This level starts with the tutorial: the next customer is the tutorial customer.</summary>
        public static bool IsArmed { get; private set; }

        private static IceCreamTutorial current;

        private BotMain customer;
        private bool iceCreamSent;
        private bool customerFilled;

        private RectTransform hintRoot;
        private Transform button;
        private Vector3 buttonScale;

        // ------------------------------------------------------------------ hooks

        /// <summary>LevelController.SetLevel: decide if this level starts with the tutorial.</summary>
        public static void PrepareForLevel()
        {
            IsRunning = false;
            IsArmed = PlayerPrefs.GetInt(DoneKey, 0) != 1
                && IceCreamManager.Instance != null
                && IceCreamManager.Instance.TotalStored > 0;
        }

        /// <summary>LevelController, for every new customer: the first one may be the tutorial customer.</summary>
        public static void TryTakeCustomer(BotMain bot)
        {
            if (!IsArmed || bot == null)
                return;
            IsArmed = false;
            IsRunning = true;

            bot.StartAtCounterForIceCream(StartFill);

            current = new GameObject("IceCreamTutorial").AddComponent<IceCreamTutorial>();
            current.customer = bot;
            current.StartCoroutine(current.Run());
        }

        /// <summary>IceCreamHUDController: an ice cream is on its way.</summary>
        public static void OnIceCreamSent()
        {
            if (current != null)
                current.iceCreamSent = true;
        }

        /// <summary>BotMain: the tutorial customer's bar is full.</summary>
        public static void OnCustomerFilled(BotMain bot)
        {
            if (current != null && current.customer == bot)
                current.customerFilled = true;
        }

        // ------------------------------------------------------------------ flow

        private IEnumerator Run()
        {
            // Let the customer stand at the counter and the Before Play panel go away.
            yield return null;
            yield return new WaitWhile(() => LevelManager.Instance != null && LevelManager.Instance.IsBeforePlayShowing);

            IceCreamHUDController hud = FindFirstObjectByType<IceCreamHUDController>(FindObjectsInactive.Exclude);
            if (hud == null || hud.Button == null || customer == null)
            {
                Finish(false); // no ice cream button on screen: try again another time
                yield break;
            }

            ShowHint(hud.Button);

            yield return new WaitUntil(() => iceCreamSent || customer == null);
            HideHint();

            // The ice cream flies, lands and fills the bar.
            float giveUp = Time.unscaledTime + 4f;
            yield return new WaitUntil(() => customerFilled || customer == null || Time.unscaledTime > giveUp);

            Finish(true);
        }

        private void Finish(bool done)
        {
            if (done)
            {
                PlayerPrefs.SetInt(DoneKey, 1);
                PlayerPrefs.Save();
            }
            HideHint();
            IsRunning = false;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (current != this)
                return;
            current = null;
            IsRunning = false; // e.g. the player went Home during the tutorial
        }

        // ------------------------------------------------------------------ hint look

        private void ShowHint(Button iceCreamButton)
        {
            button = iceCreamButton.transform;

            // Darken the game and light up the customer's order (the button is on a top
            // canvas, so it stays bright by itself).
            if (TutorialHighlighter.instance != null)
                TutorialHighlighter.instance.Focus(customer.uiCanvas.transform);

            // Button gently pulses.
            buttonScale = button.localScale;
            button.DOKill(true);
            button.DOScale(buttonScale * 1.12f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(button.gameObject);

            if (!GameFx.TryGetScreenPoint(button, out Vector2 buttonPos))
                return;
            float size = GameFx.ScreenHeightOf(button, 140f);

            // Own top canvas for the hand and the text, above everything.
            var canvasGo = new GameObject("IceCreamHint", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            hintRoot = (RectTransform)canvasGo.transform;

            CreateHand(buttonPos, size);
            CreateLabel(buttonPos, size);
        }

        private void CreateHand(Vector2 buttonPos, float buttonSize)
        {
            Sprite handSprite = null;
            TutorialManager tm = TutorialManager.instance;
            if (tm != null && tm.handPointer_L1 != null)
            {
                Image img = tm.handPointer_L1.GetComponentInChildren<Image>(true);
                if (img != null)
                    handSprite = img.sprite;
            }
            if (handSprite == null)
                return;

            var go = new GameObject("Hand", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(hintRoot, false);
            Image hand = go.GetComponent<Image>();
            hand.sprite = handSprite;
            hand.preserveAspect = true;
            hand.raycastTarget = false;

            RectTransform rect = hand.rectTransform;
            float size = buttonSize * 0.9f;
            rect.sizeDelta = new Vector2(size, size);

            // Rests on the button, then keeps tapping it.
            Vector3 rest = new Vector3(buttonPos.x + size * 0.25f, buttonPos.y - size * 0.35f, 0f);
            Vector3 tap = rest + new Vector3(0f, -size * 0.12f, 0f);
            rect.position = rest;
            rect.localScale = Vector3.zero;

            Sequence seq = DOTween.Sequence().SetLink(go);
            seq.Append(rect.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
            seq.AppendCallback(() =>
            {
                Sequence loop = DOTween.Sequence().SetLink(go);
                loop.Append(rect.DOMove(tap, 0.28f).SetEase(Ease.InQuad));
                loop.Join(rect.DOScale(0.88f, 0.28f));
                loop.Append(rect.DOMove(rest, 0.32f).SetEase(Ease.OutQuad));
                loop.Join(rect.DOScale(1f, 0.32f));
                loop.AppendInterval(0.25f);
                loop.SetLoops(-1);
            });
        }

        private void CreateLabel(Vector2 buttonPos, float buttonSize)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(hintRoot, false);
            Text text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = GameText.Get("tut_icecream", "Tap the ice cream!");
            text.fontStyle = FontStyle.Bold;
            text.fontSize = Mathf.RoundToInt(Mathf.Clamp(buttonSize * 0.32f, 28f, 90f));
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            go.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);

            RectTransform rect = text.rectTransform;
            rect.sizeDelta = new Vector2(Screen.width * 0.8f, text.fontSize * 1.6f);

            // Under the button when it is in the top half of the screen, above it otherwise.
            bool buttonOnTop = buttonPos.y > Screen.height * 0.5f;
            float y = buttonPos.y + (buttonOnTop ? -1f : 1f) * buttonSize * 1.1f;
            float halfWidth = rect.sizeDelta.x * 0.5f;
            float x = Mathf.Clamp(buttonPos.x, halfWidth, Screen.width - halfWidth);
            rect.position = new Vector3(x, y, 0f);

            rect.localScale = Vector3.zero;
            rect.DOScale(1f, 0.3f).SetEase(Ease.OutBack).SetLink(go);
        }

        private void HideHint()
        {
            if (button != null)
            {
                button.DOKill();
                button.localScale = buttonScale;
                button = null;
            }
            if (hintRoot != null)
            {
                Destroy(hintRoot.gameObject);
                hintRoot = null;
            }
            if (TutorialHighlighter.instance != null)
                TutorialHighlighter.instance.Hide();
        }
    }
}
