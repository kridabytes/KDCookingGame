using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// Coffee pouring from the machine's nozzle into the cup, built in code (no extra assets).
    ///
    ///   • Stream – one smooth, flowing line of coffee. Its texture scrolls down, so it looks like
    ///              liquid running, and a thin light line on it gives the gloss.
    ///              Start: the coffee falls from the nozzle down to the cup.
    ///              Stop:  the last of the coffee drops off the nozzle into the cup.
    ///   • Splash – small drops jumping where the coffee lands.
    ///   • Steam  – a few soft puffs rising from the cup.
    ///
    /// The stream is anchored inside the machine from the lower edge of the nozzle to the
    /// opening of the cup, so it starts exactly at the nozzle on every screen size.
    /// It is drawn just behind the cup, so its end disappears into the cup.
    /// </summary>
    public class CoffeePourEffect : MonoBehaviour
    {
        private const float FallTime = 0.12f;        // nozzle → cup when pouring starts
        private const float DripOffTime = 0.16f;     // last coffee falling when it stops
        private const float FlowSpeed = 3.2f;        // texture repeats per second (looks like running liquid)
        private const float WobbleSpeed = 9f;
        private const float WobbleAmount = 0.06f;    // part of the stream width

        private RectTransform stream;
        private RawImage streamImage;
        private RawImage shineImage;
        private ParticleSystem splash;
        private ParticleSystem steam;

        private float head;          // 0 = at the nozzle, 1 = reached the cup
        private float tail;          // 0 = attached to the nozzle, 1 = everything fell into the cup
        private bool pouring;
        private float flow;
        private float baseWidth;

        private static Texture2D streamTexture;
        private static Material particleMaterial;
        private static Texture2D softDot;

        /// <summary>
        /// Builds the effect inside <paramref name="machine"/>.
        /// <paramref name="drawBehind"/>: the cup; the stream is drawn just behind it (may be null).
        /// </summary>
        public static CoffeePourEffect Create(RectTransform machine, Transform drawBehind, Color coffee)
        {
            var root = new GameObject("Coffee Pour", typeof(RectTransform));
            root.layer = machine.gameObject.layer;
            var rect = (RectTransform)root.transform;
            rect.SetParent(machine, false);
            if (drawBehind != null && drawBehind.parent == machine)
                rect.SetSiblingIndex(drawBehind.GetSiblingIndex());

            var effect = root.AddComponent<CoffeePourEffect>();
            effect.Build(coffee);
            return effect;
        }

        /// <summary>
        /// Puts the stream between the nozzle and the cup. All values are parts of the machine box
        /// (0..1, 0,0 = bottom left), so it stays in place when the screen size changes.
        /// </summary>
        /// <param name="nozzle">Centre of the nozzle's lower edge.</param>
        /// <param name="cupY">Height where the coffee goes into the cup.</param>
        /// <param name="width">Stream width, as a part of the machine box width.</param>
        public void Place(Vector2 nozzle, float cupY, float width)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(nozzle.x - width * 0.5f, cupY);
            rect.anchorMax = new Vector2(nozzle.x + width * 0.5f, nozzle.y);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
            ApplyStreamShape();
        }

        public void Play()
        {
            pouring = true;
            head = 0f;
            tail = 0f;
            streamImage.enabled = shineImage.enabled = true;
            splash.Clear();
            steam.Clear();
            ApplyStreamShape();
        }

        /// <summary>Stops pouring: the coffee drops off the nozzle and the last splashes finish.</summary>
        public void Stop()
        {
            pouring = false;
            splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            steam.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public void StopAndClear()
        {
            pouring = false;
            head = 0f;
            tail = 1f;
            splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ApplyStreamShape();
        }

        private void Update()
        {
            float dt = Time.deltaTime;   // game time: freezes with the game when it is paused

            if (pouring)
            {
                if (head < 1f)
                {
                    head = Mathf.Min(1f, head + dt / FallTime);
                    if (head >= 1f)
                    {
                        // The coffee reached the cup: now it splashes.
                        splash.Play();
                        steam.Play();
                    }
                }
            }
            else if (tail < 1f)
            {
                tail = Mathf.Min(1f, tail + dt / DripOffTime);
            }

            if (tail >= 1f && !pouring)
            {
                if (streamImage.enabled)
                    ApplyStreamShape();
                return;
            }

            // Running liquid: the texture slides down and the stream breathes a little.
            flow += dt * FlowSpeed;
            float h = Mathf.Max(1f, ((RectTransform)transform).rect.height);
            float w = Mathf.Max(1f, ((RectTransform)transform).rect.width);
            float repeats = h / (w * 3f);   // keep the texture pattern in proportion to the width
            streamImage.uvRect = new Rect(0f, flow, 1f, repeats);
            shineImage.uvRect = new Rect(0f, flow * 1.3f, 1f, repeats);

            float wobble = 1f + Mathf.Sin(Time.time * WobbleSpeed) * WobbleAmount;
            stream.localScale = new Vector3(wobble, 1f, 1f);

            ApplyStreamShape();
        }

        /// <summary>The stream covers the part between its tail (top) and its head (bottom).</summary>
        private void ApplyStreamShape()
        {
            if (stream == null)
                return;

            float top = 1f - EaseIn(tail);
            float bottom = 1f - EaseIn(head);
            bool visible = top - bottom > 0.001f;
            streamImage.enabled = shineImage.enabled = visible;

            stream.anchorMin = new Vector2(0f, Mathf.Clamp01(bottom));
            stream.anchorMax = new Vector2(1f, Mathf.Clamp01(top));
            stream.offsetMin = stream.offsetMax = Vector2.zero;
        }

        // Falling speeds up (gravity).
        private static float EaseIn(float t) => t * t;

        // ------------------------------------------------------------------ building

        private void Build(Color coffee)
        {
            coffee.a = 1f;

            // ---- stream
            stream = NewUI("Stream", transform);
            streamImage = stream.gameObject.AddComponent<RawImage>();
            streamImage.texture = StreamTexture();
            streamImage.color = coffee;
            streamImage.raycastTarget = false;

            // ---- gloss: thin light line a little left of the middle
            RectTransform shine = NewUI("Shine", stream);
            shine.anchorMin = new Vector2(0.26f, 0f);
            shine.anchorMax = new Vector2(0.44f, 1f);
            shine.offsetMin = shine.offsetMax = Vector2.zero;
            shineImage = shine.gameObject.AddComponent<RawImage>();
            shineImage.texture = StreamTexture();
            Color light = Color.Lerp(coffee, Color.white, 0.55f);
            light.a = 0.55f;
            shineImage.color = light;
            shineImage.raycastTarget = false;

            // ---- splash and steam at the cup (the bottom of this rect)
            RectTransform cupPoint = NewUI("Cup Point", transform);
            cupPoint.anchorMin = cupPoint.anchorMax = new Vector2(0.5f, 0f);
            cupPoint.anchoredPosition = Vector2.zero;

            Canvas canvas = GetComponentInParent<Canvas>();
            int layerId = canvas != null ? canvas.sortingLayerID : 0;
            int order = canvas != null ? canvas.sortingOrder + 1 : 1;
            splash = MakeSplash(cupPoint, Color.Lerp(coffee, Color.white, 0.25f), layerId, order);
            steam = MakeSteam(cupPoint, layerId, order);

            StopAndClear();
        }

        /// <summary>
        /// Width of the stream in canvas pixels (for particle sizes). Call after <see cref="Place"/>
        /// once the layout is known.
        /// </summary>
        public void SetParticleScale(float streamWidthPixels)
        {
            baseWidth = Mathf.Max(4f, streamWidthPixels);
            float w = baseWidth;

            ParticleSystem.MainModule s = splash.main;
            s.startSpeed = new ParticleSystem.MinMaxCurve(w * 3.5f, w * 7f);
            s.startSize = new ParticleSystem.MinMaxCurve(w * 0.22f, w * 0.42f);
            ParticleSystem.ShapeModule sShape = splash.shape;
            sShape.radius = w * 0.35f;
            ParticleSystem.ForceOverLifetimeModule force = splash.forceOverLifetime;
            force.y = -w * 55f;

            ParticleSystem.MainModule st = steam.main;
            st.startSpeed = new ParticleSystem.MinMaxCurve(w * 1.5f, w * 2.6f);
            st.startSize = new ParticleSystem.MinMaxCurve(w * 1.1f, w * 1.7f);
            ParticleSystem.ShapeModule stShape = steam.shape;
            stShape.radius = w * 0.9f;
            ParticleSystem.VelocityOverLifetimeModule wobble = steam.velocityOverLifetime;
            wobble.x = new ParticleSystem.MinMaxCurve(-w * 0.7f, w * 0.7f);
            wobble.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            wobble.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        private ParticleSystem MakeSplash(Transform parent, Color color, int layerId, int order)
        {
            ParticleSystem ps = NewParticles("Splash", parent, layerId, order + 1);

            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.3f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 26f;

            // Up and out to both sides, then back down into the cup.
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ForceOverLifetimeModule force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.Local;
            force.x = 0f;
            force.y = -1000f;
            force.z = 0f;

            Fade(ps, 1f, 0.3f);
            return ps;
        }

        private ParticleSystem MakeSteam(Transform parent, int layerId, int order)
        {
            ParticleSystem ps = NewParticles("Steam", parent, layerId, order);

            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            main.startColor = new Color(1f, 1f, 1f, 0.28f);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 6f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.VelocityOverLifetimeModule wobble = ps.velocityOverLifetime;
            wobble.enabled = true;
            wobble.space = ParticleSystemSimulationSpace.Local;

            // Puffs grow and fade as they rise.
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            return ps;
        }

        private ParticleSystem NewParticles(string objectName, Transform parent, int layerId, int order)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;   // sizes in canvas pixels
            main.maxParticles = 120;
            main.gravityModifier = 0f;

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial();
            renderer.sortingLayerID = layerId;
            renderer.sortingOrder = order;
            renderer.alignment = ParticleSystemRenderSpace.View;
            return ps;
        }

        private static void Fade(ParticleSystem ps, float sizeFrom, float sizeTo)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, sizeFrom, 1f, sizeTo));

            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
        }

        private static RectTransform NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        // ------------------------------------------------------------------ textures

        /// <summary>
        /// White liquid texture, tinted by the image colour. Across: soft edges, a bit darker at the
        /// sides (round stream). Down: gentle light / dark bands that repeat seamlessly, so scrolling
        /// it looks like running liquid.
        /// </summary>
        private static Texture2D StreamTexture()
        {
            if (streamTexture != null)
                return streamTexture;

            const int w = 32, h = 128;
            streamTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Coffee Stream",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / h * Mathf.PI * 2f;
                float bands = 0.9f + 0.06f * Mathf.Sin(v * 2f) + 0.04f * Mathf.Sin(v * 5f + 1.3f);
                for (int x = 0; x < w; x++)
                {
                    float across = (x + 0.5f) / w * 2f - 1f;                    // -1 left .. 1 right
                    float edge = 1f - Mathf.Abs(across);                         // 0 at the sides
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 0.28f));
                    float round = Mathf.Lerp(0.72f, 1f, Mathf.Sqrt(Mathf.Clamp01(edge)));
                    float shade = Mathf.Clamp01(bands * round);
                    pixels[y * w + x] = new Color(shade, shade, shade, alpha);
                }
            }
            streamTexture.SetPixels(pixels);
            streamTexture.Apply(false, true);
            return streamTexture;
        }

        private static Material ParticleMaterial()
        {
            if (particleMaterial != null)
                return particleMaterial;

            if (softDot == null)
            {
                const int size = 64;
                softDot = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Coffee Dot",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var pixels = new Color[size * size];
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) / 0.35f));
                    }
                softDot.SetPixels(pixels);
                softDot.Apply(false, true);
            }

            // "Sprites/Default" is always in builds and uses the particle colour.
            particleMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Coffee Pour", mainTexture = softDot };
            return particleMaterial;
        }
    }
}
