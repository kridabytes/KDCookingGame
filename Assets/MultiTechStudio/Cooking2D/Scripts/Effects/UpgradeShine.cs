using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// "Just upgraded!" effect. When the player upgrades an item, the next level that has that
    /// item shows it with a soft white glow underneath and little sparkles rising from it for a
    /// few seconds, so the player sees what got better.
    /// </summary>
    public static class UpgradeShine
    {
        private const string Prefix = "UpgradeShine_";
        private const float Duration = 4f;
        private const float SparkleEvery = 0.45f;

        private static readonly Color GlowColor = new Color(1f, 1f, 1f, 0.75f);
        private static readonly Color Gold = new Color(1f, 0.88f, 0.4f);

        /// <summary>
        /// UpgradeManager: this item was upgraded (group = "Level1" / "Level2Shared").
        /// The same type has two upgrades: <paramref name="isMaking"/> = the machine (stove,
        /// plates, juice machine), otherwise the food itself (meat, fish, toppings, juice glass).
        /// </summary>
        public static void Remember(string group, ObjectType type, bool isMaking)
        {
            PlayerPrefs.SetInt(Key(group, type, isMaking), 1);
            PlayerPrefs.Save();
        }

        private static string Key(string group, ObjectType type, bool isMaking)
        {
            return Prefix + group + "_" + type + (isMaking ? "_Machine" : "_Food");
        }

        /// <summary>LevelManager, when a level starts: shine the upgraded items that are in it.</summary>
        public static void PlayForLevel(LevelController level, string group)
        {
            if (level != null && !string.IsNullOrEmpty(group))
                level.StartCoroutine(Run(level, group));
        }

        private static IEnumerator Run(LevelController level, string group)
        {
            // After the Before Play panel, so the player is looking at the counter.
            yield return null;
            yield return new WaitWhile(() => LevelManager.Instance != null && LevelManager.Instance.IsBeforePlayShowing);
            yield return new WaitForSeconds(0.2f);

            List<Transform> items = new List<Transform>();
            foreach (ObjectType type in System.Enum.GetValues(typeof(ObjectType)))
            {
                foreach (bool isMaking in new[] { true, false })
                {
                    string key = Key(group, type, isMaking);
                    if (PlayerPrefs.GetInt(key, 0) != 1)
                        continue;

                    int before = items.Count;
                    if (isMaking)
                        AddMachines(level, type, items);
                    else
                        AddFood(level, type, items);
                    if (items.Count > before)
                        PlayerPrefs.DeleteKey(key); // shown once; an item not in this level waits for one that has it
                }
            }
            if (items.Count == 0)
                yield break;
            PlayerPrefs.Save();

            // One glow under each item.
            List<Image> glows = new List<Image>();
            foreach (Transform item in items)
                glows.Add(CreateGlow());

            float time = 0f;
            float nextSparkle = 0f;
            while (time < Duration)
            {
                float fadeOut = Mathf.Clamp01((Duration - time) / 0.5f);
                float fadeIn = Mathf.Clamp01(time / 0.3f);
                float pulse = 0.8f + 0.2f * Mathf.Sin(time * 6f);
                bool sparkle = time >= nextSparkle;

                for (int i = 0; i < items.Count; i++)
                {
                    Transform item = items[i];
                    Image glow = glows[i];
                    Rect picture = default;
                    bool visible = item != null && item.gameObject.activeInHierarchy && TryGetPictureRect(item, out picture);
                    glow.enabled = visible;
                    if (!visible)
                        continue;

                    // Soft glow right under the picture (on the counter where the item stands).
                    float width = picture.width;
                    glow.rectTransform.position = new Vector2(picture.center.x, picture.yMin + picture.height * 0.08f);
                    glow.rectTransform.sizeDelta = new Vector2(width * 1.1f, width * 0.3f) * pulse;
                    Color c = GlowColor;
                    c.a *= fadeIn * fadeOut;
                    glow.color = c;

                    // Sparkles pop out of the item itself, not below it.
                    if (sparkle)
                    {
                        float s = GameFx.Scale;
                        Vector2 from = new Vector2(
                            picture.center.x + Random.Range(-0.35f, 0.35f) * picture.width,
                            picture.yMin + Random.Range(0.25f, 0.75f) * picture.height);
                        GameFx.Stars(from, 3, Color.white, Gold, 50f * s, 120f * s, 16f * s, 28f * s, 0.6f, 0.9f, gravity: 300f * s);
                    }
                }

                if (sparkle)
                    nextSparkle += SparkleEvery;
                time += Time.deltaTime;
                yield return null;
            }

            foreach (Image glow in glows)
                if (glow != null)
                    Object.Destroy(glow.gameObject);
        }

        private static Image CreateGlow()
        {
            var go = new GameObject("UpgradeGlow", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(GameFx.Layer, false);
            go.transform.SetAsFirstSibling(); // under the sparkles
            Image img = go.GetComponent<Image>();
            img.sprite = GameFx.Circle;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            return img;
        }

        /// <summary>
        /// Where the item's picture really is on the screen, in pixels.
        /// The item's box is often much bigger than its picture (tall click area, empty space),
        /// so the box is not used: the picture that is drawn is.
        /// </summary>
        private static bool TryGetPictureRect(Transform item, out Rect screenRect)
        {
            screenRect = default;
            Image picture = PictureOf(item);
            RectTransform rect = picture != null ? picture.rectTransform : item as RectTransform;
            if (rect == null)
            {
                // Not UI: a small box around its point.
                if (!GameFx.TryGetScreenPoint(item, out Vector2 point))
                    return false;
                float size = 120f * GameFx.Scale;
                screenRect = new Rect(point.x - size * 0.5f, point.y - size * 0.5f, size, size);
                return true;
            }

            Rect local = DrawnArea(picture, rect.rect);
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            if (canvas == null)
                return false;
            Canvas root = canvas.rootCanvas;
            Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : (root.worldCamera != null ? root.worldCamera : Camera.main);

            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(local.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(local.max));
            screenRect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            return screenRect.width > 1f && screenRect.height > 1f;
        }

        /// <summary>The item's own picture, or else its biggest visible child picture.</summary>
        private static Image PictureOf(Transform item)
        {
            Image own = item.GetComponent<Image>();
            if (own != null && own.enabled && own.sprite != null)
                return own;

            Image best = null;
            float bestSize = 0f;
            foreach (Image img in item.GetComponentsInChildren<Image>())
            {
                if (!img.enabled || img.sprite == null)
                    continue;
                float size = img.rectTransform.rect.width * img.rectTransform.rect.height;
                if (size > bestSize)
                {
                    best = img;
                    bestSize = size;
                }
            }
            return best;
        }

        /// <summary>Part of the box the sprite covers (a "preserve aspect" picture leaves empty bands).</summary>
        private static Rect DrawnArea(Image picture, Rect box)
        {
            if (picture == null || picture.sprite == null || !picture.preserveAspect || box.height <= 0f)
                return box;

            float aspect = picture.sprite.rect.width / picture.sprite.rect.height;
            Vector2 size = box.width / box.height > aspect
                ? new Vector2(box.height * aspect, box.height)
                : new Vector2(box.width, box.width / aspect);
            return new Rect(box.center - size * 0.5f, size);
        }

        // ------------------------------------------------------------------ item -> objects on the counter

        /// <summary>Machine upgrades ("Stove", "Dishes", "Juice Machine"): the machines themselves.</summary>
        private static void AddMachines(LevelController lc, ObjectType type, List<Transform> into)
        {
            switch (type)
            {
                case ObjectType.CoockedBase1: Add(lc.coockedBases, into); break;
                case ObjectType.CoockedBase2: Add(lc.coockedBases2, into); break;
                case ObjectType.MainDish1: Add(lc.mainDishes, into); break;
                case ObjectType.MainDish2: Add(lc.mainDishes2, into); break;
                case ObjectType.JuiceMachine1: Add(lc.juiceMachines, into); break;
                case ObjectType.JuiceMachine2: Add(lc.juiceMachines2, into); break;
                default: AddFood(lc, type, into); break;
            }
        }

        /// <summary>
        /// Food upgrades ("Meat", "Tomato", "Juice Glass"...): where that food is on the counter.
        /// The meat / fish upgrade is the cooked base, which the player picks from its raw tray.
        /// </summary>
        private static void AddFood(LevelController lc, ObjectType type, List<Transform> into)
        {
            switch (type)
            {
                case ObjectType.PickBase1:
                case ObjectType.CoockedBase1: Add(lc.pickBases, into); break;
                case ObjectType.PickBase2:
                case ObjectType.CoockedBase2: Add(lc.pickBases2, into); break;
                case ObjectType.MainDish1: Add(lc.mainDishes, into); break;
                case ObjectType.MainDish2: Add(lc.mainDishes2, into); break;
                case ObjectType.Topping1: Add(lc.topping1, into); break;
                case ObjectType.Topping2: Add(lc.topping2, into); break;
                case ObjectType.Topping3: Add(lc.topping3, into); break;
                case ObjectType.Topping4: Add(lc.topping4, into); break;
                case ObjectType.Topping5: Add(lc.topping5, into); break;
                case ObjectType.JuiceMachine1: AddGlasses(lc.juiceMachines, into); break;
                case ObjectType.JuiceMachine2: AddGlasses(lc.juiceMachines2, into); break;
                case ObjectType.GarlicBread: Add(lc.garlicbreadObjects, into); break;
                case ObjectType.Pizza: Add(lc.pizzaobjects, into); Add(new[] { lc.ovenCooker }, into); break;
                case ObjectType.PizzaPlate: Add(lc.allDishes, into); break;
                case ObjectType.onion: Add(lc.onionObjects, into); break;
                case ObjectType.Capsicum: Add(lc.capsicumObjects, into); break;
                case ObjectType.Olive: Add(lc.oliveObjects, into); break;
                case ObjectType.mushroom: Add(lc.mushroomObjects, into); break;
                case ObjectType.CapCake: Add(lc.cupcakeobjects, into); Add(new[] { lc.cupcakeCooker }, into); break;
                case ObjectType.CupcakePlate: Add(lc.cupCakeallDishes, into); break;
            }
        }

        /// <summary>"Juice Glass" upgrade: the glass on each juice machine (the machine if no glass shows).</summary>
        private static void AddGlasses(JuiceMachine[] machines, List<Transform> into)
        {
            if (machines == null)
                return;
            foreach (JuiceMachine machine in machines)
            {
                if (machine == null || !machine.gameObject.activeInHierarchy)
                    continue;
                Transform glass = machine.GetHintGlass();
                Transform item = glass != null ? glass : machine.transform;
                if (!into.Contains(item))
                    into.Add(item);
            }
        }

        private static void Add<T>(T[] objects, List<Transform> into) where T : Component
        {
            if (objects == null)
                return;
            foreach (T obj in objects)
                if (obj != null && obj.gameObject.activeInHierarchy && !into.Contains(obj.transform))
                    into.Add(obj.transform);
        }
    }
}
