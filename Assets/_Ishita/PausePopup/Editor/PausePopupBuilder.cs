using System.Linq;
using MultiTechStudio.Cooking2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Pause Popup > Build Popups
// Puts in the open scene (CookingGame):
//   • a Pause button in the play screen top bar (next to Home / Restart)
//   • the Pause popup (boosters, "Hard level?" text, Exit / Continue)
//   • the Not Enough Boost popup (booster, buy for 100 diamonds; it shows the Home top bar for coins / diamonds)
// and fills all their references. After that they are normal scene objects: move, resize and
// restyle them as you like. Running it again replaces the popups (the Pause button is kept).
public static class PausePopupBuilder
{
    private const string Title = "Pause Popup";

    private const string FontPath = "Assets/_Ishita/_Images/PopUpUI/Achivement/Acme-Regular.ttf";
    private const string EventSprites = "Assets/_GameArtNewUI/Additional Screens/Event/Individual Sprites/Event_Sprite_Sheet/Event_Sprite_Sheet_";
    private const string ContinueButtonPath = "Assets/_Ishita/_Images/PopUpUI/Achivement/claim.png";
    private const string ExitButtonPath = "Assets/_Ishita/_Images/PopUpUI/Win/continue.png";
    private const string GemPath = "Assets/_Ishita/_Images/PopUpUI/Shop/gems.png";

    private const int PauseSortingOrder = 40;
    private const int NotEnoughSortingOrder = 42;

    private static readonly Color Brown = new Color(0.42f, 0.16f, 0.12f);
    private static readonly Color DarkOutline = new Color(0.35f, 0.05f, 0.15f, 0.9f);
    private static readonly Color Green = new Color(0.16f, 0.62f, 0.2f);

    private static Font font;
    private static Sprite whiteSprite;

    // Event sprite sheet pieces
    private static Sprite card, pill, goldCircle, tick, pinkBadge, greenButton;

    [MenuItem("Tools/Pause Popup/Build Popups")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "Stop Play mode first, then run Tools > Pause Popup > Build Popups.", "OK");
            return;
        }

        UiManager ui = Object.FindFirstObjectByType<UiManager>(FindObjectsInactive.Include);
        if (ui == null || ui.tOPForBTnCanvas == null)
        {
            EditorUtility.DisplayDialog(Title, "Open the CookingGame scene first.", "OK");
            return;
        }

        foreach (PausePopup old in Object.FindObjectsByType<PausePopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);
        foreach (NotEnoughBoosterPopup old in Object.FindObjectsByType<NotEnoughBoosterPopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);

        LoadArt();

        Button pauseButton = FindOrBuildPauseButton(ui.tOPForBTnCanvas.transform);
        NotEnoughBoosterPopup notEnough = BuildNotEnoughPopup(ui);
        PausePopup pause = BuildPausePopup(ui, pauseButton, notEnough);

        // Pause first, Not Enough Boost drawn above it.
        pause.transform.SetAsLastSibling();
        notEnough.transform.SetAsLastSibling();

        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        Selection.activeGameObject = pause.gameObject;
        Debug.Log("[PausePopup] Pause popup, Not Enough Boost popup and Pause button are in the scene under " + ui.name + ".");
    }

    // ------------------------------------------------------------------ pause button

    /// <summary>Keeps a Pause button that is already there (you may have styled it), else makes one next to Home.</summary>
    private static Button FindOrBuildPauseButton(Transform topCanvas)
    {
        Button existing = topCanvas.GetComponentsInChildren<Button>(true)
            .FirstOrDefault(b => b.name.ToLower().Contains("pause"));
        if (existing != null)
            return existing;

        Transform home = topCanvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Home");
        Transform parent = home != null ? home.parent : topCanvas;

        RectTransform rt = NewUI("Pause", parent);
        if (home is RectTransform homeRect)
        {
            rt.anchorMin = homeRect.anchorMin;
            rt.anchorMax = homeRect.anchorMax;
            rt.pivot = homeRect.pivot;
            rt.sizeDelta = homeRect.sizeDelta;
            rt.anchoredPosition = homeRect.anchoredPosition + new Vector2(homeRect.sizeDelta.x + 8f, 0f);
        }
        else
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(110, 110);
            rt.anchoredPosition = new Vector2(250, -25);
        }

        Button button = AddButton(rt, goldCircle);
        // Two rounded white bars: the pause sign.
        for (int i = 0; i < 2; i++)
        {
            Image bar = AddImage(NewUI(i == 0 ? "BarLeft" : "BarRight", rt), whiteSprite, false);
            bar.type = Image.Type.Sliced;
            bar.color = Color.white;
            bar.raycastTarget = false;
            bar.rectTransform.anchorMin = new Vector2(i == 0 ? 0.33f : 0.56f, 0.28f);
            bar.rectTransform.anchorMax = new Vector2(i == 0 ? 0.44f : 0.67f, 0.72f);
            bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;
            Shadow s = bar.gameObject.AddComponent<Shadow>();
            s.effectColor = DarkOutline;
            s.effectDistance = new Vector2(2, -2);
        }

        SetLayer(rt, parent.gameObject.layer);
        Undo.RegisterCreatedObjectUndo(rt.gameObject, "Build Pause Button");
        return button;
    }

    // ------------------------------------------------------------------ pause popup

    private static PausePopup BuildPausePopup(UiManager ui, Button pauseButton, NotEnoughBoosterPopup notEnough)
    {
        RectTransform root = NewPopupRoot("PausePopup", ui, PauseSortingOrder, out Image dim, out RectTransform window);
        PausePopup popup = root.gameObject.AddComponent<PausePopup>();

        Image frame = AddThemed(NewUI("Frame", window), PopupPart.Background);
        Place(frame.rectTransform, new Vector2(0, -10), new Vector2(1240, 760));

        Text title = AddRibbonTitle(window, "Paused", new Vector2(0, 355));

        // Booster row: the first card is the model, PausePopup makes one per booster.
        RectTransform row = NewUI("Boosters", window);
        Place(row, new Vector2(0, 70), new Vector2(1140, 300));
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 28;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        BoosterSlotUI model = BuildBoosterCard(row);

        Text message = AddText(NewUI("Message", window), "Hard level? Use some booster to complete!", 44, Brown, TextAnchor.MiddleCenter, false);
        Place(message.rectTransform, new Vector2(0, -150), new Vector2(1050, 70));

        Button exit = AddButton(NewUI("ExitButton", window), Load(ExitButtonPath));
        Place((RectTransform)exit.transform, new Vector2(-220, -280), new Vector2(340, 120));
        Text exitText = AddText(NewUI("Text", exit.transform), "Exit", 52, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(exitText.rectTransform, 10, 10, 8, 16);

        Button cont = AddButton(NewUI("ContinueButton", window), Load(ContinueButtonPath));
        Place((RectTransform)cont.transform, new Vector2(220, -280), new Vector2(340, 120));
        Text contText = AddText(NewUI("Text", cont.transform), "Continue", 52, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(contText.rectTransform, 10, 10, 8, 16);

        Set(popup, "dim", dim);
        Set(popup, "window", window.gameObject);
        Set(popup, "titleText", title);
        Set(popup, "messageText", message);
        Set(popup, "boosterRow", row);
        Set(popup, "boosterCardModel", model);
        Set(popup, "pauseButton", pauseButton);
        Set(popup, "continueButton", cont);
        Set(popup, "exitButton", exit);
        Set(popup, "notEnoughPopup", notEnough);

        FinishRoot(root, ui);
        return popup;
    }

    private static BoosterSlotUI BuildBoosterCard(Transform row)
    {
        RectTransform rt = NewUI("BoosterCard", row);
        rt.sizeDelta = new Vector2(200, 250);

        Button button = AddButton(rt, card);
        Image bg = button.image;
        bg.preserveAspect = false;
        bg.type = HasBorder(card) ? Image.Type.Sliced : Image.Type.Simple;
        BoosterSlotUI slot = rt.gameObject.AddComponent<BoosterSlotUI>();

        Image icon = AddImage(NewUI("Icon", rt), null, true);
        icon.raycastTarget = false;
        Place(icon.rectTransform, new Vector2(0, 25), new Vector2(140, 140));

        Text name = AddText(NewUI("Name", rt), "Booster", 26, Brown, TextAnchor.MiddleCenter, false);
        Place(name.rectTransform, new Vector2(0, -78), new Vector2(185, 56));

        // "x2" badge, bottom right
        Image countBadge = AddImage(NewUI("CountBadge", rt), pill, false);
        countBadge.type = HasBorder(pill) ? Image.Type.Sliced : Image.Type.Simple;
        countBadge.raycastTarget = false;
        Place(countBadge.rectTransform, new Vector2(62, -122), new Vector2(96, 54));
        Text count = AddText(NewUI("Count", countBadge.rectTransform), "x0", 34, Brown, TextAnchor.MiddleCenter, false);
        Stretch(count.rectTransform, 4, 4, 2, 4);

        // "+" badge, bottom right (when the player has none)
        Image plus = AddImage(NewUI("PlusBadge", rt), goldCircle, true);
        plus.raycastTarget = false;
        Place(plus.rectTransform, new Vector2(70, -118), new Vector2(72, 72));
        Text plusText = AddText(NewUI("Plus", plus.rectTransform), "+", 60, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(plusText.rectTransform, 0, 0, 0, 6);

        // Green tick, top right (picked)
        Image picked = AddImage(NewUI("PickedTick", rt), tick, true);
        picked.raycastTarget = false;
        Place(picked.rectTransform, new Vector2(80, 108), new Vector2(66, 66));

        // "Active" over the icon (already running in this level)
        Image active = AddImage(NewUI("ActiveTag", rt), pill, false);
        active.type = HasBorder(pill) ? Image.Type.Sliced : Image.Type.Simple;
        active.raycastTarget = false;
        active.color = new Color(0.75f, 1f, 0.75f);
        Place(active.rectTransform, new Vector2(0, -122), new Vector2(150, 50));
        Text activeText = AddText(NewUI("Text", active.rectTransform), "Active", 30, Green, TextAnchor.MiddleCenter, false);
        Stretch(activeText.rectTransform, 4, 4, 2, 4);

        // "Recommended", above the card
        Image recommended = AddImage(NewUI("RecommendedTag", rt), pinkBadge, false);
        recommended.raycastTarget = false;
        Place(recommended.rectTransform, new Vector2(0, 150), new Vector2(210, 66));
        Text recText = AddText(NewUI("Text", recommended.rectTransform), "Recommended", 28, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(recText.rectTransform, 14, 14, 6, 8);

        Set(slot, "button", button);
        Set(slot, "icon", icon);
        Set(slot, "nameText", name);
        Set(slot, "countBadge", countBadge.gameObject);
        Set(slot, "countText", count);
        Set(slot, "plusBadge", plus.gameObject);
        Set(slot, "recommendedTag", recommended.gameObject);
        Set(slot, "pickedMark", picked.gameObject);
        Set(slot, "activeTag", active.gameObject);

        picked.gameObject.SetActive(false);
        active.gameObject.SetActive(false);
        recommended.gameObject.SetActive(false);
        return slot;
    }

    // ------------------------------------------------------------------ not enough boost popup

    private static NotEnoughBoosterPopup BuildNotEnoughPopup(UiManager ui)
    {
        RectTransform root = NewPopupRoot("NotEnoughBoosterPopup", ui, NotEnoughSortingOrder, out Image dim, out RectTransform window);
        NotEnoughBoosterPopup popup = root.gameObject.AddComponent<NotEnoughBoosterPopup>();

        // The popup window
        RectTransform box = NewUI("Box", window);
        Place(box, new Vector2(0, -50), new Vector2(900, 800));

        Image frame = AddThemed(NewUI("Frame", box), PopupPart.Background);
        Stretch(frame.rectTransform);

        Text title = AddRibbonTitle(box, "Not Enough Boost", new Vector2(0, 375));

        Button close = AddButton(NewUI("CloseButton", box), null);
        close.gameObject.AddComponent<PopupThemeImage>().Part = PopupPart.CloseButton;
        Place((RectTransform)close.transform, new Vector2(420, 360), new Vector2(105, 105));

        Text boosterName = AddText(NewUI("BoosterName", box), "Booster", 54, Brown, TextAnchor.MiddleCenter, false);
        Place(boosterName.rectTransform, new Vector2(0, 215), new Vector2(700, 80));

        Image glow = AddImage(NewUI("IconBack", box), card, false);
        glow.type = HasBorder(card) ? Image.Type.Sliced : Image.Type.Simple;
        glow.raycastTarget = false;
        Place(glow.rectTransform, new Vector2(0, 40), new Vector2(270, 250));

        Image icon = AddImage(NewUI("BoosterIcon", box), null, true);
        icon.raycastTarget = false;
        Place(icon.rectTransform, new Vector2(0, 45), new Vector2(200, 200));

        Text amount = AddText(NewUI("Amount", box), "x3", 64, Color.white, TextAnchor.MiddleCenter, true);
        Place(amount.rectTransform, new Vector2(115, -60), new Vector2(150, 90));

        Text description = AddText(NewUI("Description", box), "What the booster does.", 38, Brown, TextAnchor.MiddleCenter, false);
        Place(description.rectTransform, new Vector2(0, -145), new Vector2(760, 110));

        Button buy = AddButton(NewUI("BuyButton", box), greenButton);
        buy.image.preserveAspect = false;
        buy.image.type = HasBorder(greenButton) ? Image.Type.Sliced : Image.Type.Simple;
        Place((RectTransform)buy.transform, new Vector2(0, -285), new Vector2(360, 120));
        Image gem = AddImage(NewUI("DiamondIcon", buy.transform), Load(GemPath), true);
        gem.raycastTarget = false;
        Place(gem.rectTransform, new Vector2(-70, 4), new Vector2(80, 80));
        Text price = AddText(NewUI("Price", buy.transform), "100", 56, Color.white, TextAnchor.MiddleLeft, true);
        Place(price.rectTransform, new Vector2(45, 4), new Vector2(150, 90));

        Set(popup, "dim", dim);
        Set(popup, "window", window.gameObject);
        Set(popup, "titleText", title);
        Set(popup, "boosterNameText", boosterName);
        Set(popup, "boosterIcon", icon);
        Set(popup, "amountText", amount);
        Set(popup, "descriptionText", description);
        Set(popup, "buyButton", buy);
        Set(popup, "priceText", price);
        Set(popup, "closeButton", close);

        FinishRoot(root, ui);
        return popup;
    }

    // ------------------------------------------------------------------ shared pieces

    /// <summary>
    /// Full-screen root with its own overlay canvas (above the play screen and its top buttons),
    /// a dark Dim and an empty Window. The canvas scaler is copied from the play screen top bar.
    /// </summary>
    private static RectTransform NewPopupRoot(string name, UiManager ui, int sortingOrder, out Image dim, out RectTransform window)
    {
        RectTransform root = NewUI(name, ui.transform);
        Stretch(root);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = root.gameObject.AddComponent<CanvasScaler>();
        CanvasScaler like = ui.tOPForBTnCanvas.GetComponent<CanvasScaler>();
        if (like != null)
            EditorUtility.CopySerialized(like, scaler);
        else
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
        }
        root.gameObject.AddComponent<GraphicRaycaster>();

        dim = AddImage(NewUI("Dim", root), whiteSprite, false);
        Stretch(dim.rectTransform);
        dim.color = new Color(0, 0, 0, 0.75f);   // blocks taps on the game behind

        window = NewUI("Window", root);
        Stretch(window);
        return root;
    }

    private static void FinishRoot(RectTransform root, UiManager ui)
    {
        SetLayer(root, ui.tOPForBTnCanvas.layer);
        foreach (Transform child in root)
            child.gameObject.SetActive(false);   // closed until opened
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Build " + root.name);
    }

    private static Text AddRibbonTitle(Transform parent, string value, Vector2 position)
    {
        Image ribbon = AddThemed(NewUI("TitleRibbon", parent), PopupPart.TitleRibbon);
        ribbon.preserveAspect = true;
        ribbon.raycastTarget = false;
        Place(ribbon.rectTransform, position, new Vector2(700, 170));
        Text title = AddText(NewUI("Title", ribbon.rectTransform), value, 56, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(title.rectTransform, 70, 70, 22, 44);
        return title;
    }

    /// <summary>An image that takes its picture from the shared PopupTheme (same look as the other popups).</summary>
    private static Image AddThemed(RectTransform rt, PopupPart part)
    {
        Image image = AddImage(rt, null, false);
        image.raycastTarget = part == PopupPart.Background;   // taps on the frame don't reach the dim
        PopupThemeImage themed = rt.gameObject.AddComponent<PopupThemeImage>();
        themed.Part = part;
        if (part == PopupPart.Background && HasBorder(image.sprite))
            image.type = Image.Type.Sliced;
        return image;
    }

    private static void LoadArt()
    {
        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        whiteSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        card = Load(EventSprites + "30.png");
        pill = Load(EventSprites + "37.png");
        goldCircle = Load(EventSprites + "19.png");
        tick = Load(EventSprites + "18.png");
        pinkBadge = Load(EventSprites + "29.png");
        greenButton = Load(EventSprites + "39.png");
    }

    // ------------------------------------------------------------------ helpers

    private static Sprite Load(string path)
    {
        Sprite s = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (s == null)
            Debug.LogWarning("[PausePopup] Missing sprite: " + path);
        return s;
    }

    private static bool HasBorder(Sprite s) => s != null && s.border != Vector4.zero;

    /// <summary>Fills a [SerializeField] private field, the same as dragging it in the Inspector.</summary>
    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null)
        {
            Debug.LogError("[PausePopup] " + target.GetType().Name + " has no field '" + field + "'.");
            return;
        }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetLayer(Transform root, int layer)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }

    private static RectTransform NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Place(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    private static Image AddImage(RectTransform rt, Sprite sprite, bool preserveAspect)
    {
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = preserveAspect;
        return image;
    }

    private static Button AddButton(RectTransform rt, Sprite sprite)
    {
        Image image = AddImage(rt, sprite, true);
        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        return button;
    }

    private static Text AddText(RectTransform rt, string value, int size, Color color, TextAnchor alignment, bool outline)
    {
        Text text = rt.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.resizeTextForBestFit = true;
        text.resizeTextMaxSize = size;
        text.resizeTextMinSize = Mathf.Max(12, size / 2);
        if (outline)
        {
            Outline o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = DarkOutline;
            o.effectDistance = new Vector2(2, -2);
        }
        return text;
    }
}
