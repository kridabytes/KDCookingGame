using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// Manages upgrade data, pricing, UI, and applies effects to the active level.
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        public UpgradeData[] level1UpgradeData;
        public UpgradeData[] level2UpgradeData;
        public UpgradeData[] level3UpgradeData;
        private UpgradeData[] allUpgradeData;
        private LevelImages levelImages;
        private int upgradeLevelNo;

        [Header("UI")]
        public GameObject upgradeUi;
        public GameObject subUpgradeUi;
        public GameObject[] stars;
        public Image objImg;
        public TextMeshProUGUI curAmountTxt;
        public TextMeshProUGUI nextAmountTxt;
        public TextMeshProUGUI cur2AmountTxt;
        public TextMeshProUGUI next2AmountTxt;
        public TextMeshProUGUI priceTxt;
        public Text nameText;
        public Sprite lockImg;

        private int selectedUpgrade;
        public string levelName;

        private LevelConfig unlockLevelConfig;

        public static UpgradeManager Instance;

        private void Awake()
        {
            Instance = this;

        }
        public BaseCookImages GetPizzaCookImages()
        {
            return levelImages.pizzaCookImages[0]; // simple (no upgrade)
        }
        public BaseCookImages GetCupcakeCookImages()
        {
            return levelImages.cupcakeCookImages[0]; // OR level-based index
        }
        public void BtnOpenUpgradeUi(int _levelNo)
        {
            if (upgradeLevelNo != _levelNo || allUpgradeData == null)
            {
                upgradeLevelNo = _levelNo;
                SetUpgradeData();
            }
            foreach (UpgradeData upgradedata in allUpgradeData)
                upgradedata.upgradeBtn.gameObject.SetActive(true);
            SetMainUi();
            UiManager.Instance.noadsbutton.SetActive(false);
            PopupAnimation.Show(upgradeUi);
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

        }

        public void CloseUpgread()
        {
            UiManager.Instance.noadsbutton.SetActive(true);
            AudioManager.Instance.MakeVibrate(VibrationType.Low);


        }

        // ------------------------------------------------------------------ truck popup: Ingredients / Tools tabs

        /// <summary>Called after an item was bought (the truck popup refreshes its red dots).</summary>
        public event System.Action Upgraded;

        /// <summary>
        /// Tools tab: plates, stove, juice / coffee machine and their glasses / cups.
        /// Everything else (meat, fish, toppings, base...) is in the Ingredients tab.
        /// </summary>
        public static bool IsTool(UpgradeData data)
        {
            if (data.isMaking)
                return true;
            switch (data.objectType)
            {
                case ObjectType.PizzaPlate:
                case ObjectType.CupcakePlate:
                case ObjectType.JuiceMachine1:
                case ObjectType.JuiceMachine2:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Unlocked, not at max level yet and the player has the coins for it.</summary>
        public static bool CanBuy(UpgradeData data)
        {
            return data.unlocked && data.level < data.maxLevel && UiManager.TotalCoins >= data.price;
        }

        /// <summary>Loads the upgrades of <paramref name="truck"/> (0..3): truck 1 has its own, trucks 2-4 share theirs.</summary>
        public void UseUpgradesOfTruck(int truck)
        {
            int no = Mathf.Max(0, truck);
            if (allUpgradeData == null || upgradeLevelNo != no)
            {
                upgradeLevelNo = no;
                SetUpgradeData();
            }
            else
            {
                SetAllAmount();
            }
        }

        /// <summary>Red dot on a tab: something in it can be upgraded with the coins the player has.</summary>
        public bool HasItemToBuy(int truck, bool tools)
        {
            UseUpgradesOfTruck(truck);
            foreach (UpgradeData data in allUpgradeData)
            {
                if (IsTool(data) == tools && CanBuy(data))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Shows the Ingredients (<paramref name="tools"/> = false) or Tools items of a truck.
        /// Items the player can buy now do a little bounce, and the first of them is shown in the
        /// panel beside the list (name, from -> to, price).
        /// </summary>
        public void ShowItems(int truck, bool tools)
        {
            UseUpgradesOfTruck(truck);
            SetMainUi();

            int first = -1;
            int firstToBuy = -1;
            for (int i = 0; i < allUpgradeData.Length; i++)
            {
                UpgradeData data = allUpgradeData[i];
                bool show = IsTool(data) == tools;
                data.upgradeBtn.gameObject.SetActive(show);
                if (!show)
                    continue;

                if (first < 0 && data.unlocked)
                    first = i;   // the side panel never opens on a locked item
                if (CanBuy(data))
                {
                    if (firstToBuy < 0)
                        firstToBuy = i;
                    Bounce(data.upgradeBtn.transform, 3);
                }
            }

            selectedUpgrade = firstToBuy >= 0 ? firstToBuy : first;
            subUpgradeUi.SetActive(selectedUpgrade >= 0);
            if (selectedUpgrade >= 0)
                SetSubUi();
        }

        /// <summary>A few soft bounces, then it stops ("you can upgrade me").</summary>
        private static void Bounce(Transform item, int times)
        {
            item.DOKill(true);
            item.localScale = Vector3.one;
            DOTween.Sequence()
                .Append(item.DOPunchScale(Vector3.one * 0.1f, 0.45f, 6, 0.6f))
                .AppendInterval(0.35f)
                .SetLoops(times)
                .SetTarget(item)
                .SetLink(item.gameObject)
                .OnKill(() => { if (item != null) item.localScale = Vector3.one; });
        }

        public void BtnOpenSubUpgradeUi(Button _button)
        {
            for (int i = 0; i < allUpgradeData.Length; i++)
            {
                if (allUpgradeData[i].upgradeBtn == _button)
                {
                    selectedUpgrade = i;
                    AudioManager.Instance.MakeVibrate(VibrationType.Low);

                    SetSubUi();
                    // The panel sits beside the items: it stays open and just shows the new item.
                    if (!subUpgradeUi.activeSelf)
                        PopupAnimation.Show(subUpgradeUi);
                    else
                        subUpgradeUi.transform.DOPunchScale(Vector3.one * 0.04f, 0.25f, 4, 0.5f).SetLink(subUpgradeUi);
                    break;
                }
            }
        }

        public void BtnUpgradeObject()
        {
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

            UpgradeData data = allUpgradeData[selectedUpgrade];
            if (!data.unlocked || data.level >= data.maxLevel)
                return;   // still locked, or already MAX
            // Not enough coins (having exactly the price is enough).
            if (UiManager.TotalCoins < data.price)
            {
                IAPScript.Instance.CoinIAPClick();
                return;
            }

            Extensions.ScoreReducer(data.price);
            data.level++;
            UpgradeShine.Remember(levelName, data.objectType, data.isMaking); // shines in the next level
            PlayerPrefs.SetInt(levelName + data.objectType.ToString() + data.isMaking + "Level", data.level);
            GoogleLogin.SaveToCloud();//ForTest

            SetAllAmount();
            //   SetEffectOnLevel(unlockLevelConfig); // for test Ishita
            SetMainUi();
            SetSubUi();
            Bounce(data.upgradeBtn.transform, 1);
            Upgraded?.Invoke();
        }

        /// <summary>
        /// Apply making upgrades to level config (counts and speeds) for objects present in the level.
        /// </summary>
        private void SetEffectOnLevel(LevelConfig _levelConfig)
        {
            foreach (UpgradeData upgradedata in allUpgradeData)
            {
                if (upgradedata.isMaking)
                    switch (upgradedata.objectType)
                    {
                        case ObjectType.CoockedBase1:
                            _levelConfig.baseCoockingTime = upgradedata.cur2Amount;
                            for (int i = 0; i < _levelConfig.ObjectsForLevel.Length; i++)
                            {
                                if (_levelConfig.ObjectsForLevel[i].objectType == upgradedata.objectType)
                                {
                                    _levelConfig.ObjectsForLevel[i].noOfObject = upgradedata.curAmount;
                                }
                            }
                            break;
                        case ObjectType.MainDish1:
                            for (int i = 0; i < _levelConfig.ObjectsForLevel.Length; i++)
                            {
                                if (_levelConfig.ObjectsForLevel[i].objectType == upgradedata.objectType)
                                {
                                    _levelConfig.ObjectsForLevel[i].noOfObject = upgradedata.curAmount;
                                }
                            }
                            break;
                        case ObjectType.JuiceMachine1:
                            _levelConfig.juicingTime = upgradedata.cur2Amount;
                            for (int i = 0; i < _levelConfig.ObjectsForLevel.Length; i++)
                            {
                                if (_levelConfig.ObjectsForLevel[i].objectType == upgradedata.objectType)
                                {
                                    _levelConfig.ObjectsForLevel[i].noOfObject = upgradedata.curAmount;
                                }
                            }
                            break;
                        case ObjectType.CoockedBase2:
                            for (int i = 0; i < _levelConfig.ObjectsForLevel.Length; i++)
                            {
                                if (_levelConfig.ObjectsForLevel[i].objectType == upgradedata.objectType)
                                {
                                    _levelConfig.ObjectsForLevel[i].noOfObject = upgradedata.curAmount;
                                }
                            }
                            break;
                        case ObjectType.MainDish2:
                            for (int i = 0; i < _levelConfig.ObjectsForLevel.Length; i++)
                            {
                                if (_levelConfig.ObjectsForLevel[i].objectType == upgradedata.objectType)
                                {
                                    _levelConfig.ObjectsForLevel[i].noOfObject = upgradedata.curAmount;
                                }
                            }
                            break;
                        case ObjectType.JuiceMachine2:
                            _levelConfig.juicingTime = upgradedata.cur2Amount;
                            for (int i = 0; i < _levelConfig.ObjectsForLevel.Length; i++)
                            {
                                if (_levelConfig.ObjectsForLevel[i].objectType == upgradedata.objectType)
                                {
                                    _levelConfig.ObjectsForLevel[i].noOfObject = upgradedata.curAmount;
                                }
                            }
                            break;
                        default:
                            break;
                    }
            }
        }

        /// <summary>
        /// Calculate total coin value for a served order based on main and toppings.
        /// </summary>
        public int GetOrderRewardCoin(ObjectType _mainObj, ObjectType[] objects)
        {
            int _coin = GetCoinAmountOfObject(_mainObj);
            foreach (ObjectType topping in objects)
            {
                _coin += GetCoinAmountOfObject(topping);
            }
            return _coin;
        }

        /// <summary>
        /// Get coin reward for an ingredient based on its current upgrade level.
        /// </summary>
        private int GetCoinAmountOfObject(ObjectType _obj)
        {
            for (int i = 0; i < allUpgradeData.Length; i++)
            {
                if (allUpgradeData[i].objectType == _obj && !allUpgradeData[i].isMaking)
                {
                    return allUpgradeData[i].curAmount;
                }
            }
            return 0;
        }

        /// <summary>
        /// Initialize upgrade data and apply effects for the provided level config.
        /// </summary>
        public void SetData(LevelConfig _levelConfig)
        {
            unlockLevelConfig = _levelConfig;
            levelImages = LevelManager.Instance.thisLevelImage;
            levelName = levelImages.name;
            upgradeLevelNo = LevelManager.Instance.GetCurLevelUpgradeNo();

            SetUpgradeData();
            //   SetAllUnlock(_levelConfig); // for test Ishita
            SetEffectOnLevel(_levelConfig);
        }

        /// <summary>
        /// Compute derived amounts, prices and unlocks from PlayerPrefs for all upgrades.
        /// </summary>
        private void SetAllAmount()
        {
            int _no = 0;
            foreach (UpgradeData upgradedata in allUpgradeData)
            {
                upgradedata.level = PlayerPrefs.GetInt(levelName + upgradedata.objectType.ToString() + upgradedata.isMaking + "Level", 0);
                upgradedata.curAmount = GetDataFromLevel(upgradedata.startAmount, upgradedata.incAmount, upgradedata.level);
                upgradedata.nextAmount = GetDataFromLevel(upgradedata.startAmount, upgradedata.incAmount, upgradedata.level + 1);
                upgradedata.cur2Amount = GetDataFromLevel(upgradedata.start2Amount, upgradedata.inc2Amount, upgradedata.level);
                upgradedata.next2Amount = GetDataFromLevel(upgradedata.start2Amount, upgradedata.inc2Amount, upgradedata.level + 1);
                upgradedata.price = GetDataFromLevel(upgradedata.startPrice, upgradedata.incrPrice, upgradedata.level);
                upgradedata.unlocked = PlayerPrefs.GetInt(levelName + upgradedata.objectType.ToString() + "Unlocked", 0) != 0;
                if (upgradedata.unlocked)
                    _no++;
            }

        }

        // for test Ishita
        /*private void SetAllAmount()
        {
            int _no = 0;

            foreach (UpgradeData upgradedata in allUpgradeData)
            {
                // ✅ KEEP REAL LEVEL (important for testing upgrade)
                upgradedata.level = PlayerPrefs.GetInt(
                    levelName + upgradedata.objectType.ToString() + upgradedata.isMaking + "Level",
                    0
                );

                // ✅ FORCE ONLY UNLOCK (NOT LEVEL)
                upgradedata.unlocked = true;
                PlayerPrefs.SetInt(levelName + upgradedata.objectType.ToString() + "Unlocked", 1);

                // Normal calculations
                upgradedata.curAmount = GetDataFromLevel(upgradedata.startAmount, upgradedata.incAmount, upgradedata.level);
                upgradedata.nextAmount = GetDataFromLevel(upgradedata.startAmount, upgradedata.incAmount, upgradedata.level + 1);
                upgradedata.cur2Amount = GetDataFromLevel(upgradedata.start2Amount, upgradedata.inc2Amount, upgradedata.level);
                upgradedata.next2Amount = GetDataFromLevel(upgradedata.start2Amount, upgradedata.inc2Amount, upgradedata.level + 1);
                upgradedata.price = GetDataFromLevel(upgradedata.startPrice, upgradedata.incrPrice, upgradedata.level);

                if (upgradedata.unlocked)
                    _no++;
            }
        }*/
        /// <summary>
        /// Every item card: its picture for its level, its stars and its price (or MAX).
        /// An item stays locked (lock picture, "Locked", can't be tapped) until the player has
        /// played a level that has it (see SetAllUnlock).
        /// Which cards are visible is decided by the caller (tabs).
        /// </summary>
        private void SetMainUi()
        {
            foreach (UpgradeData upgradedata in allUpgradeData)
            {
                if (upgradedata.priceTxt != null)
                {
                    if (!upgradedata.unlocked)
                        GameText.Set(upgradedata.priceTxt, "ui_locked", "Locked");
                    else if (upgradedata.level >= upgradedata.maxLevel)
                        GameText.Set(upgradedata.priceTxt, "ui_max", "MAX");
                    else
                        upgradedata.priceTxt.text = upgradedata.price.ToString();
                }

                if (upgradedata.unlocked)
                {
                    Sprite picture = GetImagePerLevel(upgradedata);
                    if (picture != null)
                        upgradedata.objImg.sprite = picture;
                    upgradedata.upgradeBtn.interactable = true;
                    ShowStars(ItemStars(upgradedata), upgradedata.level);
                }
                else
                {
                    upgradedata.objImg.sprite = lockImg;
                    upgradedata.upgradeBtn.interactable = false;
                    ShowStars(ItemStars(upgradedata), -1);   // no stars on a locked item
                }
            }
        }

        private static void ShowStars(GameObject[] starObjs, int level)
        {
            if (starObjs == null)
                return;
            for (int i = 0; i < starObjs.Length; i++)
                starObjs[i].SetActive(level >= i);
        }

        // Stars on each item card: a copy of the stars of the big picture in the side panel.
        private readonly Dictionary<Image, GameObject[]> itemStars = new Dictionary<Image, GameObject[]>();

        private GameObject[] ItemStars(UpgradeData data)
        {
            if (data.objImg == null || stars == null || stars.Length == 0 || stars[0] == null)
                return null;
            if (itemStars.TryGetValue(data.objImg, out GameObject[] found))
                return found;

            Transform template = stars[0].transform.parent;          // "Star BG" in the side panel
            Transform copy = Instantiate(template, data.objImg.transform, false);
            copy.name = "Stars";
            float big = objImg != null ? objImg.rectTransform.rect.height : 0f;
            float small = data.objImg.rectTransform.rect.height;
            if (big > 1f && small > 1f)
                copy.localScale = template.localScale * Mathf.Clamp(small / big, 0.4f, 1.5f);

            GameObject[] made = new GameObject[stars.Length];
            for (int i = 0; i < stars.Length; i++)
                made[i] = copy.GetChild(stars[i].transform.GetSiblingIndex()).gameObject;
            itemStars[data.objImg] = made;
            return made;
        }

        /// <summary>Trucks 2-4 have no names typed in: use the same item's name from truck 1.</summary>
        private string NameOf(UpgradeData data)
        {
            if (!string.IsNullOrEmpty(data.upgradeName))
                return data.upgradeName;
            foreach (UpgradeData other in level1UpgradeData)
            {
                if (other.objectType == data.objectType && other.isMaking == data.isMaking && !string.IsNullOrEmpty(other.upgradeName))
                    return other.upgradeName;
            }
            return data.objectType.ToString();
        }

        private void SetSubUi()
        {
            objImg.sprite = allUpgradeData[selectedUpgrade].objImg.sprite;
            nameText.text = NameOf(allUpgradeData[selectedUpgrade]);
            curAmountTxt.text = allUpgradeData[selectedUpgrade].curAmount.ToString();
            nextAmountTxt.text = allUpgradeData[selectedUpgrade].nextAmount.ToString();
            if (allUpgradeData[selectedUpgrade].cur2Amount > 0)
            {
                cur2AmountTxt.text = allUpgradeData[selectedUpgrade].cur2Amount.ToString();
                next2AmountTxt.text = allUpgradeData[selectedUpgrade].next2Amount.ToString();
                cur2AmountTxt.transform.parent.gameObject.SetActive(true);
            }
            else
                cur2AmountTxt.transform.parent.gameObject.SetActive(false);
            priceTxt.text = allUpgradeData[selectedUpgrade].price.ToString();

            ShowStars(stars, allUpgradeData[selectedUpgrade].level);

            // Max Upgrade
            if (allUpgradeData[selectedUpgrade].level >= allUpgradeData[selectedUpgrade].maxLevel)
            {
                nextAmountTxt.text = allUpgradeData[selectedUpgrade].curAmount.ToString();
                next2AmountTxt.text = allUpgradeData[selectedUpgrade].cur2Amount.ToString();
                GameText.Set(priceTxt, "ui_max", "MAX");
            }
        }

        #region GetSprite
        private Sprite GetImagePerLevel(UpgradeData _upgradedata)
        {
            Sprite _sprite = null;
            for (int i = 0; i < levelImages.upgradeImgs.Length; i++)
            {
                if (levelImages.upgradeImgs[i].objectType == _upgradedata.objectType && levelImages.upgradeImgs[i].isMaking == _upgradedata.isMaking)
                {
                    _sprite = levelImages.upgradeImgs[i].allImages[Mathf.Clamp(_upgradedata.level, 0, levelImages.upgradeImgs[i].allImages.Length - 1)];
                    return _sprite;
                }
            }
            return _sprite;
        }

        public Sprite GetToppingImageAsLevel(ObjectType _objectType, bool isMaking = false)
        {
            for (int i = 0; i < allUpgradeData.Length; i++)
            {
                if (allUpgradeData[i].objectType == _objectType && allUpgradeData[i].isMaking == isMaking)
                {
                    for (int j = 0; j < levelImages.toppingImgs.Length; j++)
                    {
                        if (levelImages.toppingImgs[j].objectType == _objectType && levelImages.toppingImgs[j].isMaking == isMaking)
                        {
                            return levelImages.toppingImgs[j].allImages[Mathf.Clamp(allUpgradeData[i].level, 0, levelImages.toppingImgs[j].allImages.Length - 1)];
                        }
                    }
                }
            }
            return null;
        }

        public BaseCookImages GetCookBaseImageAsLevel(ObjectType _objectType)
        {
            if (_objectType == ObjectType.CoockedBase1)
            {
                for (int i = 0; i < allUpgradeData.Length; i++)
                {
                    if (allUpgradeData[i].objectType == ObjectType.CoockedBase1 && !allUpgradeData[i].isMaking)
                    {
                        return levelImages.cookBase1Images[Mathf.Clamp(allUpgradeData[i].level, 0, levelImages.cookBase1Images.Length - 1)];
                    }
                }
            }
            else if (_objectType == ObjectType.CoockedBase2)
            {
                for (int i = 0; i < allUpgradeData.Length; i++)
                {
                    if (allUpgradeData[i].objectType == ObjectType.CoockedBase2 && !allUpgradeData[i].isMaking)
                    {
                        return levelImages.cookBase2Images[Mathf.Clamp(allUpgradeData[i].level, 0, levelImages.cookBase2Images.Length - 1)];
                    }
                }
            }
            return null;
        }

        //public Sprite[] GetJuiceFillImagesAsLevel() // Ishita
        //{
        //  for (int i = 0; i < allUpgradeData.Length; i++)
        // {
        //     if (allUpgradeData[i].objectType == ObjectType.JuiceMachine1)
        // {
        //    switch (allUpgradeData[i].level)
        //    {
        //     case 0:
        //         return levelImages.glass0FillImgs;
        //     case 1:
        //         return levelImages.glass1FillImgs;
        //     case 2:
        //         return levelImages.glass2FillImgs;
        //     default:
        //         break;
        // }
        //    }
        //    return null;
        //}
        public Sprite[] GetJuiceFillImagesAsLevel(ObjectType juiceType = ObjectType.JuiceMachine1) // Ishita
        {
            for (int i = 0; i < allUpgradeData.Length; i++)
            {
                // Glass upgrade (not the machine "making" upgrade) of this machine.
                if (allUpgradeData[i].objectType == juiceType && !allUpgradeData[i].isMaking)
                {
                    switch (allUpgradeData[i].level)
                    {
                        case 0:
                            return levelImages.glass0FillImgs;
                        case 1:
                            return levelImages.glass1FillImgs;
                        case 2:
                            return levelImages.glass2FillImgs;
                    }
                }
            }

            // Debug.LogError("No JuiceMachine found in UpgradeData!");
            return levelImages.glass0FillImgs; // ✅ fallback (VERY IMPORTANT)
        }

        public Sprite GetJuiceEmptyImageAsLevel(ObjectType juiceType = ObjectType.JuiceMachine1)
        {
            if (levelImages == null || levelImages.glassEmptyImgs == null || levelImages.glassEmptyImgs.Length == 0)
                return null;
            return levelImages.glassEmptyImgs[Mathf.Clamp(GetUpgradedLevel(juiceType, false), 0, levelImages.glassEmptyImgs.Length - 1)];
        }

        /// <summary>Empty cup that has the same shape as the filled coffee cup of the current upgrade.</summary>
        public Sprite GetCoffeeEmptyImageAsLevel()
        {
            if (levelImages == null || levelImages.coffeeEmptyImgs == null || levelImages.coffeeEmptyImgs.Length == 0)
                return null;
            return levelImages.coffeeEmptyImgs[Mathf.Clamp(GetUpgradedLevel(ObjectType.JuiceMachine2, false), 0, levelImages.coffeeEmptyImgs.Length - 1)];
        }

        public Sprite GetPickBaseImage(ObjectType _objectType, bool isMaking = false)
        {
            Sprite _sprite = null;
            for (int i = 0; i < levelImages.upgradeImgs.Length; i++)
            {
                if (levelImages.upgradeImgs[i].objectType == _objectType && levelImages.upgradeImgs[i].isMaking == isMaking)
                {
                    _sprite = levelImages.upgradeImgs[i].allImages[Mathf.Clamp(GetUpgradedLevel(_objectType, isMaking), 0, levelImages.upgradeImgs[i].allImages.Length - 1)];
                    return _sprite;
                }
            }
            return _sprite;
        }

        #endregion

        private int GetUpgradedLevel(ObjectType _objectType, bool isMaking = false)
        {
            for (int i = 0; i < allUpgradeData.Length; i++)
            {
                if (allUpgradeData[i].objectType == _objectType && allUpgradeData[i].isMaking == isMaking)
                {
                    return allUpgradeData[i].level;
                }
            }
            return 0;
        }
        private int GetDataFromLevel(int _base, int _inc, int _level)
        {
            int _price = _base;
            for (int i = 0; i < _level; i++)
            {
                _price += _inc;
            }
            return _price;
        }

        /// <summary>
        /// Select the proper upgrade data array by cart and refresh derived amounts.
        /// </summary>
        /*  private void SetUpgradeData() //Ishits old data
          {
              levelImages = LevelManager.Instance.AllLevelImages[upgradeLevelNo];
              levelName = levelImages.name;
              foreach (UpgradeData upgradeData in level1UpgradeData)
              {
                  upgradeData.upgradeBtn.gameObject.SetActive(false);
              }
              foreach (UpgradeData upgradeData in level2UpgradeData)
              {
                  upgradeData.upgradeBtn.gameObject.SetActive(false);
              }
              switch (upgradeLevelNo)
              {
                  case 0:
                      allUpgradeData = new UpgradeData[level1UpgradeData.Length];
                      allUpgradeData = level1UpgradeData;
                      break;
                  case 1:
                      allUpgradeData = new UpgradeData[level2UpgradeData.Length];
                      allUpgradeData = level2UpgradeData;
                      break;
                  case 2:
                      allUpgradeData = new UpgradeData[level2UpgradeData.Length];
                      allUpgradeData = level2UpgradeData;
                      break;
                  default:
                      break;
              }

              SetAllAmount();
          }*/
        private void SetUpgradeData() //Ishita Change karyu level 2 upgread data level3 ma pan add karya.
        {
            LevelImages[] images = LevelManager.Instance.AllLevelImages;
            levelImages = images[Mathf.Clamp(upgradeLevelNo, 0, images.Length - 1)];
            foreach (UpgradeData upgradeData in level1UpgradeData)
            {
                upgradeData.upgradeBtn.gameObject.SetActive(false);
            }
            foreach (UpgradeData upgradeData in level2UpgradeData)
            {
                upgradeData.upgradeBtn.gameObject.SetActive(false);
            }
            // Truck 1 has its own upgrades; trucks 2, 3 and 4 share the Level 2 upgrades.
            if (upgradeLevelNo <= 0)
            {
                levelName = "Level1";
                allUpgradeData = level1UpgradeData;
            }
            else
            {
                levelName = "Level2Shared"; // SAME KEY
                allUpgradeData = level2UpgradeData;
            }

            SetAllAmount();
        }

        /// <summary>
        /// Mark all objects present in the level as unlocked for upgrades.
        /// </summary>
        public void SetAllUnlock(LevelConfig _levelConfig)
        {
            int _total = _levelConfig.ObjectsForLevel.Length;
            for (int i = 0; i < _total; i++)
            {
                SetUnlock(_levelConfig.ObjectsForLevel[i].objectType);
            }
        }

        private void SetUnlock(ObjectType _objectType)
        {
            if (allUpgradeData.Length <= 0)
                return;
            int _total = allUpgradeData.Length;
            for (int i = 0; i < _total; i++)
            {
                if (allUpgradeData[i].objectType == _objectType)
                {
                    allUpgradeData[i].unlocked = true;
                    PlayerPrefs.SetInt(levelName + _objectType.ToString() + "Unlocked", 1);

                }
            }
        }
    }
}
