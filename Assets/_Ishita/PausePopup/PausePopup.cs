using System.Collections.Generic;
using MultiTechStudio.Cooking2D;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The game stops (timeScale 0) while it is open. It shows every booster:
///   • boosters the player has can be picked; Continue starts them right away in this level
///   • boosters the player has none of show a "+": tapping it opens Not Enough Boost to buy some
///   • the booster the player has the most of is marked "Recommended"
/// Continue = back to the game. Exit = back to Home.
///
/// Built by Tools > Pause Popup > Build Popups. One card (the first child of the booster row)
/// is the model; one copy is made per booster.
/// </summary>
public class PausePopup : AnimatedPopup
{
    public static PausePopup Instance { get; private set; }

    /// <summary>True while the game is stopped by this popup.</summary>
    public static bool IsPaused { get; private set; }

    [Header("Texts")]
    [SerializeField] private Text titleText;
    [SerializeField] private Text messageText;

    [Header("Boosters")]
    [SerializeField] private Transform boosterRow;
    [SerializeField] private BoosterSlotUI boosterCardModel;

    [Header("Buttons")]
    [Tooltip("The pause button in the play screen.")]
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button exitButton;

    [Header("Buying")]
    [SerializeField] private NotEnoughBoosterPopup notEnoughPopup;

    private readonly List<BoosterSlotUI> cards = new List<BoosterSlotUI>();
    private readonly HashSet<BoosterType> picked = new HashSet<BoosterType>();
    private float timeScaleBeforePause = 1f;

    protected override void Awake()
    {
        base.Awake();
        Instance = this;

        if (pauseButton != null) pauseButton.onClick.AddListener(Open);
        if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
        if (exitButton != null) exitButton.onClick.AddListener(OnExit);
        if (boosterCardModel != null) boosterCardModel.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
        // Scene reloaded while paused: never leave the game frozen.
        if (IsPaused)
            Resume();
    }

    /// <summary>The app went to the background in the middle of a level: come back paused.</summary>
    private void OnApplicationPause(bool appPaused)
    {
        if (appPaused && !IsPaused && CanPause())
            Open();
    }

    // ------------------------------------------------------------------ open / close

    private static bool CanPause()
    {
        return UiManager.Instance != null && UiManager.IsPlaying && !IceCreamTutorial.IsRunning;
    }

    public void Open()
    {
        if (IsOpen || !CanPause())
            return;

        IsPaused = true;
        timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        picked.Clear();
        ShowPopup();
        RefreshCards(true);
    }

    private void OnContinue()
    {
        Punch(continueButton.transform);
        StartPickedBoosters();
        HidePopup(Resume);
    }

    private void OnExit()
    {
        Punch(exitButton.transform);
        Resume();
        // Same as the Home button of the play screen.
        UiManager.Instance.ResetTries();
        UiManager.Instance.HomeScreenLoad();
    }

    private void Resume()
    {
        IsPaused = false;
        Time.timeScale = timeScaleBeforePause;
    }

    // ------------------------------------------------------------------ boosters

    private void StartPickedBoosters()
    {
        BoosterManager boosters = BoosterManager.instance;
        if (boosters == null || picked.Count == 0)
            return;

        bool anyStarted = false;
        foreach (BoosterType type in picked)
            anyStarted |= boosters.UseBoosterNow(type);
        picked.Clear();

        if (anyStarted && LevelController.instance != null)
            LevelController.instance.RefreshBoosters();
    }

    /// <summary>Fills one card per booster. The booster the player has the most of gets "Recommended".</summary>
    private void RefreshCards(bool animate)
    {
        BoosterManager boosters = BoosterManager.instance;
        if (boosters == null || boosters.allBoosters == null || boosterCardModel == null)
            return;

        BoosterData recommended = null;
        foreach (BoosterData data in boosters.allBoosters)
            if (data != null && !data.isActive && data.count > 0 && (recommended == null || data.count > recommended.count))
                recommended = data;

        int shown = 0;
        foreach (BoosterData data in boosters.allBoosters)
        {
            if (data == null || data.booster == BoosterType.Null)
                continue;

            BoosterSlotUI card = CardAt(shown);
            card.gameObject.SetActive(true);
            card.Show(data, data == recommended, picked.Contains(data.booster), OnCardTapped);
            if (animate)
                card.PlayAppear(0.12f + shown * 0.06f);
            shown++;
        }

        for (int i = shown; i < cards.Count; i++)
            cards[i].gameObject.SetActive(false);
    }

    private BoosterSlotUI CardAt(int index)
    {
        while (cards.Count <= index)
            cards.Add(Instantiate(boosterCardModel, boosterRow != null ? boosterRow : boosterCardModel.transform.parent));
        return cards[index];
    }

    private void OnCardTapped(BoosterSlotUI card)
    {
        BoosterData data = BoosterManager.instance != null ? BoosterManager.instance.Find(card.Type) : null;
        if (data == null)
            return;
        Vibrate();

        if (data.isActive)
        {
            Shake(card.transform);   // already helping in this level
            return;
        }

        if (data.count <= 0)
        {
            Punch(card.transform);
            if (notEnoughPopup != null)
                notEnoughPopup.Open(card.Type, OnBoosterBought);
            return;
        }

        bool nowPicked = !picked.Contains(card.Type);
        if (nowPicked) picked.Add(card.Type);
        else picked.Remove(card.Type);
        card.SetPicked(nowPicked);
    }

    /// <summary>Bought from Not Enough Boost: it is picked for the player straight away.</summary>
    private void OnBoosterBought(BoosterType type)
    {
        picked.Add(type);
        RefreshCards(false);

        foreach (BoosterSlotUI card in cards)
            if (card.isActiveAndEnabled && card.Type == type)
                card.SetPicked(true);
    }
}
