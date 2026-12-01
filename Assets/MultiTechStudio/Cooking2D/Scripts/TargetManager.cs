using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// Tracks and updates level targets, rewards, combo logic, and related UI.
    /// </summary>
    public class TargetManager : MonoBehaviour
    {
        private GameManager gameManager;
        private BoosterManager boosterManager;

        public TargetType targetType;
        public int targetAmount;

        public TargetLimit targetLimit;
        public bool isFailTarget;
        public TargetFail targetFail;
        [Header("Reward Things")]
        public RewardType rewardType;
        public int rewardAmount = 1;
        public int rewardMul = 1;

        private int coinEarned = 0;

        private int orderRemain;
        private int orderTotal;

        private int dishesCount = 0;
        private int smilesCount = 0;
        private int likesCount = 0;

        private bool isComboStart;
        private float timerCombo;
        private int comboStreak;

        [Header("PlayerPrefs Strings")]
        private string giveReward = "GiveReward";
        private string giveRewardCoins = "GiveRewardCoins";
        private string giveRewardType = "GiveRewardType";
        private string giveRewardTypeDiamond = "Diamond";
        private string giveRewardTypeKey = "Key";
        private string giveRewardAmount = "GiveRewardAmount";

        // Start is called before the first frame update
        /// <summary>
        /// Grant any pending rewards stored in PlayerPrefs.
        /// </summary>
        void Start()
        {
            if (PlayerPrefs.GetInt(giveReward, 0) <= 0)
                return;

            // Only a level whose win screen really showed gives its coins / key. Leaving a
            // level with Home (or closing the game) must never give anything.
            if (PlayerPrefs.GetInt(GiveRewardWon, 0) != 1)
            {
                ClearLevelReward();
                return;
            }
            StartCoroutine(GiveLevelRewardWhenHomeReady());
        }

        // Set when the win screen shows (SuccessCanvas), cleared when the reward is given.
        private const string GiveRewardWon = "GiveRewardWon";

        /// <summary>The win screen is on screen: the saved level reward may be given on Home.</summary>
        public static void ConfirmLevelWon()
        {
            if (PlayerPrefs.GetInt("GiveReward", 0) > 0)
            {
                PlayerPrefs.SetInt(GiveRewardWon, 1);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Forget any saved level reward (nothing is given).</summary>
        private void ClearLevelReward()
        {
            PlayerPrefs.SetInt(giveReward, 0);
            PlayerPrefs.SetInt(GiveRewardWon, 0);
            PlayerPrefs.SetInt(giveRewardCoins, 0);
            PlayerPrefs.SetInt(giveRewardAmount, 0);
            PlayerPrefs.DeleteKey(giveRewardType);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// The win reward used to be given on the very first frame of the Home scene: the top bar
        /// was not laid out yet and the loading screen was still on top, so the coins flew to the
        /// wrong place / were not seen and the counter jumped. Wait a moment until Home is on screen.
        /// (The reward flag stays set until it is given, so nothing is lost if the game is closed.)
        /// </summary>
        private IEnumerator GiveLevelRewardWhenHomeReady()
        {
            yield return null;
            yield return new WaitForSeconds(0.6f);
            Canvas.ForceUpdateCanvases();
            GiveLevelReward();
        }

        // Update is called once per frame
        /// <summary>
        /// Handle combo timer updates during gameplay.
        /// </summary>
        void Update()
        {
            if (!UiManager.IsPlaying)
                return;

            if (isComboStart)
            {
                timerCombo += Time.deltaTime;
                if (timerCombo >= gameManager.comboTimer)
                {
                    isComboStart = false;
                    timerCombo = 0;
                    comboStreak = 0;
                }
                UpdateComboUi();
            }
            else if (timerCombo > 0)
            {
                timerCombo = 0;
                comboStreak = 0;
                UpdateComboUi();
            }
        }

        /// <summary>
        /// Decrease remaining timer orders and check level end when timer reaches zero.
        /// </summary>
        private void TargetTimer()
        {
            if (targetLimit != TargetLimit.Timer)
                return;
            if (IceCreamTutorial.IsRunning)
                return; // the level clock waits for the ice cream tutorial
            orderRemain--;
            if (orderRemain <= 0)
            {
                orderRemain = 0;
                CheckForLevelPass();
                CancelInvoke(nameof(TargetTimer));
            }
            UpdateUi(false);
        }

        /// <summary>
        /// Evaluate target completion and trigger win/lose after a short delay.
        /// </summary>
        public void CheckForLevelPass()
        {
            UpdateResultUi();
            if (GetTargetCurAmount() >= targetAmount)
            {
                this.Wait(2, () =>
                {
                    if (!UiManager.IsPlaying)
                        return; // the level was already left / ended
                    SetLevelReward();
                    UiManager.Instance.StateOfGame = GameState.Win;
                });
            }
            else
                this.Wait(2, () => UiManager.Instance.StateOfGame = GameState.Loss);
        }

        /// <summary>
        /// Update counters and combo state when an order is completed.
        /// </summary>


        public void OrderCompleted(int _coinReward, bool _mainOrderComplete, int _noOfSmile, bool _countAsDish = false)
        {
            // --------------------------------------------------
            // SMILES / LIKES
            // --------------------------------------------------
            smilesCount += _noOfSmile;
            likesCount += (_noOfSmile / 2);

            // --------------------------------------------------
            // ORDER LIMIT
            // Only decrease order count when the complete main
            // order is served.
            // --------------------------------------------------
            if (_mainOrderComplete && targetLimit == TargetLimit.Order)
            {
                orderRemain--;

                if (orderRemain < 0)
                    orderRemain = 0;
            }

            // --------------------------------------------------
            // COIN + COMBO
            // --------------------------------------------------
            if (_coinReward > 0)
            {
                int earnedCoin = _coinReward * rewardMul;

                // Combo bonus
                if (isComboStart)
                {
                    earnedCoin += _coinReward * rewardMul;
                }

                coinEarned += earnedCoin;

                // Start / continue combo
                isComboStart = true;
                timerCombo = 0;
                comboStreak++;
            }

            // --------------------------------------------------
            // DISH COUNT
            // --------------------------------------------------
            // Pizza / GarlicBread / Cupcake can explicitly tell
            // TargetManager that this completed item is a dish.
            if (_countAsDish)
            {
                dishesCount++;
            }
            // Normal dish order:
            // If it has a coin reward, it is also counted as a dish.
            else if (_coinReward > 0)
            {
                dishesCount++;
            }

            // --------------------------------------------------
            // UPDATE TARGET UI
            // --------------------------------------------------
            AnimateTargetUi();
            UpdateUi(true);
        }


        /// <summary>
        /// If fail targets are enabled and matched, immediately evaluate level pass.
        /// </summary>
        public void CheckFailTarget(TargetFail _targetFail)
        {
            if (!isFailTarget)
                return;
            if (targetFail == _targetFail)
                CheckForLevelPass();
        }

        /// <summary>
        /// Animate target UI punch and progress bar.
        /// </summary>
        public void AnimateTargetUi()
        {
            gameManager.targetTypeImg.transform.DOPunchScale(Vector3.one * 0.15f, 0.5f, 5).OnComplete(() => gameManager.targetTypeImg.transform.DOScale(Vector3.one, 0.1f));
            gameManager.targetFillBar.DOFillAmount((float)GetTargetCurAmount() / (float)targetAmount, 1);
            gameManager.targetAmmountTxt.text = GetTargetCurAmount() + "/" + targetAmount;
        }

        private void UpdateUi(bool isFillbar = true)
        {
            gameManager.orderNoTxt.text = orderRemain.ToString();
            //To not Update in Play screen
            if (!isFillbar)
                return;
            gameManager.targetFillBar.fillAmount = (float)GetTargetCurAmount() / (float)targetAmount;
            gameManager.targetAmmountTxt.text = GetTargetCurAmount() + "/" + targetAmount;
        }

        private void UpdateComboUi()
        {
            gameManager.comboFillBar.fillAmount = (float)comboStreak / 5.0f;
            if (isComboStart)
                gameManager.comboTimerFillBar.fillAmount = (gameManager.comboTimer - timerCombo) / gameManager.comboTimer;
            else
                gameManager.comboTimerFillBar.fillAmount = 0;
        }

        /// <summary>
        /// Populate result screen UI with target and reward info.
        /// </summary>
        private void UpdateResultUi()
        {
            foreach (UnityEngine.UI.Image _img in gameManager.resultTargetImg)
            {
                _img.sprite = gameManager.GetTargetSprite(targetType);
            }
            foreach (var _text in gameManager.resultTargetTxt)
            {
                _text.text = GetTargetCurAmount().ToString();
            }

            foreach (UnityEngine.UI.Image _img in gameManager.resultRewardImg)
            {
                _img.sprite = gameManager.GetRewardSprite(rewardType);
            }
            foreach (var _text in gameManager.resultRewardTxt)
            {
                _text.text = rewardAmount.ToString();
            }
        }

        /// <summary>
        /// Persist reward info to PlayerPrefs for collection on the next load.
        /// </summary>
        private void SetLevelReward()
        {
            PlayerPrefs.SetInt(giveReward, 1);
            PlayerPrefs.SetInt(GiveRewardWon, 0); // set when the win screen shows
            PlayerPrefs.SetInt(giveRewardCoins, coinEarned);
            PlayerPrefs.DeleteKey(giveRewardType); // a coin level must not reuse the last key / diamond type
            switch (rewardType)
            {
                case RewardType.Diamond:
                    PlayerPrefs.SetString(giveRewardType, giveRewardTypeDiamond);
                    break;
                case RewardType.Key:
                    PlayerPrefs.SetString(giveRewardType, giveRewardTypeKey);
                    KeyCollectFx.RememberWonLevel(LevelManager.LevelIndex); // key flies from this level on the Home map
                    break;
            }
            PlayerPrefs.SetInt(giveRewardAmount, rewardAmount);
        }

        /// <summary>
        /// Collect pending rewards and apply to player inventory.
        /// </summary>
        private void GiveLevelReward()
        {
            string _giveRewardType = PlayerPrefs.GetString(giveRewardType, null);
            int _giveRewardAmount = PlayerPrefs.GetInt(giveRewardAmount, 0);
            int _giveRewardCoins = PlayerPrefs.GetInt(giveRewardCoins, 0);

            // Cleared BEFORE giving: if anything below fails, the same reward is never given
            // again on the next Home.
            ClearLevelReward();

            if (_giveRewardType == giveRewardTypeDiamond)
                Extensions.DiamondAdder(_giveRewardAmount);
            else if (_giveRewardType == giveRewardTypeKey)
            {
                int _keysBefore = UiManager.TotalKey;
                Extensions.KeyAdder(_giveRewardAmount);
                KeyCollectFx.Play(_keysBefore, _giveRewardAmount); // key flies from the won level to the lock
            }

            Extensions.ScoreAdder(_giveRewardCoins);
            if (GoogleLogin.instance != null)
                GoogleLogin.SaveToCloud();
        }

        /// <summary>
        /// Configure target and reward data from the provided level config and update UI.
        /// </summary>
        /// <summary>
        /// The Goal panel (target icon, count...) must be drawn above the customers' order
        /// bubbles. It is found from the target icon it holds.
        /// </summary>
        private void DrawGoalUiAboveOrders()
        {
            if (gameManager == null || gameManager.targetTypeImg == null)
                return;

            Transform goalUi = gameManager.targetTypeImg.transform;
            while (goalUi != null && goalUi.name != "Goal Ui")
                goalUi = goalUi.parent;
            if (goalUi == null)
                return;

            // Order bubbles that would sit under the panel move down (see GoalUiSpace).
            GoalUiSpace.Register(goalUi as RectTransform);

            if (goalUi.GetComponent<UiSortOrder>() != null)
                return;

            goalUi.gameObject.AddComponent<UiSortOrder>();
        }

        public void SetData(LevelConfig levelConfig)
        {
            gameManager = GameManager.instance;
            boosterManager = gameManager.boosterManager;
            targetType = levelConfig.targetType;
            targetAmount = levelConfig.targetAmount;

            targetLimit = levelConfig.targetLimit;
            isFailTarget = levelConfig.isFailTarget;
            targetFail = levelConfig.targetFail;

            rewardType = levelConfig.rewardType;
            rewardAmount = levelConfig.rewardAmount;

            DrawGoalUiAboveOrders();

            switch (targetType)
            {
                case TargetType.Coin:
                    gameManager.targetTypeImg.sprite = gameManager.targetCoinSprite;
                    break;
                case TargetType.Dishes:
                    gameManager.targetTypeImg.sprite = gameManager.targetDishSprite;
                    break;
                case TargetType.Smiles:
                    gameManager.targetTypeImg.sprite = gameManager.targetSmileSprite;
                    break;
                case TargetType.Likes:
                    gameManager.targetTypeImg.sprite = gameManager.targetLikeSprite;
                    break;
            }
            switch (targetLimit)
            {
                case TargetLimit.Order:
                    gameManager.targetLimitImg.sprite = gameManager.targetOrderSprite;
                    orderRemain = levelConfig.allOrders.Length;
                    orderTotal = orderRemain;
                    break;
                case TargetLimit.Timer:
                    gameManager.targetLimitImg.sprite = gameManager.targetTimerSprite;
                    orderRemain = levelConfig.timer;
                    orderTotal = orderRemain;
                    CancelInvoke(nameof(TargetTimer));
                    InvokeRepeating(nameof(TargetTimer), 2, 1);
                    break;
            }
            if (isFailTarget)
            {
                switch (targetFail)
                {
                    case TargetFail.Angry:
                        gameManager.targetFailImg.sprite = gameManager.targetAngrySprite;
                        break;
                    case TargetFail.Burn:
                        gameManager.targetFailImg.sprite = gameManager.targetBurnSprite;
                        break;
                    case TargetFail.Waste:
                        gameManager.targetFailImg.sprite = gameManager.targetWasteSprite;
                        break;
                    default:
                        break;
                }
                gameManager.targetFailImg.gameObject.SetActive(true);
            }
            else
                gameManager.targetFailImg.gameObject.SetActive(false);
            UpdateUi();
            UpdateComboUi();
        }

        private int GetTargetCurAmount()
        {
            int _fillThings = 0;
            switch (targetType)
            {
                case TargetType.Coin:
                    _fillThings = coinEarned;
                    break;
                case TargetType.Dishes:
                    _fillThings = dishesCount;
                    break;
                case TargetType.Smiles:
                    _fillThings = smilesCount;
                    break;
                case TargetType.Likes:
                    _fillThings = likesCount;
                    break;
                default:
                    break;
            }
            return _fillThings;
        }
    }
}
