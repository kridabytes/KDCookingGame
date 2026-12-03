using System.Collections;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Key collect animation inside the levels popup (e.g. Levels01 -> Level 01 All).
///
/// When a level that gives a Key is won, the key is saved right away and remembered as
/// "pending". The next time the player opens the levels popup:
///   1. the key pops out of the button of the level that was won,
///   2. it flies to the lockObj at the end of the same scroll view, and the scroll view
///      scrolls along with the key,
///   3. the key drops into the lockObj and is destroyed, and the lock's count goes up (+1).
/// </summary>
public class KeyCollectFx : MonoBehaviour
{
    private const string PrefBtn = "KeyFx_WonLevelBtn";   // level button the key comes from
    private const string PrefAmount = "KeyFx_PendingKeys"; // keys not animated yet
    private const string PrefBefore = "KeyFx_KeysBefore";  // key count before those keys

    [Header("Timing")]
    public float popupDelay = 0.45f;         // let the popup open first
    public float focusTime = 0.3f;           // scroll to the won level
    public float popTime = 0.3f;             // key pops out of the level button
    public float hoverTime = 0.08f;          // tiny pause before it flies
    public float minFlyTime = 0.5f;
    public float maxFlyTime = 1.1f;
    public float flyTimePerScreen = 0.3f;    // extra time for each screen travelled
    public float dropTime = 0.16f;           // key drops into the lock

    [Header("Look")]
    public float keySize = 100f;
    public float cameraFollow = 14f;         // how tightly the scroll view follows the key
    public float trailEvery = 0.025f;        // ghost copies behind the flying key
    public int sortingOrder = 600;

    private static bool running;
    private static int runningShown;
    private static bool landed;   // the flying key has dropped into the chest

    // ------------------------------------------------------------------ public API

    private static bool HasPending => PlayerPrefs.GetInt(PrefAmount, 0) > 0;

    /// <summary>Key count the lock texts should show right now (old number until the key lands).</summary>
    public static int ShownKeys
    {
        get
        {
            if (running) return runningShown;
            if (HasPending) return PlayerPrefs.GetInt(PrefBefore, UiManager.TotalKey);
            return UiManager.TotalKey;
        }
    }

    /// <summary>
    /// Keys won in <paramref name="truck"/>'s levels that have not flown into its chest yet
    /// (the chest keeps showing the old number until the key lands).
    /// </summary>
    public static int PendingKeysIn(int truck)
    {
        if (!HasPending || landed)
            return 0;
        return TruckKeys.TruckOfButton(PlayerPrefs.GetInt(PrefBtn, -1)) == truck
            ? PlayerPrefs.GetInt(PrefAmount, 0)
            : 0;
    }

    /// <summary>True while a key is flying (locks must not unlock yet).</summary>
    public static bool IsPlaying => running;

    /// <summary>Called when the level is won: remembers the level button the key comes from.</summary>
    public static void RememberWonLevel(int levelIndex)
    {
        PlayerPrefs.SetInt(PrefBtn, Mathf.Max(0, levelIndex) / 3);
    }

    /// <summary>Called right after the keys were added. The animation plays when the levels popup opens.</summary>
    public static void Play(int keysBefore, int keysAdded)
    {
        if (keysAdded <= 0)
            return;
        if (!HasPending)
            PlayerPrefs.SetInt(PrefBefore, keysBefore);
        PlayerPrefs.SetInt(PrefAmount, PlayerPrefs.GetInt(PrefAmount, 0) + keysAdded);
        PlayerPrefs.Save();
    }

    /// <summary>Called by LevelButton.OnEnable: starts the animation when the won level's button is shown.</summary>
    public static void OnLevelButtonShown(LevelButton btn)
    {
        if (running || !HasPending || btn == null || LevelManager.Instance == null)
            return;

        int index = System.Array.IndexOf(LevelManager.Instance.allLevelButtons, btn);
        if (index < 0 || index != PlayerPrefs.GetInt(PrefBtn, -1))
            return;

        running = true;
        landed = false;
        runningShown = PlayerPrefs.GetInt(PrefBefore, UiManager.TotalKey);
        var runner = new GameObject("KeyCollectFx").AddComponent<KeyCollectFx>();
        InputBlocker.Block(runner);   // nothing can be clicked until the key has landed
        runner.StartCoroutine(runner.Run(btn, PlayerPrefs.GetInt(PrefAmount, 0)));
    }

    // ------------------------------------------------------------------ main flow

    private ScrollRect scroll;
    private RectTransform content;
    private RectTransform viewport;
    private bool scrollWasEnabled;
    private bool scrollHadInertia;

    private IEnumerator Run(LevelButton btn, int keysAdded)
    {
        yield return new WaitForSeconds(popupDelay);

        RectTransform source = btn != null
            ? (btn.keyImg != null ? btn.keyImg.GetComponent<RectTransform>() : btn.GetComponent<RectTransform>())
            : null;
        scroll = source != null ? source.GetComponentInParent<ScrollRect>() : null;
        LevelButtonMain lockBtn = FindLockIn(scroll, source);
        RectTransform target = lockBtn != null ? lockBtn.KeyTargetRect : null;
        Sprite keySprite = GameManager.instance != null
            ? GameManager.instance.GetRewardSprite(MultiTechStudio.Cooking2D.RewardType.Key)
            : null;
        Canvas root = RootCanvas(target);

        if (source == null || target == null || keySprite == null || root == null || !source.gameObject.scene.IsValid())
        {
            Debug.LogWarning("[KeyCollectFx] No level button / lockObj found in the levels popup, key animation skipped.");
            Finish(lockBtn);
            yield break;
        }

        // lockObj was just switched on: let the grid place it before reading positions.
        if (scroll != null && scroll.content != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        Canvas.ForceUpdateCanvases();

        TakeScrollControl();

        // Points in the scroll content's space: they stay put while the content scrolls.
        Vector3 from = ToContent(source);
        Vector3 to = ToContent(target);

        // 1. Scroll to the won level.
        yield return FocusOn(from, focusTime);

        // 2. Key pops, flies along the scroll view, drops into the lock.
        yield return FlyKey(root, keySprite, from, to);

        // 3. Count goes up.
        runningShown += keysAdded;
        OnKeyArrived(lockBtn, target, keysAdded);

        yield return new WaitForSeconds(0.6f);
        Finish(lockBtn);
    }

    private IEnumerator FlyKey(Canvas root, Sprite sprite, Vector3 from, Vector3 to)
    {
        Camera rootCam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        RectTransform key = CreateKey(root, sprite);
        Image img = key.GetComponent<Image>();

        // ---- 1. Quick pop on the level button (0 -> 1.3 -> 1) ----
        float t = 0;
        while (t < popTime + hoverTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / popTime);
            key.localScale = Vector3.one * BackOut(k);
            key.localRotation = Quaternion.Euler(0, 0, (1f - k) * -35f);
            Follow(from, Time.deltaTime);
            Place(key, root, rootCam, from);
            yield return null;
        }
        key.localScale = Vector3.one;
        key.localRotation = Quaternion.identity;

        // ---- 2. Fast smooth flight; the scroll view follows the key ----
        float flyTime = FlyTimeFor(from, to);
        Vector3 dir = to - from;
        Vector3 side = new Vector3(-dir.y, dir.x, 0).normalized;
        if (side.x < 0) side = -side; // always bow out to the same side
        float bend = Mathf.Clamp(dir.magnitude * 0.22f, 60f, 220f);
        Vector3 control = (from + to) * 0.5f + side * bend;

        t = 0;
        float trailTimer = 0;
        while (t < flyTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / flyTime);
            float e = SineInOut(k);

            Vector3 p = Bezier(from, control, to, e);
            Follow(p, Time.deltaTime);
            Place(key, root, rootCam, p);

            // a little bigger mid-flight, tilting with the curve
            key.localScale = Vector3.one * (1f + Mathf.Sin(k * Mathf.PI) * 0.25f);
            key.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(k * Mathf.PI) * -20f);

            trailTimer += Time.deltaTime;
            if (trailTimer >= trailEvery && k < 0.92f)
            {
                trailTimer = 0;
                Ghost(key, sprite);
            }
            yield return null;
        }

        // ---- 3. Into the lock: small squash, then shrink away ----
        t = 0;
        while (t < dropTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dropTime);
            Follow(to, Time.deltaTime);
            Place(key, root, rootCam, to);
            key.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, k * k);
            key.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0f, 25f, k));
            Color c = img.color;
            c.a = 1f - k * k * k;
            img.color = c;
            yield return null;
        }

        Destroy(key.gameObject);
    }

    /// <summary>Fading copy of the key left behind while it flies (soft trail).</summary>
    private void Ghost(RectTransform key, Sprite sprite)
    {
        var go = new GameObject("Key Trail", typeof(RectTransform), typeof(Image));
        go.layer = key.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(key.parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = key.sizeDelta;
        rect.position = key.position;
        rect.localRotation = key.localRotation;
        rect.localScale = key.localScale * 0.85f;

        Canvas own = go.AddComponent<Canvas>();
        own.overrideSorting = true;
        own.sortingOrder = sortingOrder - 1;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0.35f);

        Sequence s = DOTween.Sequence().SetLink(go);
        s.Append(rect.DOScale(rect.localScale * 0.4f, 0.22f).SetEase(Ease.InQuad));
        s.Join(DOTween.To(() => img.color.a, a => img.color = new Color(1f, 1f, 1f, a), 0f, 0.22f));
        s.OnComplete(() => Destroy(go));
    }

    private static float BackOut(float k)
    {
        const float c1 = 1.9f, c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private static float SineInOut(float k)
    {
        return -(Mathf.Cos(Mathf.PI * k) - 1f) / 2f;
    }

    // ------------------------------------------------------------------ arrival / finish

    private void OnKeyArrived(LevelButtonMain lockBtn, RectTransform target, int added)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

        landed = true;
        lockBtn.PlayKeyHit();
        lockBtn.ShowKeyCount(true);
        PlusText(target, added);
    }

    /// <summary>Small "+1" that floats up from the lock and fades away.</summary>
    private void PlusText(RectTransform target, int added)
    {
        Canvas root = RootCanvas(target);
        if (root == null)
            return;
        Camera rootCam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;

        var go = new GameObject("Key Plus Text", typeof(RectTransform));
        go.layer = root.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(200, 80);
        rect.position = WorldPointOnCanvas(target, root, rootCam);

        Canvas own = go.AddComponent<Canvas>();
        own.overrideSorting = true;
        own.sortingOrder = sortingOrder + 1;

        var txt = go.AddComponent<TextMeshProUGUI>();
        TMP_Text lockTxt = target.GetComponentInChildren<TMP_Text>(true);
        if (lockTxt != null)
        {
            txt.font = lockTxt.font;
            txt.fontSharedMaterial = lockTxt.fontSharedMaterial;
        }
        txt.text = "+" + added;
        txt.fontSize = 60;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = new Color(1f, 0.92f, 0.3f, 1f);
        txt.raycastTarget = false;

        float up = 110f * root.transform.lossyScale.y;
        rect.localScale = Vector3.one * 0.5f;
        Sequence s = DOTween.Sequence().SetLink(go);
        s.Append(rect.DOScale(1.2f, 0.2f).SetEase(Ease.OutBack));
        s.Join(rect.DOMove(rect.position + root.transform.up * up, 0.9f).SetEase(Ease.OutCubic));
        s.Insert(0.5f, DOTween.To(() => txt.alpha, a => txt.alpha = a, 0f, 0.4f));
        s.OnComplete(() => Destroy(go));
    }

    private void Finish(LevelButtonMain lockBtn)
    {
        PlayerPrefs.SetInt(PrefAmount, 0);
        PlayerPrefs.Save();
        running = false;
        landed = false;
        GiveScrollBack();
        InputBlocker.Unblock(this);   // animation done: clicks work again

        // Locks that now have enough keys start their unlock animation.
        foreach (LevelButtonMain btn in FindObjectsByType<LevelButtonMain>(FindObjectsSortMode.None))
            btn.RefreshLock();

        Destroy(gameObject, 1f);
    }

    private void OnDestroy()
    {
        // Popup closed / scene reloaded mid-animation: the key is shown again next time.
        running = false;
        landed = false;
        GiveScrollBack();
        InputBlocker.Unblock(this);
    }

    // ------------------------------------------------------------------ finding the lock

    /// <summary>
    /// The chest (lockObj) in the same scroll view as the won level. If the popup has more than
    /// one chest (Levels03), the first chest AFTER the won level is used.
    /// </summary>
    private static LevelButtonMain FindLockIn(ScrollRect sr, Transform source)
    {
        if (sr == null || sr.content == null)
            return null;

        int sourceIndex = SiblingIndexIn(sr.content, source);
        LevelButtonMain after = null, any = null;
        int afterIndex = int.MaxValue;

        foreach (LevelButtonMain btn in FindObjectsByType<LevelButtonMain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject lockObj = btn.LockObj;
            if (lockObj == null || !lockObj.activeInHierarchy || !lockObj.transform.IsChildOf(sr.content))
                continue;
            if (any == null)
                any = btn;
            int i = SiblingIndexIn(sr.content, lockObj.transform);
            if (i > sourceIndex && i < afterIndex)
            {
                after = btn;
                afterIndex = i;
            }
        }
        return after != null ? after : any;
    }

    /// <summary>Index of the direct child of <paramref name="content"/> that holds <paramref name="t"/>.</summary>
    private static int SiblingIndexIn(Transform content, Transform t)
    {
        while (t != null && t.parent != content)
            t = t.parent;
        return t != null ? t.GetSiblingIndex() : -1;
    }

    private static Canvas RootCanvas(Transform t)
    {
        if (t == null)
            return null;
        Canvas c = t.GetComponentInParent<Canvas>();
        return c != null ? c.rootCanvas : null;
    }

    // ------------------------------------------------------------------ scroll follow

    private void TakeScrollControl()
    {
        if (scroll == null || scroll.content == null)
        {
            scroll = null;
            return;
        }
        content = scroll.content;
        viewport = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;

        scroll.DOKill();
        content.DOKill();
        scroll.StopMovement();
        scrollWasEnabled = scroll.enabled;
        scrollHadInertia = scroll.inertia;
        scroll.inertia = false;
        // ScrollRect stays enabled so it keeps the content inside its limits.
    }

    private void GiveScrollBack()
    {
        if (scroll == null)
            return;
        scroll.enabled = scrollWasEnabled;
        scroll.inertia = scrollHadInertia;
        scroll.StopMovement();
        scroll = null;
    }

    private Vector3 ToContent(RectTransform rt)
    {
        Vector3 world = rt.TransformPoint(rt.rect.center);
        return content != null ? content.InverseTransformPoint(world) : world;
    }

    private Vector3 FromContent(Vector3 local)
    {
        return content != null ? content.TransformPoint(local) : local;
    }

    private IEnumerator FocusOn(Vector3 local, float time)
    {
        float t = 0;
        while (t < time)
        {
            t += Time.deltaTime;
            Follow(local, Time.deltaTime);
            yield return null;
        }
    }

    /// <summary>
    /// Scrolls so <paramref name="local"/> heads to the middle of the view. Uses the ScrollRect's own
    /// normalized position (0..1), so the content never goes past its top / bottom edge.
    /// </summary>
    private void Follow(Vector3 local, float dt)
    {
        if (scroll == null || content == null || viewport == null)
            return;

        scroll.velocity = Vector2.zero;
        float f = 1f - Mathf.Exp(-cameraFollow * dt);
        Rect cr = content.rect;
        Rect vr = viewport.rect;

        if (scroll.vertical)
        {
            float over = cr.height - vr.height;
            if (over > 0.5f)
            {
                float fromTop = cr.yMax - local.y;
                float want = 1f - Mathf.Clamp01((fromTop - vr.height * 0.5f) / over);
                scroll.verticalNormalizedPosition = Mathf.Lerp(scroll.verticalNormalizedPosition, want, f);
            }
        }
        if (scroll.horizontal)
        {
            float over = cr.width - vr.width;
            if (over > 0.5f)
            {
                float fromLeft = local.x - cr.xMin;
                float want = Mathf.Clamp01((fromLeft - vr.width * 0.5f) / over);
                scroll.horizontalNormalizedPosition = Mathf.Lerp(scroll.horizontalNormalizedPosition, want, f);
            }
        }
    }

    private float FlyTimeFor(Vector3 from, Vector3 to)
    {
        float screen = viewport != null ? Mathf.Max(viewport.rect.width, viewport.rect.height) : 0f;
        float screens = screen > 1f ? Vector3.Distance(from, to) / screen : 1f;
        return Mathf.Clamp(minFlyTime + screens * flyTimePerScreen, minFlyTime, maxFlyTime);
    }

    // ------------------------------------------------------------------ helpers

    private RectTransform CreateKey(Canvas root, Sprite sprite)
    {
        var go = new GameObject("Flying Key", typeof(RectTransform), typeof(Image));
        go.layer = root.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(keySize, keySize);

        Canvas own = go.AddComponent<Canvas>();
        own.overrideSorting = true;
        own.sortingOrder = sortingOrder;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return rect;
    }

    /// <summary>Puts the key (on the top canvas) over a point of the scroll content.</summary>
    private void Place(RectTransform key, Canvas root, Camera rootCam, Vector3 contentLocal)
    {
        Vector3 world = FromContent(contentLocal);
        Canvas c = content != null ? content.GetComponentInParent<Canvas>() : null;
        Camera cam = null;
        if (c != null)
        {
            Canvas r = c.rootCanvas;
            cam = r.renderMode == RenderMode.ScreenSpaceOverlay ? null : r.worldCamera;
        }
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, world);
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)root.transform, screen, rootCam, out Vector3 p))
            key.position = p;
        else
            key.position = world;
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    private static Vector3 WorldPointOnCanvas(Transform target, Canvas canvas, Camera canvasCam)
    {
        Vector3 targetWorld = target is RectTransform rt ? rt.TransformPoint(rt.rect.center) : target.position;

        Canvas targetCanvas = target.GetComponentInParent<Canvas>();
        Camera targetCam = null;
        if (targetCanvas != null)
        {
            Canvas tRoot = targetCanvas.rootCanvas;
            targetCam = tRoot.renderMode == RenderMode.ScreenSpaceOverlay ? null : tRoot.worldCamera;
        }

        Vector2 screen = RectTransformUtility.WorldToScreenPoint(targetCam, targetWorld);
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform, screen, canvasCam, out Vector3 world))
            return world;
        return targetWorld;
    }
}
