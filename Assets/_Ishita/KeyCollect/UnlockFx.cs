using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Pictures and sounds used by <see cref="UnlockFx"/> (set on UiManager > Unlock Fx).</summary>
[System.Serializable]
public class UnlockFxAssets
{
    [Tooltip("Soft white round glow (tinted in code).")]
    public Texture2D glow;
    [Tooltip("White star (tinted gold in code).")]
    public Texture2D star;
    [Tooltip("Coloured star / sparkle pictures shown as they are.")]
    public Texture2D[] sparkles;
    [Tooltip("White confetti pieces (tinted in random colours).")]
    public Texture2D[] confetti;

    public AudioClip chestOpenSound;
    public AudioClip lockBreakSound;
    public AudioClip truckUnlockSound;
}

/// <summary>
/// Celebration effects for the truck unlock flow, drawn on their own top canvas so they show
/// over every popup:
///   - <see cref="ChestBurst"/>: chest opens -> flash, light rays, star ring, keys + confetti burst.
///   - <see cref="LockBreak"/>: Home lock pops -> small star / glow burst.
///   - <see cref="TruckReveal"/>: new truck -> screen flash, rotating rays, sparkles,
///     confetti rain and a "NEW TRUCK UNLOCKED!" banner.
/// Everything is made in code (no prefab needed) and cleans itself up.
/// </summary>
public class UnlockFx : MonoBehaviour
{
    private const float RefWidth = 1080f, RefHeight = 1920f;

    private static UnlockFx instance;
    private static Texture2D raysTex, glowTex;

    private RectTransform root;
    private readonly List<Piece> pieces = new List<Piece>();

    private static readonly Color Gold = new Color(1f, 0.84f, 0.25f);
    private static readonly Color[] ConfettiColors =
    {
        new Color(1f, 0.33f, 0.33f), new Color(1f, 0.78f, 0.2f), new Color(0.35f, 0.85f, 0.4f),
        new Color(0.3f, 0.65f, 1f), new Color(0.8f, 0.45f, 1f), new Color(1f, 0.55f, 0.8f),
        new Color(1f, 0.6f, 0.2f)
    };

    private class Piece
    {
        public RectTransform rt;
        public Graphic img;
        public Vector2 vel;
        public float gravity, drag, spin, life, age, scale0, scale1, swayAmp, swayFreq, swayPhase;
        public float alpha = 1f;
        public bool flip;   // confetti "flutter" (x scale flips)
    }

    // ------------------------------------------------------------------ public API

    private static UnlockFxAssets Assets => UiManager.Instance != null ? UiManager.Instance.unlockFx : null;

    /// <summary>The chest bursts open (inside the levels popup).</summary>
    public static void ChestBurst(RectTransform chest)
    {
        UnlockFx fx = Get();
        if (fx == null || chest == null)
            return;
        Vector2 p = fx.ToLocal(chest);
        UnlockFxAssets a = Assets;
        PlaySound(a != null ? a.chestOpenSound : null);

        fx.Flash(0.35f, 0.25f);
        fx.Rays(p, 620f, new Color(1f, 0.9f, 0.45f, 0.75f), 1.6f, 90f);
        fx.Glow(p, 520f, new Color(1f, 0.85f, 0.35f, 0.9f), 0.9f);
        fx.Ring(p, 60f, 260f, new Color(1f, 0.95f, 0.6f, 0.9f), 0.5f);
        fx.StarBurst(p, 16, 900f, 1.0f);
        fx.KeyBurst(p, 6);
        fx.ConfettiBurst(p, 45, 1400f);
    }

    /// <summary>The lock on a Home truck breaks away.</summary>
    public static void LockBreak(RectTransform lockRect)
    {
        UnlockFx fx = Get();
        if (fx == null || lockRect == null)
            return;
        Vector2 p = fx.ToLocal(lockRect);
        UnlockFxAssets a = Assets;
        PlaySound(a != null ? a.lockBreakSound : null);

        fx.Glow(p, 380f, new Color(1f, 1f, 1f, 0.8f), 0.45f);
        fx.Ring(p, 40f, 200f, new Color(1f, 1f, 1f, 0.8f), 0.4f);
        fx.StarBurst(p, 10, 650f, 0.7f);
    }

    /// <summary>The new truck appears on Home.</summary>
    public static void TruckReveal(RectTransform truck)
    {
        UnlockFx fx = Get();
        if (fx == null || truck == null)
            return;
        Vector2 p = fx.ToLocal(truck);
        UnlockFxAssets a = Assets;
        PlaySound(a != null ? a.truckUnlockSound : null);

        fx.Flash(0.55f, 0.4f);
        fx.Rays(p, 900f, new Color(1f, 0.92f, 0.55f, 0.7f), 3.2f, 45f);
        fx.Glow(p, 700f, new Color(1f, 0.88f, 0.4f, 0.75f), 2.2f);
        fx.Ring(p, 80f, 420f, new Color(1f, 0.95f, 0.7f, 0.85f), 0.6f);
        fx.StarBurst(p, 20, 1100f, 1.2f);
        fx.ConfettiBurst(p, 40, 1500f);
        fx.StartCoroutine(fx.ConfettiRain(2.6f, 90));
        fx.StartCoroutine(fx.Twinkles(p, 2.4f, 300f));
        fx.Banner("NEW TRUCK UNLOCKED!");
    }

    // ------------------------------------------------------------------ setup

    private static UnlockFx Get()
    {
        if (instance != null)
            return instance;

        var go = new GameObject("UnlockFx", typeof(RectTransform));
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.overrideSorting = true;
        c.sortingOrder = 900;
        CanvasScaler cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(RefWidth, RefHeight);
        cs.matchWidthOrHeight = 0.5f;
        // no GraphicRaycaster: effects never block taps

        instance = go.AddComponent<UnlockFx>();
        instance.root = (RectTransform)go.transform;
        return instance;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    /// <summary>Centre of <paramref name="target"/> in this canvas' local space.</summary>
    private Vector2 ToLocal(RectTransform target)
    {
        Canvas tc = target.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (tc != null)
        {
            Canvas r = tc.rootCanvas;
            cam = r.renderMode == RenderMode.ScreenSpaceOverlay ? null : r.worldCamera;
        }
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, target.TransformPoint(target.rect.center));
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
        return local;
    }

    private static void PlaySound(AudioClip clip)
    {
        if (clip == null || !AudioManager.IsSoundOn())
            return;
        Vector3 at = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        AudioSource.PlayClipAtPoint(clip, at, 1f);
    }

    // ------------------------------------------------------------------ building blocks

    private RawImage NewImage(string name, Texture tex, Vector2 pos, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        float aspect = tex != null && tex.height > 0 ? (float)tex.width / tex.height : 1f;
        rt.sizeDelta = new Vector2(size * aspect, size);
        var img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Image NewSpriteImage(string name, Sprite sprite, Vector2 pos, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(size, size);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private void Flash(float alpha, float time)
    {
        RawImage img = NewImage("Flash", null, Vector2.zero, 10f, new Color(1f, 1f, 1f, alpha));
        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        img.DOFade(0f, time).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(img.gameObject)
            .OnComplete(() => Destroy(img.gameObject));
    }

    private void Rays(Vector2 pos, float size, Color color, float time, float degPerSec)
    {
        RawImage img = NewImage("Rays", RaysTexture(), pos, size, new Color(color.r, color.g, color.b, 0f));
        RectTransform rt = img.rectTransform;
        rt.localScale = Vector3.one * 0.4f;
        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(img.gameObject);
        s.Append(img.DOFade(color.a, 0.25f));
        s.Join(rt.DOScale(1f, 0.45f).SetEase(Ease.OutBack));
        s.Insert(0f, rt.DOLocalRotate(new Vector3(0, 0, -degPerSec * time), time, RotateMode.FastBeyond360).SetEase(Ease.Linear));
        s.Insert(time - 0.5f, img.DOFade(0f, 0.5f));
        s.OnComplete(() => Destroy(img.gameObject));
    }

    private void Glow(Vector2 pos, float size, Color color, float time)
    {
        UnlockFxAssets a = Assets;
        Texture tex = a != null && a.glow != null ? a.glow : GlowTexture();
        RawImage img = NewImage("Glow", tex, pos, size, new Color(color.r, color.g, color.b, 0f));
        RectTransform rt = img.rectTransform;
        rt.localScale = Vector3.one * 0.3f;
        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(img.gameObject);
        s.Append(img.DOFade(color.a, 0.15f));
        s.Join(rt.DOScale(1.1f, 0.35f).SetEase(Ease.OutQuad));
        s.Append(rt.DOScale(0.9f, Mathf.Max(0.1f, time - 0.35f)).SetEase(Ease.InOutSine));
        s.Insert(Mathf.Max(0.2f, time - 0.35f), img.DOFade(0f, 0.35f));
        s.OnComplete(() => Destroy(img.gameObject));
    }

    /// <summary>Expanding ring (shock wave).</summary>
    private void Ring(Vector2 pos, float from, float to, Color color, float time)
    {
        RawImage img = NewImage("Ring", RingTexture(), pos, from * 2f, color);
        RectTransform rt = img.rectTransform;
        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(img.gameObject);
        s.Append(rt.DOSizeDelta(Vector2.one * to * 2f, time).SetEase(Ease.OutCubic));
        s.Join(img.DOFade(0f, time).SetEase(Ease.InQuad));
        s.OnComplete(() => Destroy(img.gameObject));
    }

    /// <summary>Gold stars shooting out in a ring.</summary>
    private void StarBurst(Vector2 pos, int count, float speed, float life)
    {
        UnlockFxAssets a = Assets;
        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Graphic g;
            Texture sparkle = a != null && a.sparkles != null && a.sparkles.Length > 0
                ? a.sparkles[Random.Range(0, a.sparkles.Length)] : null;
            if (sparkle != null && Random.value < 0.4f)
                g = NewImage("Sparkle", sparkle, pos, Random.Range(50f, 80f), Color.white);
            else
                g = NewImage("Star", a != null ? a.star : null, pos, Random.Range(40f, 70f),
                    Color.Lerp(Gold, Color.white, Random.Range(0f, 0.4f)));
            Add(new Piece
            {
                rt = g.rectTransform, img = g,
                vel = dir * speed * Random.Range(0.6f, 1.1f),
                gravity = -600f, drag = 2.2f, spin = Random.Range(-360f, 360f),
                life = life * Random.Range(0.8f, 1.15f), scale0 = 1.2f, scale1 = 0.2f
            });
        }
    }

    /// <summary>Keys pop out of the chest and fall away spinning.</summary>
    private void KeyBurst(Vector2 pos, int count)
    {
        Sprite key = GameManager.instance != null ? GameManager.instance.GetRewardSprite(MultiTechStudio.Cooking2D.RewardType.Key) : null;
        if (key == null)
            return;
        for (int i = 0; i < count; i++)
        {
            Image img = NewSpriteImage("Key", key, pos, Random.Range(70f, 95f));
            Add(new Piece
            {
                rt = img.rectTransform, img = img,
                vel = new Vector2(Random.Range(-650f, 650f), Random.Range(900f, 1400f)),
                gravity = -2600f, drag = 0.3f, spin = Random.Range(-540f, 540f),
                life = 1.3f, scale0 = 0.6f, scale1 = 1.1f
            });
        }
    }

    private void ConfettiBurst(Vector2 pos, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = Random.Range(20f, 160f) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Piece p = NewConfetti(pos);
            p.vel = dir * speed * Random.Range(0.45f, 1f);
            p.life = Random.Range(1.6f, 2.4f);
            Add(p);
        }
    }

    private IEnumerator ConfettiRain(float time, int count)
    {
        float top = root.rect.height * 0.5f + 60f;
        float halfW = root.rect.width * 0.5f;
        float every = time / count;
        for (int i = 0; i < count; i++)
        {
            Piece p = NewConfetti(new Vector2(Random.Range(-halfW, halfW), top));
            p.vel = new Vector2(Random.Range(-80f, 80f), Random.Range(-500f, -250f));
            p.gravity = -350f;
            p.drag = 0.6f;
            p.life = Random.Range(2.8f, 3.8f);
            Add(p);
            yield return new WaitForSecondsRealtime(every);
        }
    }

    private Piece NewConfetti(Vector2 pos)
    {
        UnlockFxAssets a = Assets;
        Texture tex = a != null && a.confetti != null && a.confetti.Length > 0
            ? a.confetti[Random.Range(0, a.confetti.Length)] : null;
        float size = tex != null ? Random.Range(38f, 60f) : Random.Range(18f, 28f);
        RawImage img = NewImage("Confetti", tex, pos, size, ConfettiColors[Random.Range(0, ConfettiColors.Length)]);
        if (tex == null)
            img.rectTransform.sizeDelta = new Vector2(size, size * 0.55f);
        img.rectTransform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        return new Piece
        {
            rt = img.rectTransform, img = img,
            gravity = -1500f, drag = 1.6f, spin = Random.Range(-420f, 420f),
            scale0 = 1f, scale1 = 1f, flip = true,
            swayAmp = Random.Range(40f, 120f), swayFreq = Random.Range(2f, 4.5f), swayPhase = Random.Range(0f, 6.3f)
        };
    }

    /// <summary>Little stars blinking around the new truck.</summary>
    private IEnumerator Twinkles(Vector2 pos, float time, float radius)
    {
        UnlockFxAssets a = Assets;
        float t = 0f;
        while (t < time)
        {
            Vector2 at = pos + Random.insideUnitCircle * radius;
            Texture sparkle = a != null && a.sparkles != null && a.sparkles.Length > 0
                ? a.sparkles[Random.Range(0, a.sparkles.Length)] : null;
            RawImage img = sparkle != null && Random.value < 0.5f
                ? NewImage("Twinkle", sparkle, at, Random.Range(40f, 70f), Color.white)
                : NewImage("Twinkle", a != null ? a.star : null, at, Random.Range(30f, 60f), Gold);
            RectTransform rt = img.rectTransform;
            rt.localScale = Vector3.zero;
            Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(img.gameObject);
            s.Append(rt.DOScale(1f, 0.2f).SetEase(Ease.OutBack));
            s.Join(rt.DOLocalRotate(new Vector3(0, 0, 90f), 0.6f, RotateMode.FastBeyond360));
            s.Append(rt.DOScale(0f, 0.25f).SetEase(Ease.InBack));
            s.OnComplete(() => Destroy(img.gameObject));

            float wait = Random.Range(0.05f, 0.12f);
            t += wait;
            yield return new WaitForSecondsRealtime(wait);
        }
    }

    /// <summary>"NEW TRUCK UNLOCKED!" pops in at the top of the screen and flies away.</summary>
    private void Banner(string text)
    {
        var go = new GameObject("Banner", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, root.rect.height * 0.22f);
        rt.sizeDelta = new Vector2(980f, 200f);

        // ribbon behind the text
        RawImage band = NewImage("Band", null, Vector2.zero, 10f, new Color(0.95f, 0.35f, 0.2f, 0.95f));
        band.rectTransform.SetParent(rt, false);
        band.rectTransform.anchoredPosition = Vector2.zero;
        band.rectTransform.sizeDelta = new Vector2(900f, 150f);
        Outline o = band.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(1f, 0.85f, 0.3f, 1f);
        o.effectDistance = new Vector2(6f, -6f);

        var txtGo = new GameObject("Text", typeof(RectTransform));
        var trt = (RectTransform)txtGo.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
        var txt = txtGo.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
            txt.font = TMP_Settings.defaultFontAsset;
        txt.text = text;
        txt.fontSize = 78;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = 40;
        txt.fontSizeMax = 78;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = Color.white;
        txt.outlineWidth = 0.25f;
        txt.outlineColor = new Color32(120, 40, 10, 255);
        txt.raycastTarget = false;

        rt.localScale = Vector3.zero;
        rt.localRotation = Quaternion.Euler(0, 0, -8f);
        Sequence s = DOTween.Sequence().SetUpdate(true).SetLink(go);
        s.AppendInterval(0.25f);
        s.Append(rt.DOScale(1.15f, 0.35f).SetEase(Ease.OutBack));
        s.Join(rt.DOLocalRotate(Vector3.zero, 0.35f).SetEase(Ease.OutBack));
        s.Append(rt.DOScale(1f, 0.15f));
        s.Append(rt.DOPunchScale(Vector3.one * 0.08f, 0.5f, 6, 0.5f));
        s.AppendInterval(1.1f);
        s.Append(rt.DOAnchorPosY(rt.anchoredPosition.y + 220f, 0.35f).SetEase(Ease.InBack));
        s.Join(rt.DOScale(0.6f, 0.35f));
        s.Join(DOTween.To(() => txt.alpha, v => { txt.alpha = v; band.color = new Color(band.color.r, band.color.g, band.color.b, v * 0.95f); }, 0f, 0.35f));
        s.OnComplete(() => Destroy(go));
    }

    // ------------------------------------------------------------------ simple particle loop

    private void Add(Piece p)
    {
        p.rt.localScale = Vector3.one * p.scale0;
        pieces.Add(p);
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Piece p = pieces[i];
            if (p.rt == null)
            {
                pieces.RemoveAt(i);
                continue;
            }

            p.age += dt;
            float k = p.life > 0f ? p.age / p.life : 1f;
            if (k >= 1f)
            {
                Destroy(p.rt.gameObject);
                pieces.RemoveAt(i);
                continue;
            }

            p.vel.y += p.gravity * dt;
            p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
            Vector2 pos = p.rt.anchoredPosition + p.vel * dt;
            if (p.swayAmp > 0f)
                pos.x += Mathf.Sin(p.age * p.swayFreq + p.swayPhase) * p.swayAmp * dt;
            p.rt.anchoredPosition = pos;
            p.rt.localRotation = Quaternion.Euler(0, 0, p.rt.localEulerAngles.z + p.spin * dt);

            float s = Mathf.Lerp(p.scale0, p.scale1, k);
            float sx = p.flip ? s * Mathf.Cos(p.age * p.swayFreq * 2f + p.swayPhase) : s;
            p.rt.localScale = new Vector3(sx, s, 1f);

            Color c = p.img.color;
            c.a = k > 0.7f ? Mathf.Lerp(1f, 0f, (k - 0.7f) / 0.3f) : 1f;
            p.img.color = c;
        }

    }

    // ------------------------------------------------------------------ made-in-code textures

    /// <summary>Sun-burst light rays, soft towards the edge.</summary>
    private static Texture2D RaysTexture()
    {
        if (raysTex != null)
            return raysTex;
        const int n = 256, rays = 14;
        raysTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * rays;
            float f = ang - Mathf.Floor(ang);                    // 0..1 inside one ray pair
            float ray = Mathf.Clamp01(1f - Mathf.Abs(f - 0.25f) * 4.5f) ;   // soft wedge
            float fade = Mathf.Clamp01(1f - r);
            fade *= fade;
            float centre = Mathf.Clamp01(1f - r * 3f) * 0.6f;   // bright middle
            float a = Mathf.Clamp01(ray * fade + centre);
            px[y * n + x] = new Color(1f, 1f, 1f, a);
        }
        raysTex.SetPixels32(px);
        raysTex.Apply(false, true);
        return raysTex;
    }

    /// <summary>Soft round glow (used when no glow picture is set).</summary>
    private static Texture2D GlowTexture()
    {
        if (glowTex != null)
            return glowTex;
        const int n = 128;
        glowTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            px[y * n + x] = new Color(1f, 1f, 1f, a * a);
        }
        glowTex.SetPixels32(px);
        glowTex.Apply(false, true);
        return glowTex;
    }

    private static Texture2D ringTex;

    /// <summary>Thin soft ring for the shock wave.</summary>
    private static Texture2D RingTexture()
    {
        if (ringTex != null)
            return ringTex;
        const int n = 128;
        ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.85f) / 0.12f);
            px[y * n + x] = new Color(1f, 1f, 1f, a);
        }
        ringTex.SetPixels32(px);
        ringTex.Apply(false, true);
        return ringTex;
    }
}
