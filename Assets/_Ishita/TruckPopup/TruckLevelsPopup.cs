using System.Collections.Generic;
using DG.Tweening;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ONE levels popup for every truck (it sits on Levels01).
///
/// Three tabs at the top:
///   Levels      - the truck's level buttons. Tapping a level shows, beside it, the rewards for
///                 passing it and, below, its goals. Nothing tapped yet = the truck's last level.
///   Ingredients - upgrades of the food (meat, toppings, base...).
///   Tools       - upgrades of the plates, stove, juice / coffee machine and glasses.
/// The selected tab shows its "on" picture. Ingredients / Tools get a red dot when something
/// in them can be upgraded with the coins the player has.
///
/// Only the content changes per truck: the level buttons (and chest) of that truck are moved
/// into the list, and the upgrade items of that truck are shown. The level buttons of trucks
/// 2-4 still live in Levels02..04 in the scene; the popup borrows them while that truck is open.
/// </summary>
public class TruckLevelsPopup : MonoBehaviour
{
    [Header("Tabs")]
    [SerializeField] private Button levelsTab;
    [SerializeField] private Button ingredientsTab;
    [SerializeField] private Button toolsTab;
    [SerializeField] private Sprite levelsTabOn;
    [SerializeField] private Sprite levelsTabOff;
    [SerializeField] private Sprite kitchenTabOn;
    [SerializeField] private Sprite kitchenTabOff;

    [Header("Pages")]
    [Tooltip("Level 01 All: level list, rewards, goals, boosters and Play.")]
    [SerializeField] private GameObject levelsPage;
    [Tooltip("All Objects: the upgrade items and the panel beside them.")]
    [SerializeField] private GameObject itemsPage;

    [Header("Levels")]
    [Tooltip("The Content of each truck's level list (Levels01..04), in truck order. " +
             "Their level buttons and chest are shown in the list of this popup.")]
    [SerializeField] private Transform[] truckLevelLists = new Transform[4];
    [SerializeField] private ScrollRect levelsScroll;
    [SerializeField] private Button playButton;

    [Header("Selected level")]
    [SerializeField] private InfoBox rewards;
    [SerializeField] private InfoBox goals;

    /// <summary>A title text and a row of slots (picture + text). The first slot is copied when more are needed.</summary>
    [System.Serializable]
    public class InfoBox
    {
        public Text title;
        public Transform slots;
        [System.NonSerialized] public List<GameObject> made;
    }

    private enum Page { Levels, Ingredients, Tools }

    private static TruckLevelsPopup instance;

    private bool ready;
    private int currentTruck = -1;
    private Page page = Page.Levels;
    private LevelButton selectedLevel;
    private List<Transform>[] truckItems;
    private readonly Dictionary<Transform, int> truckOfItem = new Dictionary<Transform, int>();
    private Transform parked;
    private GameObject ingredientsDot;
    private GameObject toolsDot;

    // ------------------------------------------------------------------ finding the popup

    /// <summary>The shared popup (on UiManager.level1open), or null if the scene still has one popup per truck.</summary>
    public static TruckLevelsPopup Get()
    {
        if (instance == null && UiManager.Instance != null && UiManager.Instance.level1open != null)
            instance = UiManager.Instance.level1open.GetComponent<TruckLevelsPopup>();
        if (instance != null)
            instance.Init();
        return instance;
    }

    /// <summary>Truck (0..3) whose levels the popup shows now, -1 when it is closed.</summary>
    public int ShownTruck => isActiveAndEnabled ? currentTruck : -1;

    /// <summary>Truck (0..3) of a level button or chest, -1 if it is not one of them.</summary>
    public int TruckOfItem(Transform t)
    {
        Init();
        for (Transform p = t; p != null; p = p.parent)
        {
            if (truckOfItem.TryGetValue(p, out int truck))
                return truck;
        }
        return -1;
    }

    private void Init()
    {
        if (ready)
            return;
        ready = true;
        instance = this;

        // Hidden place for the level buttons of the trucks that are not shown.
        parked = new GameObject("Parked Levels", typeof(RectTransform)).transform;
        parked.SetParent(transform, false);
        parked.gameObject.SetActive(false);

        // Remember which truck every level button / chest belongs to (before any is moved).
        truckItems = new List<Transform>[truckLevelLists.Length];
        for (int truck = 0; truck < truckLevelLists.Length; truck++)
        {
            truckItems[truck] = new List<Transform>();
            if (truckLevelLists[truck] == null)
                continue;
            foreach (Transform item in truckLevelLists[truck])
            {
                truckItems[truck].Add(item);
                truckOfItem[item] = truck;
            }
        }

        if (levelsTab != null) levelsTab.onClick.AddListener(() => OnTab(Page.Levels));
        if (ingredientsTab != null) ingredientsTab.onClick.AddListener(() => OnTab(Page.Ingredients));
        if (toolsTab != null) toolsTab.onClick.AddListener(() => OnTab(Page.Tools));
        if (playButton != null) playButton.onClick.AddListener(OnPlay);

        ingredientsDot = MakeRedDot(ingredientsTab);
        toolsDot = MakeRedDot(toolsTab);
    }

    private void OnEnable()
    {
        if (UpgradeManager.Instance != null)
            UpgradeManager.Instance.Upgraded += RefreshDots;
    }

    private void OnDisable()
    {
        if (UpgradeManager.Instance != null)
            UpgradeManager.Instance.Upgraded -= RefreshDots;
    }

    // ------------------------------------------------------------------ open

    /// <summary>Opens the popup for <paramref name="truck"/> (0..3) on the Levels tab.</summary>
    public void Open(int truck)
    {
        Init();
        currentTruck = Mathf.Clamp(truck, 0, truckItems.Length - 1);
        ShowLevelsOf(currentTruck);
        gameObject.SetActive(true);

        ShowPage(Page.Levels);
        SelectLevel(DefaultLevel(), false);
    }

    /// <summary>Puts the level buttons (and chest) of <paramref name="truck"/> in the list, parks the others.</summary>
    private void ShowLevelsOf(int truck)
    {
        Transform list = levelsScroll != null && levelsScroll.content != null ? levelsScroll.content : truckLevelLists[0];
        for (int i = 0; i < truckItems.Length; i++)
        {
            if (i == truck)
                continue;
            foreach (Transform item in truckItems[i])
                if (item != null && item.parent != parked)
                    item.SetParent(parked, false);
        }
        foreach (Transform item in truckItems[truck])
        {
            if (item == null)
                continue;
            if (item.parent != list)
                item.SetParent(list, false);
            item.SetAsLastSibling();   // keeps the scene order: levels first, chest at the end
        }

        if (levelsScroll != null)
        {
            levelsScroll.StopMovement();
            levelsScroll.verticalNormalizedPosition = 1f;
        }
    }

    // ------------------------------------------------------------------ tabs

    private void OnTab(Page newPage)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
        ShowPage(newPage);
    }

    private void ShowPage(Page newPage)
    {
        page = newPage;
        bool levels = page == Page.Levels;

        if (levelsPage != null) levelsPage.SetActive(levels);
        if (itemsPage != null) itemsPage.SetActive(!levels);

        SetTabLook(levelsTab, levels, levelsTabOn, levelsTabOff);
        SetTabLook(ingredientsTab, page == Page.Ingredients, kitchenTabOn, kitchenTabOff);
        SetTabLook(toolsTab, page == Page.Tools, kitchenTabOn, kitchenTabOff);

        if (!levels && UpgradeManager.Instance != null)
            UpgradeManager.Instance.ShowItems(currentTruck, page == Page.Tools);
        else if (levels && selectedLevel != null)
            ShowLevelInfo(selectedLevel);

        RefreshDots();
    }

    private static void SetTabLook(Button tab, bool selected, Sprite on, Sprite off)
    {
        if (tab == null || tab.image == null)
            return;
        Sprite sprite = selected ? on : off;
        if (sprite != null)
            tab.image.sprite = sprite;
    }

    // ------------------------------------------------------------------ levels

    /// <summary>The truck's last level the player can play (finished ones only if all are finished).</summary>
    private LevelButton DefaultLevel()
    {
        LevelButton first = null, lastOpen = null, lastToPlay = null;
        foreach (Transform item in truckItems[currentTruck])
        {
            LevelButton btn = item != null ? item.GetComponentInChildren<LevelButton>(true) : null;
            if (btn == null)
                continue;
            if (first == null) first = btn;
            if (!btn.IsOpen) continue;
            lastOpen = btn;
            if (!btn.IsFinished) lastToPlay = btn;
        }
        return lastToPlay != null ? lastToPlay : (lastOpen != null ? lastOpen : first);
    }

    /// <summary>
    /// Selects <paramref name="btn"/> as if the popup had just opened on it (Home Play button):
    /// Levels tab on, its rewards and goals shown, list scrolled to it.
    /// </summary>
    public void ShowLevel(LevelButton btn)
    {
        Init();
        if (btn == null)
            return;
        ShowPage(Page.Levels);
        SelectLevel(btn, false);
    }

    /// <summary>A level button in the list was tapped.</summary>
    public void SelectLevel(LevelButton btn)
    {
        SelectLevel(btn, true);
    }

    private void SelectLevel(LevelButton btn, bool tapped)
    {
        selectedLevel = btn;
        if (btn == null)
            return;

        // Play starts this level. A finished level keeps the player's current level for Play.
        if (!btn.IsFinished && LevelManager.Instance != null)
            LevelManager.Instance.PickLevel(btn);
        if (BoosterManager.instance != null)
            BoosterManager.instance.SetBoosterUi();

        ShowLevelInfo(btn);

        if (tapped)
        {
            btn.transform.DOKill(true);
            btn.transform.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6, 0.6f).SetLink(btn.gameObject);
        }
        else if (!KeyCollectFx.IsPlaying)
        {
            ScrollTo(btn.transform);   // the key animation moves the list itself
        }
    }

    /// <summary>Rewards for passing (beside the list) and goals (below) of the level of <paramref name="btn"/>.</summary>
    private void ShowLevelInfo(LevelButton btn)
    {
        LevelManager lm = LevelManager.Instance;
        GameManager gm = GameManager.instance;
        if (lm == null || gm == null || btn.levelNo == null || btn.levelNo.Length == 0)
            return;

        int sub = Mathf.Clamp(btn.levelNoDone, 0, btn.levelNo.Length - 1);
        int index = Mathf.Clamp(btn.levelNo[sub], 0, lm.allLevelConfigs.Length - 1);
        LevelConfig level = lm.allLevelConfigs[index];
        int buttonNo = System.Array.IndexOf(lm.allLevelButtons, btn) + 1;

        // Rewards for passing
        if (rewards.title != null)
            rewards.title.text = "Level " + buttonNo + " - " + (sub + 1);
        Fill(rewards, new List<Entry>
        {
            new Entry(gm.GetRewardSprite(level.rewardType), "x" + level.rewardAmount),
        });

        // Goals: limit (orders / time), target, and what must not happen
        int orders = level.allOrders != null ? level.allOrders.Length : 0;
        var goalList = new List<Entry>
        {
            new Entry(gm.GetTargetLimitSprite(level.targetLimit), level.targetLimit == TargetLimit.Order ? orders.ToString() : level.timer + "s"),
            new Entry(gm.GetTargetSprite(level.targetType), level.targetAmount.ToString()),
        };
        if (level.isFailTarget)
            goalList.Add(new Entry(gm.GetTargetFailSprite(level.targetFail), "0"));
        if (goals.title != null)
            goals.title.text = GoalText(level, orders);
        Fill(goals, goalList);
    }

    private static string GoalText(LevelConfig level, int orders)
    {
        string goal;
        switch (level.targetType)
        {
            case TargetType.Coin: goal = "Earn " + level.targetAmount + " coins"; break;
            case TargetType.Dishes: goal = "Serve " + level.targetAmount + " dishes"; break;
            case TargetType.Smiles: goal = "Get " + level.targetAmount + " smiles"; break;
            default: goal = "Get " + level.targetAmount + " likes"; break;
        }

        goal += level.targetLimit == TargetLimit.Order ? " in " + orders + " orders" : " in " + level.timer + " sec";

        if (level.isFailTarget)
        {
            switch (level.targetFail)
            {
                case TargetFail.Angry: goal += "\nNo angry customers"; break;
                case TargetFail.Burn: goal += "\nDon't burn the food"; break;
                case TargetFail.Waste: goal += "\nDon't waste food"; break;
            }
        }
        return goal;
    }

    private struct Entry
    {
        public Sprite icon;
        public string text;
        public Entry(Sprite icon, string text) { this.icon = icon; this.text = text; }
    }

    /// <summary>One slot per entry (picture + text); extra slots are hidden.</summary>
    private void Fill(InfoBox box, List<Entry> entries)
    {
        if (box == null || box.slots == null || box.slots.childCount == 0)
            return;

        if (box.made == null)
        {
            // The first slot is the model; the other slots of the design are not used.
            box.made = new List<GameObject>();
            for (int i = 0; i < box.slots.childCount; i++)
            {
                GameObject slot = box.slots.GetChild(i).gameObject;
                if (i == 0) box.made.Add(slot);
                else slot.SetActive(false);
            }
        }
        while (box.made.Count < entries.Count)
            box.made.Add(Instantiate(box.made[0], box.slots));

        for (int i = 0; i < box.made.Count; i++)
        {
            GameObject slot = box.made[i];
            bool used = i < entries.Count;
            slot.SetActive(used);
            if (!used)
                continue;

            Image icon = slot.transform.childCount > 0 ? slot.transform.GetChild(0).GetComponent<Image>() : null;
            if (icon != null)
            {
                icon.sprite = entries[i].icon;
                icon.preserveAspect = true;
                icon.enabled = entries[i].icon != null;
            }
            Text text = slot.GetComponentInChildren<Text>(true);
            if (text != null)
                text.text = entries[i].text;
        }
    }

    /// <summary>Scrolls the level list so <paramref name="target"/> is in the middle.</summary>
    private void ScrollTo(Transform target)
    {
        if (levelsScroll == null || levelsScroll.content == null || !(target is RectTransform rt) || !levelsScroll.isActiveAndEnabled)
            return;

        RectTransform content = levelsScroll.content;
        RectTransform view = levelsScroll.viewport != null ? levelsScroll.viewport : (RectTransform)levelsScroll.transform;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);

        Vector3 local = content.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
        float over = content.rect.height - view.rect.height;
        levelsScroll.verticalNormalizedPosition = over > 0.5f
            ? 1f - Mathf.Clamp01((content.rect.yMax - local.y - view.rect.height * 0.5f) / over)
            : 1f;
    }

    private void OnPlay()
    {
        // UiManager.Play (set on the button in the scene) already started the selected level.
        if (UiManager.Instance != null)
            UiManager.Instance.CloseAllTruckLevels();
    }

    // ------------------------------------------------------------------ red dots

    private void RefreshDots()
    {
        UpgradeManager upgrades = UpgradeManager.Instance;
        if (upgrades == null || currentTruck < 0)
            return;
        ShowDot(ingredientsDot, upgrades.HasItemToBuy(currentTruck, false));
        ShowDot(toolsDot, upgrades.HasItemToBuy(currentTruck, true));
    }

    private static void ShowDot(GameObject dot, bool show)
    {
        if (dot == null || dot.activeSelf == show)
            return;
        dot.SetActive(show);
        dot.transform.DOKill();
        dot.transform.localScale = Vector3.one;
        if (show)
            dot.transform.DOScale(1.15f, 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(dot);
    }

    private static GameObject MakeRedDot(Button tab)
    {
        if (tab == null)
            return null;

        var go = new GameObject("Red Dot", typeof(RectTransform), typeof(Image));
        go.layer = tab.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(tab.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        float tabHeight = ((RectTransform)tab.transform).rect.height;
        float size = tabHeight > 1f ? Mathf.Clamp(tabHeight * 0.32f, 22f, 44f) : 32f;
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(-size * 0.35f, -size * 0.35f);

        Image img = go.GetComponent<Image>();
        img.sprite = DotSprite();
        img.raycastTarget = false;

        go.SetActive(false);
        return go;
    }

    private static Sprite dotSprite;

    /// <summary>A round dot with a white rim, made in code (no extra picture needed). Also used by other red dots.</summary>
    public static Sprite DotSprite()
    {
        if (dotSprite != null)
            return dotSprite;

        const int size = 64;
        Color red = new Color(0.95f, 0.15f, 0.15f);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;   // 0 centre .. 1 edge
                float rim = Mathf.Clamp01((d - 0.72f) * 12f);                                   // 0 inside .. 1 on the rim
                Color c = Color.Lerp(red, Color.white, rim);
                c.a = Mathf.Clamp01((1f - d) * half);                                           // smooth outer edge
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        dotSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return dotSprite;
    }
}
