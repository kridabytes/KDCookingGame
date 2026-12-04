using MultiTechStudio.Cooking2D;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;
using TMPro;

[Serializable]
public class ConsumbleItem
{
    public string name;
    public string id;
    public string desc;
    public float price;

    public int rewardCoins;
    public int rewardDiamonds;

    [Tooltip("How many of EACH booster (Combo Extender, Double Profit, Helping Hand, Instant Cook, Super Cooker) this pack gives. Must match the x number shown on the pack.")]
    public int boosterAmount;
}
[Serializable]
public class NonConsumbleItem
{
    public string name;
    public string id;
    public string desc;
    public float price;
}
public class IAPScript : MonoBehaviour
{
    public ConsumbleItem[] items;
    public ConsumbleItem citem;
    public NonConsumbleItem ncitem;

    [Header("UI")]
    public GameObject iapPanel;
    public GameObject coinIAPPanel;

    public GameObject watchAdPanel;
    public GameObject watchAdCoin;
    public GameObject WatchAdDaimond;
    public GameObject offerIAP;
    public static IAPScript Instance;

    [Header("Shop tabs (Coins, Diamond, Booster, Bundles)")]
    [Tooltip("'selectIcon' image of the Coins tab, shown while the Coins list is open.")]
    public GameObject coinTabSelect;
    public TMP_Text coinTabText;
    [Tooltip("'selectIcon' image of the Diamond tab, shown while the Diamond list is open.")]
    public GameObject diamondTabSelect;
    public TMP_Text diamondTabText;
    public Color selectedTabTextColor = Color.white;
    [Tooltip("Optional: the Booster / Bundles tab objects in the shop popup. Found by name (Booster, Bundles) when empty.")]
    public GameObject boosterTab;
    public GameObject bundlesTab;

    [Header("Dynamic shop list: ONE scroll view, cards cloned from ONE prefab")]
    [Tooltip("Card prefab. Empty = Resources/ShopPackCard.")]
    public ShopPackCard packCardPrefab;
    [Tooltip("Scroll view that shows the open tab. Empty = the Coins scroll view.")]
    public ScrollRect shopScroll;

    [Tooltip("Coins tab: product ids from 'items', in order. \"ad\" = the free coins card (watch an ad).")]
    public string[] coinPackIds = { "MediumCoinBonus", "MegaCoinBonus", "ad", "100Coinpack", "990Coinpack", "1200Coinpack" };
    [Tooltip("Diamond tab: product ids from 'items', in order. \"ad\" = the free diamonds card (watch an ad).")]
    public string[] diamondPackIds = { "Chef's Starter Pack", "ValuePowerPack", "200Diamondpack", "890Diamondpack" };

    [Tooltip("Booster tab packs. boosterAmount = how many of EACH of the 5 boosters. Add the same ids in Google Play / App Store.")]
    public ConsumbleItem[] boosterPacks =
    {
        new ConsumbleItem { name = "Small Booster Pack", id = "boosterpack_small", desc = "x2 of every booster", price = 99, boosterAmount = 2 },
        new ConsumbleItem { name = "Big Booster Pack", id = "boosterpack_big", desc = "x5 of every booster", price = 199, boosterAmount = 5 },
        new ConsumbleItem { name = "Mega Booster Pack", id = "boosterpack_mega", desc = "x10 of every booster", price = 399, boosterAmount = 10 },
    };
    [Tooltip("Bundles tab packs: coins + diamonds + every booster, all given together.")]
    public ConsumbleItem[] bundlePacks =
    {
        new ConsumbleItem { name = "Starter Bundle", id = "bundle_starter", desc = "Coins, diamonds and boosters", price = 199, rewardCoins = 3000, rewardDiamonds = 50, boosterAmount = 2 },
        new ConsumbleItem { name = "Chef Bundle", id = "bundle_chef", desc = "Coins, diamonds and boosters", price = 499, rewardCoins = 10000, rewardDiamonds = 200, boosterAmount = 5 },
        new ConsumbleItem { name = "Master Bundle", id = "bundle_master", desc = "Coins, diamonds and boosters", price = 999, rewardCoins = 25000, rewardDiamonds = 600, boosterAmount = 10 },
    };

    [Header("Free card (watch an ad)")]
    public int adCoins = 50;
    public int adDiamonds = 1;

    [Header("Reward animation")]
    [Tooltip("Plays as each booster lands on the Home Play button. Empty = the coin sounds.")]
    public AudioSource boosterLandSound;

    private const int TabCoins = 0, TabDiamonds = 1, TabBoosters = 2, TabBundles = 3;
    private int currentTab = TabCoins;
    private GameObject[] tabSelects;
    private TMP_Text[] tabTexts;
    private Color[] tabNormalColors;
    private bool tabsReady;
    private readonly List<ShopPackCard> shownCards = new List<ShopPackCard>();
    private ShopPackCard lastBuyCard; // the card the player tapped (the boosters fly out of it)

    [Header("Ice Cream Maker Upgrade Mapping")]
    [Tooltip("Index in 'items' array used for the FIRST ice cream maker upgrade (Level 2).")]
    public int iceCreamUpgradeItemLevel1Index = -1;
    [Tooltip("Index in 'items' array used for the SECOND ice cream maker upgrade (Level 3).")]
    public int iceCreamUpgradeItemLevel2Index = -1;

    // ---- Store state lives for the whole app run, NOT per scene ----
    // The scene is reloaded after every level. The old code started a brand-new store
    // initialisation on every reload, so for a few seconds after each reload a purchase
    // failed with "IAP still initializing", and sometimes the second initialisation never
    // finished. Now the store starts once and every IAPScript instance reuses it.
    private static IStoreController storeController;
    private static StoreListener listener;
    private static bool initializing;
    private static float lastInitAttempt = -100f;
    private const float RetryInitAfterSeconds = 5f;

    // A tap that happened while the store was still starting: bought as soon as it is ready.
    private static string queuedProductId;

    // Purchases the store delivered while no IAPScript existed (e.g. during a scene load).
    private static readonly List<Product> pendingProducts = new List<Product>();

    public static bool IsReady => storeController != null;

    private void Awake()
    {
        Instance = this;
    }

    // ------------------------------------------------------------------ Tabs

    /// <summary>
    /// One-time setup: finds the tabs, makes Booster / Bundles clickable, keeps only ONE
    /// scroll view and removes the hand-made cards (the list is built from the prefab now).
    /// </summary>
    private void SetupShop()
    {
        if (tabsReady)
            return;
        tabsReady = true;

        if (shopScroll == null && coinIAPPanel != null)
            shopScroll = coinIAPPanel.GetComponent<ScrollRect>();
        if (packCardPrefab == null)
            packCardPrefab = Resources.Load<ShopPackCard>("ShopPackCard");

     
     
        if (shopScroll != null && shopScroll.content != null)
        {
            for (int i = shopScroll.content.childCount - 1; i >= 0; i--)
            {
                GameObject old = shopScroll.content.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
        }

        Transform popup = coinTabSelect != null ? coinTabSelect.transform.parent.parent
            : iapPanel != null ? iapPanel.transform : null;
        if (popup != null)
        {
            if (boosterTab == null) boosterTab = FindDeep(popup, "Booster");
            if (bundlesTab == null) bundlesTab = FindDeep(popup, "Bundles");
        }

        Transform diamondTab = diamondTabSelect != null ? diamondTabSelect.transform.parent : null;
        if (boosterTab != null) MakeTabClickable(boosterTab.transform, diamondTab, TabBoosters);
        if (bundlesTab != null) MakeTabClickable(bundlesTab.transform, diamondTab, TabBundles);

        tabSelects = new[] { coinTabSelect, diamondTabSelect, FindChild(boosterTab, "selectIcon"), FindChild(bundlesTab, "selectIcon") };
        tabTexts = new[]
        {
            coinTabText, diamondTabText,
            boosterTab != null ? boosterTab.GetComponentInChildren<TMPro.TMP_Text>(true) : null,
            bundlesTab != null ? bundlesTab.GetComponentInChildren<TMPro.TMP_Text>(true) : null
        };
        tabNormalColors = new Color[tabTexts.Length];
        for (int i = 0; i < tabTexts.Length; i++)
            tabNormalColors[i] = tabTexts[i] != null ? tabTexts[i].color : Color.white;
    }

    private static GameObject FindDeep(Transform parent, string name)
    {
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name && t.parent == parent)
                return t.gameObject;
        return null;
    }

    private static GameObject FindChild(GameObject parent, string name)
    {
        if (parent == null) return null;
        Transform t = parent.transform.Find(name);
        return t != null ? t.gameObject : null;
    }

    /// <summary>Copies the Diamond tab's invisible Button onto a tab that has none, and opens <paramref name="tabIndex"/>.</summary>
    private void MakeTabClickable(Transform tab, Transform diamondTab, int tabIndex)
    {
        Button btn = tab.GetComponentInChildren<Button>(true);
        if (btn == null)
        {
            Button source = diamondTab != null ? diamondTab.GetComponentInChildren<Button>(true) : null;
            if (source != null)
            {
                GameObject copy = Instantiate(source.gameObject, tab, false);
                copy.name = "Button";
                btn = copy.GetComponent<Button>();
            }
            else
            {
                btn = tab.gameObject.AddComponent<Button>();
            }
        }

        btn.onClick = new Button.ButtonClickedEvent(); // drop copied calls
        btn.onClick.AddListener(() =>
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.OnButtonClick();
                AudioManager.Instance.MakeVibrate(VibrationType.Low);
            }
            SelectTab(tabIndex);
        });
    }

    /// <summary>Highlights the tab and fills the one scroll view with that tab's cards.</summary>
    private void SelectTab(int index)
    {
        SetupShop();
        currentTab = index;

        for (int i = 0; tabSelects != null && i < tabSelects.Length; i++)
        {
            bool on = i == index;
            if (tabSelects[i] != null) tabSelects[i].SetActive(on);
            if (tabTexts[i] != null) tabTexts[i].color = on ? selectedTabTextColor : tabNormalColors[i];
        }

        if (shopScroll != null) shopScroll.gameObject.SetActive(true);
        ShowList(index);
    }

    private void ShowList(int tab)
    {
        if (shopScroll == null || shopScroll.content == null || packCardPrefab == null)
        {
            Debug.LogWarning("IAP: shop list or card prefab missing");
            return;
        }

        foreach (ShopPackCard old in shownCards)
        {
            if (old == null) continue;
            old.gameObject.SetActive(false); // out of the layout right away
            Destroy(old.gameObject);
        }
        shownCards.Clear();

        int n = 0;
        foreach (ConsumbleItem pack in PacksOf(tab))
        {
            ShopPackCard card = Instantiate(packCardPrefab, shopScroll.content, false);
            bool isAd = pack.id == AdCardId;
            string title = isAd
                ? GameText.Get(tab == TabCoins ? "ui_free_coins" : "ui_free_diamonds", tab == TabCoins ? "Free Coins" : "Free Diamonds")
                : GameText.Get("ui_pack_" + pack.id, pack.name);
            string price = isAd ? GameText.Get("ui_watch_ad", "Watch Ad") : PriceText(pack);

            card.Setup(pack, title, price, OnCardBuy);
            card.PlayEntrance(n * 0.06f);
            shownCards.Add(card);
            n++;
        }

        shopScroll.StopMovement();
        shopScroll.horizontalNormalizedPosition = 0f;
        shopScroll.verticalNormalizedPosition = 1f;
    }

    private const string AdCardId = "ad";

    /// <summary>The packs shown on a tab, in order.</summary>
    private IEnumerable<ConsumbleItem> PacksOf(int tab)
    {
        switch (tab)
        {
            case TabCoins: return PacksFromIds(coinPackIds, true);
            case TabDiamonds: return PacksFromIds(diamondPackIds, false);
            case TabBoosters: return Valid(boosterPacks);
            default: return Valid(bundlePacks);
        }
    }

    private IEnumerable<ConsumbleItem> PacksFromIds(string[] ids, bool coins)
    {
        if (ids == null) yield break;
        foreach (string id in ids)
        {
            if (id == AdCardId)
            {
                if (!GoogleMobileAd.AdsDisabled)
                    yield return new ConsumbleItem { id = AdCardId, rewardCoins = coins ? adCoins : 0, rewardDiamonds = coins ? 0 : adDiamonds };
                continue;
            }
            ConsumbleItem item = FindItem(id);
            if (item != null) yield return item;
        }
    }

    private static IEnumerable<ConsumbleItem> Valid(ConsumbleItem[] packs)
    {
        if (packs == null) yield break;
        foreach (ConsumbleItem p in packs)
            if (p != null && !string.IsNullOrEmpty(p.id))
                yield return p;
    }

    private ConsumbleItem FindItem(string id)
    {
        foreach (ConsumbleItem item in AllConsumables())
            if (item != null && item.id == id)
                return item;
        return null;
    }

    private void OnCardBuy(ShopPackCard card)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
        card.PunchBuy();
        lastBuyCard = card;

        if (card.Pack.id == AdCardId)
        {
            if (GoogleMobileAd.Instatiate == null) return;
            if (currentTab == TabCoins) GoogleMobileAd.Instatiate.ShowCoinRewardAd_IAP();
            else GoogleMobileAd.Instatiate.ShowDiamondRewardAd_IAP();
            return;
        }
        Buy(card.Pack.id);
    }

    /// <summary>Store price ("₹99.00") when the store is ready, otherwise the price set in the inspector.</summary>
    private static string PriceText(ConsumbleItem pack)
    {
        // In the Editor Unity IAP uses its fake store, which says "$0.01" for every product:
        // show the inspector price there. On a phone the real store price is used.
        if (IsReady && !Application.isEditor)
        {
            Product p = storeController.products.WithID(pack.id);
            if (p != null && p.metadata != null && !string.IsNullOrEmpty(p.metadata.localizedPriceString))
                return p.metadata.localizedPriceString;
        }
        return pack.price.ToString("0.##");
    }

    private void RefreshPackPrices()
    {
        foreach (ShopPackCard card in shownCards)
            if (card != null && card.Pack != null && card.Pack.id != AdCardId && card.priceText != null)
                card.priceText.text = PriceText(card.Pack);
    }

    private IEnumerable<ConsumbleItem> AllConsumables()
    {
        if (items != null) foreach (var i in items) yield return i;
        if (boosterPacks != null) foreach (var i in boosterPacks) yield return i;
        if (bundlePacks != null) foreach (var i in bundlePacks) yield return i;
    }

    // ------------------------------------------------------------------ Reward animation

    /// <summary>
    /// Every booster of the pack pops out of the card in a row and flies into the Home Play
    /// button, one after another, with a sound as each one lands.
    /// </summary>
    private void PlayBoosterReward(int amount)
    {
        if (amount <= 0)
            return;

        Transform target = null;
        if (UiManager.Instance != null && UiManager.Instance.allCanvas.persistent != null && UiManager.Instance.allCanvas.persistent.btn != null)
        {
            Transform home = UiManager.Instance.allCanvas.persistent.btn.transform;
            target = home.Find("Play");
            if (target == null) target = home;
        }

        ShopPackCard source = lastBuyCard != null ? lastBuyCard : null;
        ShopPackCard spriteCard = source != null ? source : packCardPrefab;
        var sprites = new List<Sprite>();
        for (int i = 0; spriteCard != null && i < ShopPackCard.RowTypes.Length; i++)
            sprites.Add(spriteCard.BoosterSprite(i));

        RectTransform from = source != null ? (RectTransform)source.transform
            : iapPanel != null ? (RectTransform)iapPanel.transform : null;

        RewardFly.PlayLine(sprites, "\u00D7" + amount, from, target, 0.25f, index => PlayBoosterLandSound(index));
    }

    private void PlayBoosterLandSound(int index)
    {
        if (AudioManager.Instance == null)
            return;
        if (boosterLandSound != null)
        {
            AudioManager.Instance.PlayTrivialSounds(boosterLandSound);
            return;
        }
        AudioSource[] coins = AudioManager.Instance.coinSource;
        if (coins != null && coins.Length > 0)
            AudioManager.Instance.PlayTrivialSounds(coins[index % coins.Length]);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        // The offer is opened by HomePopupFlow (after login and tutorial, before Daily Bonus).
        offerIAP.SetActive(false);

        SetupShop();
        EnsureInitialized();

        if (IsReady)
        {
            CheckNonConsumble(ncitem != null ? ncitem.id : null);
            DeliverPendingPurchases();
        }
    }

    public bool IsOfferOpen => offerIAP != null && offerIAP.activeInHierarchy;

    /// <summary>
    /// Opens the limited time offer once per app open (not after every level).
    /// Returns false when it is not shown (already shown this session or already bought).
    /// </summary>
    public bool TryShowStartOffer(bool firstHomeOfSession)
    {
        if (!firstHomeOfSession || PlayerPrefs.GetInt("OfferRemoved", 0) == 1)
            return false;

        PopupAnimation.Show(offerIAP);
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
        return true;
    }

    /// <summary>Starts the store once. Safe to call any number of times.</summary>
    private void EnsureInitialized()
    {
        if (IsReady || initializing)
            return;
        if (lastInitAttempt > 0f && Time.realtimeSinceStartup - lastInitAttempt < RetryInitAfterSeconds)
            return;

        initializing = true;
        lastInitAttempt = Time.realtimeSinceStartup;

        var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
        var added = new HashSet<string>();
        foreach (var item in AllConsumables())
        {
            if (item != null && !string.IsNullOrEmpty(item.id) && added.Add(item.id))
                builder.AddProduct(item.id, ProductType.Consumable);
        }
        if (ncitem != null && !string.IsNullOrEmpty(ncitem.id) && added.Add(ncitem.id))
            builder.AddProduct(ncitem.id, ProductType.NonConsumable);

        if (listener == null)
            listener = new StoreListener();
        UnityPurchasing.Initialize(listener, builder);
    }

    public void Consumable_BTN_Pressed()
    {
        if (citem == null || string.IsNullOrEmpty(citem.id))
        {
            Debug.LogWarning("IAP: no item selected");
            return;
        }
        Buy(citem.id);
    }

    public void NonConsumable_BTN_Pressed()
    {
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
        if (ncitem != null && !string.IsNullOrEmpty(ncitem.id))
            Buy(ncitem.id);
    }

    /// <summary>
    /// Buys now if the store is ready; otherwise remembers the tap, (re)starts the store
    /// and opens the purchase automatically the moment it is ready.
    /// </summary>
    private void Buy(string productId)
    {
        if (IsReady)
        {
            Product product = storeController.products.WithID(productId);
            if (product == null || !product.availableToPurchase)
            {
                Debug.LogWarning("IAP: product not available in the store: " + productId);
                return;
            }
            storeController.InitiatePurchase(product);
            return;
        }

        queuedProductId = productId;
        Debug.Log("IAP: store is starting, the purchase will open when it is ready");
        lastInitAttempt = -100f; // a tap may always retry a failed start
        EnsureInitialized();
    }

    public void SelectItem(int index)
    {
        if (items != null && index >= 0 && index < items.Length)
            citem = items[index];
    }

    /// <summary>
    /// Gives the player what they bought. The item is found from the product id (not from
    /// the last selected button), so restored or delayed purchases also get the right reward.
    /// </summary>
    private void GrantPurchase(Product product)
    {
        string id = product.definition.id;
        Debug.Log("IAP: purchase complete " + id);

        if (ncitem != null && id == ncitem.id)
        {
            RemoveAds();
            return;
        }

        int selectedIndex = Array.FindIndex(items, x => x != null && x.id == id);
        ConsumbleItem bought = selectedIndex >= 0 ? items[selectedIndex] : FindItem(id); // FindItem: Booster / Bundles packs
        if (bought == null)
        {
            Debug.LogWarning("IAP: bought product is not in the items list: " + id);
            return;
        }

        PopupAnimation.Hide(iapPanel);

        if (bought.rewardCoins > 0)
            Extensions.AddCoins(bought.rewardCoins, DailyBonusUI.Instance != null ? DailyBonusUI.Instance.coinAnimation : null);

        if (bought.rewardDiamonds > 0)
            Extensions.AddDiamonds(bought.rewardDiamonds, DailyBonusUI.Instance != null ? DailyBonusUI.Instance.diamondAnimation : null);

        // Booster packs: every pack sets its own amount (of each booster) in the inspector.
        // Coins / diamonds above fly to the top bar with their sound; the boosters fly in a row to Play.
        int boosterAmount = bought.boosterAmount;
        if (boosterAmount > 0 && BoosterManager.instance != null)
        {
            PlayBoosterReward(boosterAmount);
            BoosterManager.instance.UnlockGiveBooster(BoosterType.ComboExtender, boosterAmount);
            BoosterManager.instance.UnlockGiveBooster(BoosterType.DoubleProfit, boosterAmount);
            BoosterManager.instance.UnlockGiveBooster(BoosterType.HelpingHand, boosterAmount);
            BoosterManager.instance.UnlockGiveBooster(BoosterType.InstantCook, boosterAmount);
            BoosterManager.instance.UnlockGiveBooster(BoosterType.SuperCooker, boosterAmount);
        }

        if (selectedIndex == 9)
        {
            PlayerPrefs.SetInt("OfferRemoved", 1);
            PlayerPrefs.Save();
            PopupAnimation.Hide(offerIAP);
        }

        // Ice Cream Maker upgrade purchases: each successful purchase advances one upgrade level.
        if (selectedIndex >= 0 && (selectedIndex == iceCreamUpgradeItemLevel1Index || selectedIndex == iceCreamUpgradeItemLevel2Index)
            && IceCreamManager.Instance != null)
        {
            IceCreamManager.Instance.ApplyPurchasedUpgrade();
        }

        lastBuyCard = null;
        if (GoogleLogin.instance != null)
            GoogleLogin.SaveToCloud();
    }

    private void DeliverPendingPurchases()
    {
        if (!IsReady || pendingProducts.Count == 0)
            return;

        var toDeliver = new List<Product>(pendingProducts);
        pendingProducts.Clear();
        foreach (Product product in toDeliver)
        {
            GrantPurchase(product);
            storeController.ConfirmPendingPurchase(product);
        }
    }

    void CheckNonConsumble(string id)
    {
        if (storeController == null || string.IsNullOrEmpty(id))
            return;

        var product = storeController.products.WithID(id);
        if (product != null)
        {
            if (product.hasReceipt)
                RemoveAds();
            else
                ShowAds();
        }
    }

    public void RemoveAds()
    {
        GoogleMobileAd.AdsDisabled = true;
        if (GoogleMobileAd.Instatiate != null && GoogleMobileAd.Instatiate.watchadicon != null)
            GoogleMobileAd.Instatiate.watchadicon.SetActive(false);
        Debug.Log("ADS REMOVED");
    }

    public void ShowAds()
    {
        GoogleMobileAd.AdsDisabled = false;
        Debug.Log("ADS ENABLED");
    }

    /// <summary>
    /// The one store listener for the whole app. It is a plain object (not part of the scene),
    /// so it keeps working when the scene reloads, and passes everything to the current IAPScript.
    /// </summary>
    private class StoreListener : IStoreListener
    {
        public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            storeController = controller;
            initializing = false;
            Debug.Log("IAP: initialized");

            IAPScript current = Instance;
            if (current == null)
                return;

            current.CheckNonConsumble(current.ncitem != null ? current.ncitem.id : null);
            current.RefreshPackPrices();
            current.DeliverPendingPurchases();

            if (!string.IsNullOrEmpty(queuedProductId))
            {
                string id = queuedProductId;
                queuedProductId = null;
                current.Buy(id);
            }
        }

        public void OnInitializeFailed(InitializationFailureReason error)
        {
            OnInitializeFailed(error, null);
        }

        public void OnInitializeFailed(InitializationFailureReason error, string message)
        {
            initializing = false;
            queuedProductId = null;
            // The next tap on a shop button tries again (e.g. after the internet comes back).
            Debug.LogWarning("IAP: initialize failed " + error + " " + message);
        }

        public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs args)
        {
            IAPScript current = Instance;
            if (current == null)
            {
                // No shop in the scene right now: keep it and deliver when the scene is back.
                pendingProducts.Add(args.purchasedProduct);
                return PurchaseProcessingResult.Pending;
            }

            current.GrantPurchase(args.purchasedProduct);
            return PurchaseProcessingResult.Complete;
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureReason failureReason)
        {
            Debug.LogWarning("IAP: purchase failed " + (product != null ? product.definition.id : "") + " " + failureReason);
        }
    }

    //-----------------------------------------UI-----------------------------------------------------------------
    public void CloseWatchAD()
    {
        PopupAnimation.Hide(watchAdPanel);
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
    }
    public void CloseIAPPanel()
    {
        PopupAnimation.Hide(iapPanel, () =>
        {
            WatchAdDaimond.SetActive(false);
            watchAdCoin.SetActive(false);
        });
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
    }
    // The shop popup has one Close button for both tabs, so the offer follows the open tab.
    public void CloseCoinIAPPanel()
    {
        CloseShop();
    }
   
    private void CloseShop()
    {
        bool coinTab = currentTab != TabDiamonds; // the ad offer: diamonds for the Diamond tab, coins otherwise
        PopupAnimation.Hide(iapPanel);
        watchAdCoin.SetActive(coinTab);
        WatchAdDaimond.SetActive(!coinTab);
        PopupAnimation.Show(watchAdPanel);
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
    }
    public void CoinIAPClick() { OpenShop(TabCoins); }
    public void DiamondIAPClick() { OpenShop(TabDiamonds); }
    public void BoosterIAPClick() { OpenShop(TabBoosters); }
    public void BundleIAPClick() { OpenShop(TabBundles); }

    /// <summary>Opens the shop on a tab; when the shop is already open (a tab was tapped) it only switches the list.</summary>
    private void OpenShop(int tab)
    {
        SelectTab(tab);
        if (iapPanel != null && !iapPanel.activeInHierarchy)
            PopupAnimation.Show(iapPanel);
        AudioManager.Instance.MakeVibrate(VibrationType.Low);

        // Start the store early so it is ready by the time the player taps a pack.
        EnsureInitialized();
    }

    public void OfferIAPClose()
    {
        PopupAnimation.Hide(offerIAP);
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
    }
}
