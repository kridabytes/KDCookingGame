using System.Linq;
using MultiTechStudio.Cooking2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Key Unlock > Build Popup
// Puts the "Unlock New Level" popup in the open scene (CookingGame) and fills its references.
// After that it is a normal scene object: move / resize / restyle it in the scene as you like.
// Running it again replaces the old popup.
public static class KeyUnlockPopupBuilder
{
    private const string PanelSpritePath = "Assets/_GameArtNewUI/Additional Screens/Common UI/Ach_Popup_Panel.png";
    private const string RibbonPath = "Assets/_Ishita/_Images/PopUpUI/Win/Ribbon.png";
    private const string KeyIconPath = "Assets/_Ishita/_Images/PopUpUI/Win/Key.png";
    private const string EventSprites = "Assets/_GameArtNewUI/Additional Screens/Event/Individual Sprites/Event_Sprite_Sheet/Event_Sprite_Sheet_";
    private const string FontPath = "Assets/_Ishita/_Images/PopUpUI/Achivement/Acme-Regular.ttf";

    private static readonly Color Brown = new Color(0.42f, 0.16f, 0.12f);
    private static readonly Color DarkOutline = new Color(0.35f, 0.05f, 0.15f, 0.9f);

    private static Font font;
    private static Sprite whiteSprite;

    [MenuItem("Tools/Key Unlock/Build Popup")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Key Unlock Popup", "Stop Play mode first, then run Tools > Key Unlock > Build Popup.", "OK");
            return;
        }

        HomeCanvas home = Object.FindFirstObjectByType<HomeCanvas>(FindObjectsInactive.Include);
        if (home == null)
        {
            EditorUtility.DisplayDialog("Key Unlock Popup", "Open the CookingGame scene first.", "OK");
            return;
        }

        foreach (KeyUnlockPopup old in Object.FindObjectsByType<KeyUnlockPopup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);

        font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        whiteSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Sprite panelSprite = LoadSprite(PanelSpritePath);
        Sprite ribbon = LoadSprite(RibbonPath);
        Sprite key = LoadSprite(KeyIconPath);
        Sprite close = LoadSprite(EventSprites + "05.png");
        Sprite pill = LoadSprite(EventSprites + "33.png");
        Sprite green = LoadSprite(EventSprites + "39.png");

        // ---- Root: full screen, own canvas so it draws above the levels popups ----
        RectTransform root = NewUI("KeyUnlockPopup", home.transform);
        Stretch(root);
        Canvas canvas = root.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 150;
        root.gameObject.AddComponent<GraphicRaycaster>();
        KeyUnlockPopup popup = root.gameObject.AddComponent<KeyUnlockPopup>();

        // ---- Panel (animated): dark background + frame ----
        RectTransform panel = NewUI("Panel", root);
        Stretch(panel);

        Image dim = AddImage(NewUI("Dim", panel), whiteSprite, false);
        Stretch(dim.rectTransform);
        dim.color = new Color(0, 0, 0, 0.7f);
        Button dimButton = dim.gameObject.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;

        Image frame = AddImage(NewUI("Frame", panel), panelSprite, false);
        frame.type = Image.Type.Sliced;
        Place(frame.rectTransform, new Vector2(0, -20), new Vector2(760, 560));

        // Title on a ribbon
        Image ribbonImg = AddImage(NewUI("TitleRibbon", panel), ribbon, true);
        ribbonImg.raycastTarget = false;
        Place(ribbonImg.rectTransform, new Vector2(0, 245), new Vector2(660, 160));
        Text title = AddText(NewUI("Title", ribbonImg.rectTransform), "Unlock New Level", 54, Color.white, TextAnchor.MiddleCenter, true);
        Stretch(title.rectTransform, 60, 60, 20, 40);

        // "You have:"
        Text youHave = AddText(NewUI("YouHave", panel), "You have:", 40, Brown, TextAnchor.MiddleCenter, false);
        Place(youHave.rectTransform, new Vector2(0, 85), new Vector2(500, 60));

        // [key] 2/15
        Image countPill = AddImage(NewUI("KeyCountPill", panel), pill, false);
        countPill.type = pill != null && pill.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        countPill.raycastTarget = false;
        Place(countPill.rectTransform, new Vector2(0, -5), new Vector2(330, 105));
        Image countKey = AddImage(NewUI("KeyIcon", countPill.rectTransform), key, true);
        countKey.raycastTarget = false;
        Place(countKey.rectTransform, new Vector2(-95, 0), new Vector2(90, 90));
        Text count = AddText(NewUI("KeyCount", countPill.rectTransform), "0/15", 52, Color.white, TextAnchor.MiddleCenter, true);
        Place(count.rectTransform, new Vector2(40, 0), new Vector2(200, 80));

        // Find [key] button
        Button find = AddButton(NewUI("FindButton", panel), green);
        Place((RectTransform)find.transform, new Vector2(0, -160), new Vector2(330, 120));
        Text findText = AddText(NewUI("Text", find.transform), "Find", 50, Color.white, TextAnchor.MiddleCenter, true);
        Place(findText.rectTransform, new Vector2(-35, 6), new Vector2(180, 80));
        Image findKey = AddImage(NewUI("KeyIcon", find.transform), key, true);
        findKey.raycastTarget = false;
        Place(findKey.rectTransform, new Vector2(85, 6), new Vector2(70, 70));

        // Close
        Button closeBtn = AddButton(NewUI("CloseButton", panel), close);
        Place((RectTransform)closeBtn.transform, new Vector2(355, 225), new Vector2(105, 105));

        // ---- References ----
        popup.panel = panel.gameObject;
        popup.titleText = title;
        popup.youHaveText = youHave;
        popup.keyCountText = count;
        popup.findText = findText;
        popup.findButton = find;
        popup.closeButton = closeBtn;
        popup.backgroundButton = dimButton;

        panel.gameObject.SetActive(false);
        root.SetAsLastSibling();

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = home.gameObject.layer;

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Key Unlock Popup");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        EditorSceneManager.SaveScene(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
        Debug.Log("[KeyUnlockPopup] Popup added to the scene under " + home.name + ". Open 'Panel' to edit it.");
    }

    // ------------------------------------------------------------------ helpers

    private static Sprite LoadSprite(string path)
    {
        Sprite s = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        if (s == null)
            Debug.LogWarning("[KeyUnlockPopup] Missing sprite: " + path);
        return s;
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
