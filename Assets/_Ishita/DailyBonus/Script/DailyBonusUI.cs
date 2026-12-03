using UnityEngine;
using UnityEngine.UI;
using TMPro;
using MultiTechStudio.Cooking2D;
using System;
using System.Collections.Generic;
using DG.Tweening;

public class DailyBonusUI : MonoBehaviour
{
    public GameObject coinPrefab;
    public GameObject diamondPrefab;
    public Transform parentofprefab;
    public DailyBonusCollector bonusCollector;
    public CoinAnimation coinAnimation;
    public CoinAnimation diamondAnimation;
    public GameObject dailybonusPanel;
    private const string DAILY_REWARD_DATE = "DAILY_REWARD_DATE";
    private const string CURRENT_DAY_CLIMEBTNINDEX = "CURRENT_DAY_CLIMEINDEX";

    public static DailyBonusUI Instance;
    public AudioSource buttonsound;

    [Header("7-Day Streak")]
    [Tooltip("Picture that marks a collected day (rewardStreak/streakcount/compliteStreak). " +
             "It is copied onto every collected day. Found by name if left empty.")]
    public Image streakMark;
    [Tooltip("The day numbers 1..7 of the streak bar, in order. Found by name if left empty.")]
    public RectTransform[] streakDays;

    private readonly List<Image> streakMarks = new List<Image>();

    private void Awake()
    {
        Instance = this;
    }
    void Start()
    {
        // The panel is opened by HomePopupFlow (after the limited time offer).
        CheckMissedDayReset();
        dailybonusPanel.SetActive(false);
    }

    public bool IsOpen => dailybonusPanel != null && dailybonusPanel.activeInHierarchy;

    /// <summary>Opens the Daily Bonus if today's reward is not collected yet. Returns false if not shown.</summary>
    public bool TryShowDailyBonus()
    {
        if (!CanShowDailyReward())
            return false;

        PopupAnimation.Show(dailybonusPanel);
        Dailybonusui();
        return true;
    }
    void CheckMissedDayReset()
    {
        if (!PlayerPrefs.HasKey(DAILY_REWARD_DATE))
            return;

        DateTime lastDate = DateTime.ParseExact(
            PlayerPrefs.GetString(DAILY_REWARD_DATE),
            "yyyyMMdd",
            null
        );

        int daysDiff = (DateTime.UtcNow.Date - lastDate.Date).Days;

        if (daysDiff > 1)
        {
            PlayerPrefs.SetInt(CURRENT_DAY_CLIMEBTNINDEX, 0);
            PlayerPrefs.DeleteKey(DAILY_REWARD_DATE);
            PlayerPrefs.Save();
        }
    }
    public void Dailybonusui()
    {
        int lastClaimedDay = PlayerPrefs.GetInt(CURRENT_DAY_CLIMEBTNINDEX, 0);

        // All 7 days were collected: a new streak starts today.
        if (lastClaimedDay >= bonusCollector.days.Count)
        {
            lastClaimedDay = 0;
            PlayerPrefs.SetInt(CURRENT_DAY_CLIMEBTNINDEX, 0);
            PlayerPrefs.Save();
        }

        // Opening it again must not add a second set of cards.
        for (int i = parentofprefab.childCount - 1; i >= 0; i--)
            Destroy(parentofprefab.GetChild(i).gameObject);

        ShowStreak(lastClaimedDay, false);

        for (int i = 0; i < bonusCollector.days.Count; i++)
        {
            var dayData = bonusCollector.days[i];

            // ✅ Select prefab based on reward type
            GameObject prefabToUse = (dayData.rewardType == RewardType.Coin) ? coinPrefab : diamondPrefab;

            GameObject task = Instantiate(prefabToUse, parentofprefab);

            Image[] images = task.GetComponentsInChildren<Image>();
            images[2].sprite = dayData.rewardIcon;

            Text[] texts = task.GetComponentsInChildren<Text>();
            texts[0].text = dayData.rewardAmount;
            GameText.Set(texts[1], "ui_day_n", "Day {0}", i + 1);

            Button collectBtn = task.GetComponentInChildren<Button>();
            MakeWholeCardClickable(task, collectBtn);
            int index = i;

            collectBtn.onClick.AddListener(() => CollectReward(dayData, collectBtn, index));
            collectBtn.interactable = (i == lastClaimedDay);
            Transform tick = task.transform.Find("RightTick"); // name exact match hovu joie

            if (tick != null)
            {
                // show tick if already claimed
                tick.gameObject.SetActive(i < lastClaimedDay);
            }
        }
    }
    /// <summary>
    /// The collect Button sits on the card background, but the reward picture, amount and
    /// "Day N" text on top of it caught the taps, so only the bare background worked.
    /// Those pictures/texts now let taps through, so a tap anywhere on the card collects.
    /// </summary>
    private static void MakeWholeCardClickable(GameObject card, Button collectBtn)
    {
        if (collectBtn == null)
            return;

        Graphic buttonGraphic = collectBtn.targetGraphic != null ? collectBtn.targetGraphic : collectBtn.GetComponent<Graphic>();
        foreach (Graphic graphic in card.GetComponentsInChildren<Graphic>(true))
        {
            if (graphic != buttonGraphic)
                graphic.raycastTarget = false;
        }
        if (buttonGraphic != null)
            buttonGraphic.raycastTarget = true;
    }

    public void CollectReward(DailyBonusCollector.DayReward dayData, Button clickedButton, int dayIndex)
    {
        buttonsound.Play();
        AudioManager.Instance.MakeVibrate(VibrationType.Low);
        Debug.Log("collectReword method call");
        int amount = int.Parse(dayData.rewardAmount);

        if (dayData.rewardType == RewardType.Coin)
        {
            Extensions.AddCoins(amount, coinAnimation);
            Debug.Log("Collect coins" + amount);
        }
        else if (dayData.rewardType == RewardType.Diamond)
        {
            Extensions.AddDiamonds(amount, diamondAnimation);
            Debug.Log("Collect Diamond" + amount);

        }

        PlayerPrefs.SetInt(CURRENT_DAY_CLIMEBTNINDEX, dayIndex + 1);
        PlayerPrefs.SetString(DAILY_REWARD_DATE, DateTime.UtcNow.ToString("yyyyMMdd"));
        PlayerPrefs.Save();

        clickedButton.interactable = false;

        // Today's day lights up on the streak bar, then the popup closes.
        ShowStreak(dayIndex + 1, true);
        DOVirtual.DelayedCall(0.8f, () => PopupAnimation.Hide(dailybonusPanel), ignoreTimeScale: true)
                 .SetLink(dailybonusPanel);
    }

    // ------------------------------------------------------------------ 7-day streak

    /// <summary>
    /// Marks the first <paramref name="collectedDays"/> days of the streak bar as collected.
    /// <paramref name="popNewest"/>: the last one pops in (it was collected just now).
    /// </summary>
    private void ShowStreak(int collectedDays, bool popNewest)
    {
        if (!FindStreakParts())
            return;

        for (int day = 0; day < streakDays.Length; day++)
        {
            bool collected = day < collectedDays;
            Image mark = StreakMarkFor(day);
            mark.gameObject.SetActive(collected);
            mark.transform.DOKill();
            mark.transform.localScale = Vector3.one;

            if (collected && popNewest && day == collectedDays - 1)
            {
                mark.transform.localScale = Vector3.zero;
                mark.transform.DOScale(1f, 0.45f).SetEase(Ease.OutBack, 2.5f).SetUpdate(true).SetLink(mark.gameObject);
                streakDays[day].DOKill(true);
                streakDays[day].DOPunchScale(Vector3.one * 0.35f, 0.45f, 6, 0.6f).SetUpdate(true).SetLink(streakDays[day].gameObject);
            }
        }
    }

    /// <summary>The mark of <paramref name="day"/> (0..6): the scene picture for the first day, copies for the others.</summary>
    private Image StreakMarkFor(int day)
    {
        if (streakMarks.Count == 0)
            streakMarks.Add(streakMark);

        while (streakMarks.Count <= day)
        {
            Image copy = Instantiate(streakMark, streakMark.transform.parent);
            copy.name = streakMark.name + " " + (streakMarks.Count + 1);
            // Right behind the numbers, like the original, so the number stays readable.
            copy.transform.SetSiblingIndex(streakMark.transform.GetSiblingIndex() + 1);
            streakMarks.Add(copy);
        }

        // Centred on its day number (same height as the original mark).
        Image mark = streakMarks[day];
        RectTransform rt = mark.rectTransform;
        rt.anchoredPosition = new Vector2(streakDays[day].anchoredPosition.x, streakMark.rectTransform.anchoredPosition.y);
        return mark;
    }

    /// <summary>Finds compliteStreak and the numbers 1..7 in the popup when they are not set in the Inspector.</summary>
    private bool FindStreakParts()
    {
        if (streakMark == null && dailybonusPanel != null)
        {
            foreach (Image image in dailybonusPanel.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "compliteStreak")
                {
                    streakMark = image;
                    break;
                }
            }
        }
        if (streakMark == null)
            return false;

        if (streakDays == null || streakDays.Length == 0)
        {
            Transform bar = streakMark.transform.parent;
            var days = new List<RectTransform>();
            for (int n = 1; n <= bonusCollector.days.Count; n++)
            {
                Transform number = bar.Find(n.ToString());
                if (number != null)
                    days.Add((RectTransform)number);
            }
            streakDays = days.ToArray();
        }
        return streakDays.Length > 0;
    }

    bool CanShowDailyReward()
    {
        string today = DateTime.UtcNow.ToString("yyyyMMdd");

        if (!PlayerPrefs.HasKey(DAILY_REWARD_DATE))
            return true;

        string lastDate = PlayerPrefs.GetString(DAILY_REWARD_DATE);
        return today != lastDate;
    }

}
