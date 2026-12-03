using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;


namespace MultiTechStudio.Cooking2D
{
    /// <summary>
    /// High-level game states controlling UI flow and gameplay lifecycle.
    /// </summary>
    public enum GameState
    {
        Splash,
        BeforePlay,
        Play,
        Closed,
        Win,
        Loss
    }

    [Serializable]
    /// <summary>
    /// References to all canvases used across the game.
    /// </summary>
    public class AllCanvases
    {
        public HomeCanvas home;
        public PlayCanvas playArea;
        public SuccessCanvas success;
        public GameOverCanvas gameOver;
        public PersistentCanvas persistent;
        public GameObject loading;
    }

    /// <summary>
    /// Controls UI state transitions, currency displays, and level start/finish flows.
    /// </summary>
    public class UiManager : MonoBehaviour
    {
        public static UiManager Instance;

        public UnityEvent splash = new UnityEvent();
        public UnityEvent play = new UnityEvent();
        public UnityEvent beforePlay = new UnityEvent();
        public UnityEvent fail = new UnityEvent();
        public UnityEvent win = new UnityEvent();

        public const string CoinString = "Coins";

        public const string LvlName = "Level";
        public const string LvlDisplay = "LvlDisplay";

        public UnityAction levelStartExtraCalls;
        public UnityAction onBeforePlayStartExtraCalls;
        public static bool IsPlaying => Instance.StateOfGame == GameState.Play;
        public static bool ClosedGamePlay => Instance.StateOfGame == GameState.Closed;

        private static bool IsBeforePlay => Instance.StateOfGame == GameState.BeforePlay;

        public static bool NotPlayAndClosed => !IsPlaying && !ClosedGamePlay && !IsBeforePlay;
        private static int TotalLevels => LevelManager.Instance.AllLevelPrefabs.Length;

        public bool WaitToStart;


        public GameState StateOfGame
        {
            get => stGame;
            set
            {
                stGame = value;
                switch (stGame)
                {
                    case GameState.Splash:
                        splash.Invoke();
                        break;
                    case GameState.BeforePlay:
                        beforePlay?.Invoke();
                        break;
                    case GameState.Play:
                        play.Invoke();
                        break;
                    case GameState.Loss:
                        StartCoroutine(CallGameOverCanvas(timer));
                        break;
                    case GameState.Win:
                        StartCoroutine(CallSuccessCanvas(timer));
                        break;
                    case GameState.Closed:
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
        }

        [SerializeField] private GameState stGame;

        public float Timer
        {
            get => timer;
            set => timer = value;
        }

        [SerializeField] private float timer;

        public AllCanvases allCanvas;
        public CoinAnimation coinAddAnim;
        public CoinAnimation diamondAddAnim;
        public CoinAnimation keyAddAnim;

        public static int TotalCoins
        {
            get => PlayerPrefs.GetInt(CoinString, 100);
            set => PlayerPrefs.SetInt(CoinString, value);
        }
        public static int TotalDiamond
        {
            get => PlayerPrefs.GetInt("Diamond", 0);
            set => PlayerPrefs.SetInt("Diamond", value);
        }
        public static int TotalKey
        {
            get => PlayerPrefs.GetInt("Key", 0);
            set => PlayerPrefs.SetInt("Key", value);
        }
        public static int TotalEnergy
        {
            get => PlayerPrefs.GetInt("Energy", 0);
            set => PlayerPrefs.SetInt("Energy", value);
        }

        public GameObject tOPForBTnCanvas;
        public GameObject icecreempopup;
        public GameObject icecreamimage;
        public GameObject sideUi;
        public GameObject noadsbutton;

        [Header("LevelPanel")]
        public GameObject level1open;
        public GameObject level2open;
        public GameObject level3open;
        public GameObject level4open;

        [Header("UnlockLevelImages")]
        public GameObject level2unlockImage;
        public GameObject level3unlockImage;
        public GameObject level4unlockImage;
        public GameObject level2Upgread;
        [Tooltip("Locked truck pictures: hidden once that truck is unlocked (optional).")]
        public GameObject level2LockImage;
        public GameObject level3LockImage;
        public GameObject level4LockImage;

        [Header("Unlock Fx (chest opens / new truck)")]
        public UnlockFxAssets unlockFx = new UnlockFxAssets();

        public AudioSource bgaudio;

        #region Monobehavior Methods

        /// <summary>
        /// Initialize instance and set first-time game values.
        /// </summary>
        void Awake()
        {
            Instance = this;


            SetFirstGame();
        }

        /// <summary>
        /// Perform startup checks and frame rate setting.
        /// </summary>
        private void Start()
        {
            tOPForBTnCanvas.SetActive(false);
            icecreamimage.SetActive(false);
            level1open.SetActive(false);
            level2open.SetActive(false);
            level3open.SetActive(false);
            UpdateLevelUnlockImages();
#if !UNITY_EDITOR
            Application.targetFrameRate = 60;
#endif

            CheckForRestartGame();
        }


        #endregion

        #region Level Load Related

        /// <summary>
        /// Load home screen scene (index 0).
        /// </summary>
        public void HomeScreenLoad()
        {
            SceneManager.LoadScene(0);
        }
        public void LevelView() { OpenTruckPopup(0); }
        public void LevelViewClose() { CloseTruckPopup(0); }
        public void Level2View() { OpenTruckPopup(1); }
        public void Level2viewClose() { CloseTruckPopup(1); }
        public void Level3view() { OpenTruckPopup(2); }
        public void Level3viewClose() { CloseTruckPopup(2); }
        public void Level4view() { OpenTruckPopup(3); }
        public void Level4viewClose() { CloseTruckPopup(3); }

        private void OpenTruckPopup(int truck)
        {
            // A locked truck can't be opened: only after it is unlocked and its unlock animation played.
            if (!TruckKeys.IsUnlocked(truck) || !TruckKeys.AnimShown(truck))
                return;

            GameObject[] popups = TruckKeys.Popups();
            TruckLevelsPopup shared = TruckLevelsPopup.Get();
            if (shared != null)
            {
                // One popup for every truck: only its levels and upgrade items change.
                foreach (GameObject p in popups)
                    if (p != shared.gameObject)
                        SetActiveSafe(p, false);
                shared.Open(truck);
            }
            else
            {
                // Only one truck's levels at a time: close the one that was open before.
                for (int i = 0; i < popups.Length; i++)
                    SetActiveSafe(popups[i], i == truck);
            }
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
            LevelButtonMain.RefreshAll();   // chest counts are fresh every time
        }

        private void CloseTruckPopup(int truck)
        {
            TruckLevelsPopup shared = TruckLevelsPopup.Get();
            GameObject p = shared != null ? shared.gameObject : TruckKeys.Popups()[truck];
            if (p != null)
                p.SetActive(false);
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
            UpdateLevelUnlockImages();      // a truck opened from the chest animates now
        }

        /// <summary>Opens the levels popup of <paramref name="truck"/> (0..3), closing the others.</summary>
        public void OpenTruckLevels(int truck)
        {
            OpenTruckPopup(truck);
        }

        /// <summary>Closes every truck levels popup (a level was picked, its Level Confirm popup opens).</summary>
        public void CloseAllTruckLevels()
        {
            bool anyOpen = false;
            foreach (GameObject p in TruckKeys.Popups())
            {
                if (p != null && p.activeSelf)
                {
                    p.SetActive(false);
                    anyOpen = true;
                }
            }
            if (anyOpen)
                UpdateLevelUnlockImages();
        }

        /// <summary>Closes the levels popup of <paramref name="truck"/> (used after its chest opened).</summary>
        public void CloseTruckLevels(int truck)
        {
            CloseTruckPopup(truck);
        }

        /// <summary>
        /// Tapped a locked truck (or Play while the next level is in a locked truck):
        /// opens the previous truck's levels, scrolls to its chest and shows what is still needed.
        /// </summary>
        public void ShowTruckChest(int truck)
        {
            if (truck < 0 || truck >= TruckKeys.TruckCount)
                return;
            OpenTruckLevels(truck);
            StartCoroutine(FocusChest(truck));
        }

        private IEnumerator FocusChest(int truck)
        {
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);   // popup open + chest placed

            LevelButtonMain chest = null;
            foreach (LevelButtonMain b in FindObjectsByType<LevelButtonMain>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && b.LockObj != null && b.LockObj.activeInHierarchy && b.Truck == truck)
                    chest = b;
            if (chest == null)
                yield break;

            RectTransform target = chest.KeyTargetRect;
            Canvas.ForceUpdateCanvases();
            yield return ScrollHomeTo(target, 0.6f);
            chest.PlayKeyHit();

            int need = TruckKeys.NeedFor(truck);
            int have = TruckKeys.ShownFor(truck);
            if (need > 0 && have < need)
            {
                yield return new WaitForSecondsRealtime(0.4f);
                KeyUnlockPopup.Open(have, need, target.GetComponentInParent<ScrollRect>());
            }
        }

        private Coroutine truckUnlockRoutine;

        /// <summary>
        /// Shows each truck locked / unlocked on Home. Truck 2..4 open when the previous truck's
        /// chest was opened (see TruckKeys). A truck opened for the first time plays its unlock
        /// animation once, as soon as Home is visible (levels popups closed).
        /// </summary>
        public void UpdateLevelUnlockImages()
        {
            GameObject[] unlockImgs = { level2unlockImage, level3unlockImage, level4unlockImage };
            GameObject[] lockImgs = { level2LockImage, level3LockImage, level4LockImage };
            bool anyNew = false;

            for (int i = 0; i < unlockImgs.Length; i++)
            {
                int truck = i + 1;
                bool open = TruckKeys.IsUnlocked(truck);
                if (open && !TruckKeys.AnimShown(truck))
                {
                    // Stays locked on screen until its unlock animation plays.
                    anyNew = true;
                    if (truckUnlockRoutine == null)
                    {
                        SetActiveSafe(unlockImgs[i], false);
                        SetActiveSafe(lockImgs[i], true);
                    }
                    continue;
                }
                SetActiveSafe(unlockImgs[i], open);
                SetActiveSafe(lockImgs[i], !open);
            }

            if (TruckKeys.IsUnlocked(1))
                SetActiveSafe(level2Upgread, true);

            if (anyNew && truckUnlockRoutine == null)
                truckUnlockRoutine = StartCoroutine(PlayTruckUnlocks());
        }

        private static void SetActiveSafe(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on)
                go.SetActive(on);
        }

        /// <summary>True when the trucks on Home are visible and nothing else is animating.</summary>
        private bool CanShowTruckUnlock()
        {
            if (StateOfGame == GameState.Play || KeyCollectFx.IsPlaying)
                return false;
            foreach (GameObject p in TruckKeys.Popups())
                if (p != null && p.activeInHierarchy)
                    return false;
            return level2unlockImage != null && level2unlockImage.transform.parent != null
                   && level2unlockImage.transform.parent.gameObject.activeInHierarchy;
        }

        private IEnumerator PlayTruckUnlocks()
        {
            GameObject[] unlockImgs = { level2unlockImage, level3unlockImage, level4unlockImage };
            GameObject[] lockImgs = { level2LockImage, level3LockImage, level4LockImage };

            for (int i = 0; i < unlockImgs.Length; i++)
            {
                int truck = i + 1;
                if (!TruckKeys.IsUnlocked(truck) || TruckKeys.AnimShown(truck))
                    continue;

                yield return new WaitUntil(CanShowTruckUnlock);
                yield return new WaitForSecondsRealtime(0.35f);
                yield return TruckUnlockAnimation(lockImgs[i], unlockImgs[i]);
                TruckKeys.SetAnimShown(truck);
            }
            truckUnlockRoutine = null;
        }

        /// <summary>Lock shakes and pops away, then the unlocked truck bounces in.</summary>
        private IEnumerator TruckUnlockAnimation(GameObject lockImg, GameObject unlockImg)
        {
            if (unlockImg == null)
                yield break;
            Transform look = lockImg != null ? lockImg.transform : unlockImg.transform;
            yield return ScrollHomeTo(look as RectTransform, 0.45f);

            // 1. Lock shakes harder and harder, then pops away.
            if (lockImg != null && lockImg.activeInHierarchy)
            {
                Transform lt = lockImg.transform;
                Vector3 lockScale = lt.localScale;
                lt.DOKill(true);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.MakeVibrate(VibrationType.Low);
                Sequence shake = DOTween.Sequence().SetUpdate(true).SetLink(lockImg);
                shake.Append(lt.DOShakeRotation(0.6f, new Vector3(0, 0, 14f), 18, 90, false));
                shake.Join(lt.DOScale(lockScale * 1.08f, 0.6f).SetEase(Ease.InQuad));
                shake.Append(lt.DOScale(lockScale * 1.25f, 0.12f).SetEase(Ease.OutQuad));
                shake.AppendCallback(() => UnlockFx.LockBreak(lt as RectTransform));
                shake.Append(lt.DOScale(Vector3.zero, 0.18f).SetEase(Ease.InBack));
                yield return shake.WaitForCompletion();
                lockImg.SetActive(false);
                lt.localScale = lockScale;
                lt.localRotation = Quaternion.identity;
            }

            // 2. Unlocked truck bounces in.
            Transform ut = unlockImg.transform;
            Vector3 baseScale = ut.localScale == Vector3.zero ? Vector3.one : ut.localScale;
            ut.DOKill(true);
            ut.localScale = Vector3.zero;
            unlockImg.SetActive(true);
            UnlockFx.TruckReveal(ut as RectTransform);
            if (AudioManager.Instance != null)
                AudioManager.Instance.MakeVibrate(VibrationType.Medium);

            Sequence pop = DOTween.Sequence().SetUpdate(true).SetLink(unlockImg);
            pop.Append(ut.DOScale(baseScale * 1.15f, 0.35f).SetEase(Ease.OutBack));
            pop.Append(ut.DOScale(baseScale, 0.15f).SetEase(Ease.OutQuad));
            pop.Append(ut.DOPunchRotation(new Vector3(0, 0, 8f), 0.5f, 8, 0.6f));
            for (int k = 0; k < 2; k++)
            {
                pop.Append(ut.DOScale(baseScale * 1.08f, 0.18f).SetEase(Ease.OutQuad));
                pop.Append(ut.DOScale(baseScale, 0.2f).SetEase(Ease.InOutSine));
            }
            pop.OnKill(() => { if (ut != null) { ut.localScale = baseScale; ut.localRotation = Quaternion.identity; } });
            yield return pop.WaitForCompletion();
        }

        /// <summary>Scrolls the Home trucks list so <paramref name="target"/> is in view.</summary>
        private IEnumerator ScrollHomeTo(RectTransform target, float time)
        {
            ScrollRect scroll = target != null ? target.GetComponentInParent<ScrollRect>() : null;
            if (scroll == null || scroll.content == null)
                yield break;

            Canvas.ForceUpdateCanvases();
            RectTransform content = scroll.content;
            RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            Vector3 local = content.InverseTransformPoint(target.TransformPoint(target.rect.center));
            Rect cr = content.rect, vr = view.rect;

            Vector2 from = new Vector2(scroll.horizontalNormalizedPosition, scroll.verticalNormalizedPosition);
            Vector2 want = from;
            if (cr.height - vr.height > 0.5f)
                want.y = 1f - Mathf.Clamp01((cr.yMax - local.y - vr.height * 0.5f) / (cr.height - vr.height));
            if (cr.width - vr.width > 0.5f)
                want.x = Mathf.Clamp01((local.x - cr.xMin - vr.width * 0.5f) / (cr.width - vr.width));

            scroll.StopMovement();
            float t = 0f;
            while (t < time)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / time);
                float e = -(Mathf.Cos(Mathf.PI * k) - 1f) / 2f;
                if (scroll.vertical) scroll.verticalNormalizedPosition = Mathf.Lerp(from.y, want.y, e);
                if (scroll.horizontal) scroll.horizontalNormalizedPosition = Mathf.Lerp(from.x, want.x, e);
                yield return null;
            }
        }
        public void OpenIceCreemPopup()
        {
            PopupAnimation.Show(icecreempopup);
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

        }
        public void CloseIceCreemPopup()
        {
            PopupAnimation.Hide(icecreempopup);
            AudioManager.Instance.MakeVibrate(VibrationType.Low);

        }
        /// <summary>
        /// If flagged to restart, reload and start gameplay immediately.
        /// </summary>
        private void CheckForRestartGame()
        {
            if (PlayerPrefs.GetInt("RestartGame") == 1)
            {
                PlayerPrefs.SetInt("RestartGame", 0);
                Play();
            }
        }

        /// <summary>
        /// Flag restart and reload the scene.
        /// </summary>
        public void RestartGame()
        {
            PlayerPrefs.SetInt("HideOfferOnRestart", 1);
            PlayerPrefs.Save();

            PlayerPrefs.SetInt("RestartGame", 1);

            sideUi.SetActive(false);
            AudioManager.Instance.MakeVibrate(VibrationType.Low);
            SceneManager.LoadScene(0);
        }

        /// <summary>
        /// Initialize persistent values and update coin UI.
        /// </summary>
        private void SetFirstGame()
        {
            if (PlayerPrefs.GetInt("Times") == 0)
            {
                PlayerPrefs.SetInt("Times", 1);
            }

            allCanvas.persistent.coinTxt.text = TotalCoins.ToString();
        }



        /// <summary>
        /// Mark current level complete and reset tries.
        /// </summary>
        public void IncrementLevel(int d)
        {

            LevelManager.Instance.LevelComplete();
            PlayerPrefs.SetInt("Tries", 0);
            GoogleLogin.SaveToCloud();

        }

        /// <summary>
        /// Set level by input text or randomize if out of range, then reload.
        /// </summary>
        public void SetLevel(Text txtLvl)
        {
            int d = int.Parse(txtLvl.text);
            if (d < 0 || d > TotalLevels)
            {
                int randomRange = Extensions.RandomNum(0, TotalLevels);
                LevelManager.LevelDisplay = d;
                LevelManager.LevelIndex = randomRange;
            }
            else
            {
                LevelManager.LevelIndex = d - 1;
                LevelManager.LevelDisplay = d;
            }

            PlayerPrefs.SetInt("Tries", 0);
            SceneManager.LoadScene(0);
        }

        #endregion

        #region Extra Methods

        #region Play Related Methods

        /// <summary>
        /// Transition to gameplay, optionally showing a countdown.
        /// </summary>
        public void Play()
        {
            bgaudio.Stop();
            tOPForBTnCanvas.SetActive(true);
            icecreamimage.SetActive(true);
            noadsbutton.SetActive(false);
            StateOfGame = GameState.BeforePlay;
            onBeforePlayStartExtraCalls?.Invoke();
            BoosterManager.instance.SetStartBooster();
            EventManager.NotifyLevelStarted();

            if (WaitToStart)
            {
                ShowWaitTimerTxt(3f, () =>
                {
                    levelStartExtraCalls?.Invoke();
                    StateOfGame = GameState.Play;
                    GameAnalyticsManager.Instance.SendLevelStartEvent(LevelManager.LevelDisplay);
                    LevelManager.Instance.LevelStartCall();
                });
            }
            else
            {
                StateOfGame = GameState.Play;
                GameAnalyticsManager.Instance.SendLevelStartEvent(LevelManager.LevelDisplay);
                LevelManager.Instance.LevelStartCall();
            }
        }

        /// <summary>
        /// Award coins based on level number and bonus, updates UI with animation.
        /// </summary>
        public void AwardCoins(int addedBonus, int levelNumber, float stepMultiplier = 1f)
        {

            int multiplier = Mathf.FloorToInt(levelNumber * stepMultiplier);
            var currentKillCoinInfluence = Random.Range(300 - multiplier, 900 + multiplier); // multiplier * 15;
            var randomChosen =
                Random.Range(200 + currentKillCoinInfluence - 120, 500 + currentKillCoinInfluence + 120);

            randomChosen += currentKillCoinInfluence;
            randomChosen += addedBonus;
            allCanvas.success.finalCoins += randomChosen;


            Extensions.ScoreAdder(allCanvas.success.finalCoins);
            SetCoinTextPlayArea(TotalCoins, 0.5f);
            Extensions.PlayRealAnim(allCanvas.playArea.coinAnims);
            GoogleLogin.SaveToCloud();


        }

        /// <summary>
        /// Award a small coin bonus for pooled events (e.g., combos), animate UI.
        /// </summary>
        public void AwardCoinsAtPool(int addedBonus, float stepMultiplier = 1f)
        {
            float multiplier = 10;
            var targetFlaw = Mathf.FloorToInt(
                multiplier * stepMultiplier);
            int randomChosen =
                Random.Range(120 + targetFlaw, 170 + targetFlaw);

            allCanvas.success.finalCoins =
                randomChosen + targetFlaw + addedBonus;
            Extensions.ScoreAdder(allCanvas.success.finalCoins);
            SetCoinTextPlayArea(TotalCoins);
            Extensions.PlayRealAnim(allCanvas.playArea.coinAnims);
            GoogleLogin.SaveToCloud();
        }

        /// <summary>
        /// Show a countdown text and invoke an action upon completion.
        /// </summary>
        public void ShowWaitTimerTxt(float totalDuration, UnityAction action)
        {
            DOVirtual.Float(totalDuration, 0f, totalDuration,
                    (someTimer) =>
                    {
                        string currentMain = Mathf.CeilToInt(someTimer).ToString();
                        if (Math.Abs(someTimer) > 0f)
                        {
                            allCanvas.playArea.PlayTxtAppearAnim(currentMain);
                        }
                    })
                .OnComplete(() => { action?.Invoke(); });
        }

        /// <summary>
        /// Animate coin counter text in the persistent HUD.
        /// </summary>
        public void SetCoinTextPlayArea(int coins, float duration = 1f)
        {
            allCanvas.persistent.coinTxt.DOText(coins.ToString(), duration);
        }

        private bool startMove;

        /// <summary>
        /// Trigger first call button via a drag UI element.
        /// </summary>
        public void SetForFirstCall()
        {
            if (startMove) return;

            if (!EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId)) return;

            if (!EventSystem.current.currentSelectedGameObject.CompareTag("UiDrag")) return;
            allCanvas.persistent.btn.onClick.Invoke();
            startMove = true;
        }

        #endregion

        #endregion

        #region Utilities Methods

        /// <summary>
        /// Toggle a game object active state.
        /// </summary>
        public void MakeTf(GameObject thisObject)
        {
            if (thisObject.activeInHierarchy)
            {
                thisObject.SetActive(false);
            }
            else if (!thisObject.activeInHierarchy)
            {
                thisObject.SetActive(true);
            }
        }

        /// <summary>
        /// Slow time briefly, then restore to normal.
        /// </summary>
        public void SlowFastTime(bool slowTime)
        {
            if (!slowTime)
            {
                Time.timeScale = 1f;
                return;
            }

            this.Wait(0.3f, () =>
            {
                Time.timeScale = 0.45f;
                this.Wait(1f, () => { SlowFastTime(false); });
            });
        }

        #endregion

        #region Canvas OnOffMethods

        /// <summary>
        /// Delay and then show success UI.
        /// </summary>
        private IEnumerator CallSuccessCanvas(float waitTime)
        {
            tOPForBTnCanvas.SetActive(false);
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(waitTime / 2f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForSeconds(waitTime / 2f);

            win.Invoke();
        }

        /// <summary>
        /// Delay and then show game over UI.
        /// </summary>
        private IEnumerator CallGameOverCanvas(float waitTime)
        {
            yield return new WaitForEndOfFrame();
            yield return new WaitForSeconds(waitTime);
            GameAnalyticsManager.Instance.SendLevelFailEvent(LevelManager.LevelDisplay);
            EventManager.NotifyLevelFinished(false);
            fail.Invoke();
            tOPForBTnCanvas.SetActive(false);
            icecreamimage.SetActive(false);
        }

        /// <summary>
        /// If player has retries queued, trigger the persistent play button.
        /// </summary>
        public void CheckRetries()
        {
            if (PlayerPrefs.GetInt("Tries") <= 0) return;
            allCanvas.persistent.btn.onClick.Invoke();
            ResetTries();
        }

        /// <summary>
        /// Increment the retry counter.
        /// </summary>
        public void SetTries()
        {
            PlayerPrefs.SetInt("Tries", PlayerPrefs.GetInt("Tries") + 1);
        }

        /// <summary>
        /// Consume energy if available and reset retry counter; otherwise log state.
        /// </summary>
        public void ResetTries()
        {
            PlayerPrefs.SetInt("HideOfferOnRestart", 1); PlayerPrefs.Save();
            // Check energy and use if available
            if (GameManager.instance.energyManager.CanPlay())
            {
                GameManager.instance.energyManager.UseEnergy();
                PlayerPrefs.SetInt("Tries", 0);
            }
            else
            {
                // Handle not enough energy case
                Debug.Log("Not enough energy to retry!");
            }
        }

        void OnApplicationQuit()
        {
            PlayerPrefs.Save();
        }

        #endregion
    }
    [System.Serializable]
    public class PlayerData
    {
        public int coins;
        public int diamond;
        public int key;
        public int energy;
        public int level;
        public Dictionary<string, int> UpgradeData = new Dictionary<string, int>();

        public Dictionary<string, int> boosters = new Dictionary<string, int>();
    }

}