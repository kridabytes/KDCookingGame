using System.Collections.Generic;
using UnityEngine;
using MultiTechStudio.Cooking2D;
using DG.Tweening;

/// <summary>What kind of object was tapped (the same food type can be a tray, a stove or a plate).</summary>
public enum TutorialClickSource
{
    Tray,    // pick / topping / ingredient trays (ClickingObject)
    Cooker,  // stove or oven
    Plate,   // plates that are served
    Juice    // juice machine
}

/// <summary>
/// Gameplay hints.
///
/// ITEM HINTS (every truck-1 and truck-2 level): each item is taught only ONCE, the first time
/// the player meets it - meat, stove, plate and juice in Level 1, the new topping in Level 2 /
/// Level 5, and in truck 2 the bun, fish, cupcake, cheese and every other new topping. A hint
/// shows only when the item can really be used right now (a customer wants it and there is
/// room for it), one item at a time, and only that item can be tapped while it shows. Once it
/// is used the item is remembered and never hinted again (the juice hint is shown once in the
/// whole game). Between hints the player plays normally.
///
/// PIZZA TUTORIAL (Level 7): the old fixed step-by-step tutorial, unchanged.
/// </summary>
public class TutorialManager : MonoBehaviour
{
    public static TutorialManager instance;

    [Header("Hand Pointer")]
    public GameObject handPointer_L1;
    public GameObject handPointer_L2;

    private GameObject handPointer;

    [Header("Pizza Tutorial")]
    public Transform pizzabase;
    public Transform ovenclick;
    public Transform onionclick;
    public Transform capsicumClick;
    public Transform oliveClick;
    public Transform mushroomClick;
    public Transform pizzadish;

    [Header("Item hints")]
    [Tooltip("Item hints run in the first N trucks (1 = truck 1 only, 2 = trucks 1 and 2).")]
    public int itemHintTrucks = 2;
    [Tooltip("Pause after an item is used before the next hint may show.")]
    public float hintGap = 0.35f;

    /// <summary>Step of the pizza tutorial.</summary>
    public int step = 0;

    private bool pizzaTutorialRunning;
    private bool itemHintShowing;

    /// <summary>
    /// True while a hint is on screen (or the pizza tutorial runs). While true only the hinted
    /// object can be tapped, customers wait patiently, food does not burn and the dustbin is off.
    /// </summary>
    public bool isTutorialRunning => pizzaTutorialRunning || itemHintShowing;

    /// <summary>The fixed pizza tutorial is running (its taps are checked by LevelController).</summary>
    public bool IsPizzaTutorialRunning => pizzaTutorialRunning;

    private void Awake()
    {
        instance = this;
    }

    /// <summary>Current level (the one being played).</summary>
    private LevelController Level
    {
        get
        {
            if (LevelManager.Instance != null && LevelManager.Instance.ThisLevel != null)
                return LevelManager.Instance.ThisLevel;
            return LevelController.instance;
        }
    }

    // ================================================================== Start

    /// <summary>Called by LevelController.SetLevel for every level.</summary>
    public void StartTutorial()
    {
        StopAllHints();

        LevelController lc = Level;
        LevelConfig config = lc != null ? lc.levelConfig : null;
        if (config == null)
        {
            Debug.LogError("TutorialManager: LevelController or LevelConfig NULL");
            return;
        }

        int truck = TruckOfLevel(lc);
        if (truck < 0)
            return;

        bool truck2Ui = truck >= 1 || config.isLevel2Tutorial;
        TutorialHighlighter.instance.SetTutorialUI(truck2Ui);
        handPointer = truck2Ui ? handPointer_L2 : handPointer_L1;
        GameObject otherHand = truck2Ui ? handPointer_L1 : handPointer_L2;
        if (otherHand != null) otherHand.SetActive(false);
        if (handPointer == null)
        {
            Debug.LogError("TutorialManager: hand pointer NOT assigned");
            return;
        }
        handPointer.SetActive(false); // it pops in on the first hinted object

        // The dark layer above is also used by the ice cream tutorial (any truck);
        // item hints only run in the first trucks.
        if (truck >= itemHintTrucks)
            return;

        MarkOldTutorialsLearned();

        // Level 7: the fixed pizza tutorial, the first time only.
        if (config.isTutorialLevel && config.isPizzaLevel && PlayerPrefs.GetInt(LevelDoneKey(config.name), 0) != 1)
        {
            pizzaTutorialRunning = true;
            step = 0;
            ShowStep();
            return;
        }

        BuildItemSteps(config, truck);
    }

    private void StopAllHints()
    {
        if (showRoutine != null)
        {
            StopCoroutine(showRoutine);
            showRoutine = null;
        }
        pizzaTutorialRunning = false;
        itemHintShowing = false;
        shownStep = null;
        pendingSteps.Clear();
        HideHint();
    }

    /// <summary>0 = truck 1, 1 = truck 2, 2 = truck 3; -1 when unknown.</summary>
    private static int TruckOfLevel(LevelController lc)
    {
        switch (lc.gameObject.name)
        {
            case "Level01": return 0;
            case "Level02": return 1;
            case "Level03": return 2;
        }
        return TruckKeys.TruckOfButton(LevelManager.LevelIndex / 3);
    }

    // ================================================================== Item hints: what to teach

    private class ItemStep
    {
        public ObjectType type;           // what the tapped object reports
        public TutorialClickSource source;
        public string learnedKey;
    }

    private readonly List<ItemStep> pendingSteps = new List<ItemStep>();
    private ItemStep shownStep;
    private float nextCheckTime;

    private const string JuiceLearnedKey = "TutLearned_Juice";

    private static string LevelDoneKey(string configName) => "TutorialDone_Level_" + configName;

    private static string LearnedKey(int truck, ObjectType type, TutorialClickSource source)
    {
        // The juice hint is shown once in the whole game (Level 1), not again in truck 2.
        if (source == TutorialClickSource.Juice)
            return JuiceLearnedKey;
        // The same type is a different food in each truck (truck 2 has its own toppings).
        return "TutLearned_T" + truck + "_" + type + "_" + source;
    }

    private static bool IsLearned(string key) => PlayerPrefs.GetInt(key, 0) == 1;

    private static void SetLearned(string key)
    {
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Items of this level the player has not learned yet, in the order they are usually used.
    /// </summary>
    private void BuildItemSteps(LevelConfig config, int truck)
    {
        AddStepIfUsed(config, truck, ObjectType.PickBase1, ObjectType.PickBase1, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.Topping1, ObjectType.Topping1, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.CoockedBase1, ObjectType.CoockedBase1, TutorialClickSource.Cooker);
        AddStepIfUsed(config, truck, ObjectType.Topping2, ObjectType.Topping2, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.Topping3, ObjectType.Topping3, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.Topping4, ObjectType.Topping4, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.Topping5, ObjectType.Topping5, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.MainDish1, ObjectType.MainDish1, TutorialClickSource.Plate);

        AddStepIfUsed(config, truck, ObjectType.PickBase2, ObjectType.PickBase2, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.CoockedBase2, ObjectType.CoockedBase2, TutorialClickSource.Cooker);
        AddStepIfUsed(config, truck, ObjectType.MainDish2, ObjectType.MainDish2, TutorialClickSource.Plate);

        AddStepIfUsed(config, truck, ObjectType.CapCake, ObjectType.CapCake, TutorialClickSource.Tray);
        AddStepIfUsed(config, truck, ObjectType.CapCake, ObjectType.CapCake, TutorialClickSource.Cooker);
        AddStepIfUsed(config, truck, ObjectType.CapCake, ObjectType.CupcakePlate, TutorialClickSource.Plate);

        AddStepIfUsed(config, truck, ObjectType.JuiceMachine1, ObjectType.JuiceMachine1, TutorialClickSource.Juice);
        AddStepIfUsed(config, truck, ObjectType.JuiceMachine2, ObjectType.JuiceMachine2, TutorialClickSource.Juice);

        nextCheckTime = 0f;
        if (pendingSteps.Count > 0)
            Debug.Log("Item hints this level: " + pendingSteps.Count);
    }

    /// <param name="levelObject">Object that must be placed in this level for the step to exist.</param>
    private void AddStepIfUsed(LevelConfig config, int truck, ObjectType levelObject, ObjectType type, TutorialClickSource source)
    {
        if (!HasObject(config, levelObject))
            return;
        string key = LearnedKey(truck, type, source);
        if (IsLearned(key))
            return;
        foreach (ItemStep s in pendingSteps)
            if (s.learnedKey == key)
                return; // JuiceMachine1 and 2 share one key
        pendingSteps.Add(new ItemStep { type = type, source = source, learnedKey = key });
    }

    private static bool HasObject(LevelConfig config, ObjectType type)
    {
        if (config.ObjectsForLevel == null)
            return false;
        foreach (ObjectAsPerLevel obj in config.ObjectsForLevel)
            if (obj != null && obj.objectType == type && obj.noOfObject > 0)
                return true;
        return false;
    }

    /// <summary>
    /// Players who already finished the old fixed tutorials (or those levels) must not be taught
    /// the same items again.
    /// </summary>
    private static void MarkOldTutorialsLearned()
    {
        if (OldLevelDone("Level01_1"))
        {
            SetLearnedQuiet(LearnedKey(0, ObjectType.PickBase1, TutorialClickSource.Tray));
            SetLearnedQuiet(LearnedKey(0, ObjectType.CoockedBase1, TutorialClickSource.Cooker));
            SetLearnedQuiet(LearnedKey(0, ObjectType.MainDish1, TutorialClickSource.Plate));
            SetLearnedQuiet(JuiceLearnedKey);
        }
        if (OldLevelDone("Level02_1"))
            SetLearnedQuiet(LearnedKey(0, ObjectType.Topping3, TutorialClickSource.Tray));
        if (OldLevelDone("Level05_1"))
            SetLearnedQuiet(LearnedKey(0, ObjectType.Topping2, TutorialClickSource.Tray));
        if (OldLevelDone("Level16_1"))
        {
            SetLearnedQuiet(LearnedKey(1, ObjectType.PickBase1, TutorialClickSource.Tray));
            SetLearnedQuiet(LearnedKey(1, ObjectType.Topping1, TutorialClickSource.Tray));
            SetLearnedQuiet(LearnedKey(1, ObjectType.CoockedBase1, TutorialClickSource.Cooker));
            SetLearnedQuiet(LearnedKey(1, ObjectType.MainDish1, TutorialClickSource.Plate));
            SetLearnedQuiet(JuiceLearnedKey);
        }
    }

    // Old tutorial finished, or the level itself was won (its config name is saved on a win).
    private static bool OldLevelDone(string configName)
    {
        return PlayerPrefs.GetInt(LevelDoneKey(configName), 0) == 1 || PlayerPrefs.GetInt(configName, 0) > 0;
    }

    private static void SetLearnedQuiet(string key)
    {
        if (!IsLearned(key))
            PlayerPrefs.SetInt(key, 1);
    }

    // ================================================================== Item hints: when to show

    private bool CanShowHints()
    {
        if (IceCreamTutorial.IsRunning)
            return false;
        if (UiManager.Instance == null || !UiManager.IsPlaying)
            return false;
        if (LevelManager.Instance != null && LevelManager.Instance.IsBeforePlayShowing)
            return false;
        return Level != null && Level.allOrders != null;
    }

    private void UpdateItemHints()
    {
        if (pendingSteps.Count == 0 && shownStep == null)
            return;
        if (Time.unscaledTime < nextCheckTime)
            return;
        nextCheckTime = Time.unscaledTime + 0.2f;

        if (!CanShowHints())
        {
            if (shownStep != null)
                HideItemHint();
            return;
        }

        Transform focus, handTarget;

        // The hint that is showing: keep it on its object, or take it away when it can no longer be done.
        if (shownStep != null)
        {
            if (!TryGetReady(shownStep, out focus, out handTarget))
            {
                HideItemHint();
                return;
            }
            FollowTarget(focus, handTarget);
            return;
        }

        foreach (ItemStep s in pendingSteps)
        {
            if (TryGetReady(s, out focus, out handTarget))
            {
                ShowItemHint(s, focus, handTarget);
                return;
            }
        }
    }

    private void ShowItemHint(ItemStep s, Transform focus, Transform handTarget)
    {
        shownStep = s;
        itemHintShowing = true;
        currentFocus = focus;
        currentExtra = handTarget;
        TutorialHighlighter.instance.Focus(focus, handTarget);
        MoveHand(handTarget != null ? handTarget : focus);
        Debug.Log("Item hint: " + s.type + " (" + s.source + ")");
    }

    private void HideItemHint()
    {
        shownStep = null;
        itemHintShowing = false;
        HideHint();
    }

    /// <summary>
    /// Something was really used (meat went on the stove, a plate was served...). If it was the
    /// hinted item, it is learned and the hint goes away.
    /// </summary>
    public void OnObjectUsed(ObjectType type, TutorialClickSource source)
    {
        if (shownStep == null || shownStep.type != type || shownStep.source != source)
            return;

        SetLearned(shownStep.learnedKey);
        pendingSteps.Remove(shownStep);
        HideItemHint();
        nextCheckTime = Time.unscaledTime + hintGap;
    }

    /// <summary>Called from LevelController.ObjectClicked, which only knows the type.</summary>
    public void OnObjectUsed(ObjectType type)
    {
        switch (type)
        {
            case ObjectType.PickBase1:
            case ObjectType.PickBase2:
            case ObjectType.Topping1:
            case ObjectType.Topping2:
            case ObjectType.Topping3:
            case ObjectType.Topping4:
            case ObjectType.Topping5:
                OnObjectUsed(type, TutorialClickSource.Tray);
                break;
            case ObjectType.CoockedBase1:
            case ObjectType.CoockedBase2:
                OnObjectUsed(type, TutorialClickSource.Cooker);
                break;
            case ObjectType.MainDish1:
            case ObjectType.MainDish2:
                OnObjectUsed(type, TutorialClickSource.Plate);
                break;
            case ObjectType.JuiceMachine1:
            case ObjectType.JuiceMachine2:
                OnObjectUsed(type, TutorialClickSource.Juice);
                break;
            case ObjectType.CapCake: // only the cupcake plate reports this when it serves
                OnObjectUsed(ObjectType.CupcakePlate, TutorialClickSource.Plate);
                break;
        }
    }

    /// <summary>
    /// True when this item can be used RIGHT NOW: a customer wants it and the tap will work.
    /// (Showing a hint that cannot be done would lock the game, because only the hinted
    /// object can be tapped.)
    /// </summary>
    private bool TryGetReady(ItemStep s, out Transform focus, out Transform handTarget)
    {
        LevelController lc = Level;
        focus = null;
        handTarget = null;

        switch (s.type)
        {
            case ObjectType.PickBase1:
                return OrderWants(lc, ObjectType.CoockedBase1)
                    && FreeCooker(lc.coockedBases) != null
                    && SetFocus(ActiveTray(lc.pickBases), out focus);

            case ObjectType.PickBase2:
                return OrderWants(lc, ObjectType.CoockedBase2)
                    && FreeCooker(lc.coockedBases2) != null
                    && SetFocus(ActiveTray(lc.pickBases2), out focus);

            case ObjectType.Topping1:
            case ObjectType.Topping2:
            case ObjectType.Topping3:
            case ObjectType.Topping4:
            case ObjectType.Topping5:
                return OrderWantsTopping(lc, s.type)
                    && lc.CanPlaceOnAnyDish(s.type)
                    && SetFocus(ActiveTray(ToppingTrays(lc, s.type)), out focus);

            case ObjectType.CoockedBase1:
            case ObjectType.CoockedBase2:
                {
                    Cooker cooker = BusyCooker(s.type == ObjectType.CoockedBase1 ? lc.coockedBases : lc.coockedBases2);
                    if (cooker == null || !lc.CanPlaceOnAnyDish(s.type) || !OrderWants(lc, s.type))
                        return false;
                    focus = cooker.transform;
                    handTarget = cooker.baseImage != null ? cooker.baseImage.transform : null;
                    return true;
                }

            case ObjectType.MainDish1:
            case ObjectType.MainDish2:
                return SetFocus(ServablePlate(s.type == ObjectType.MainDish1 ? lc.mainDishes : lc.mainDishes2), out focus);

            case ObjectType.JuiceMachine1:
            case ObjectType.JuiceMachine2:
                {
                    JuiceMachine machine = ReadyJuice(lc, s.type == ObjectType.JuiceMachine1 ? lc.juiceMachines : lc.juiceMachines2);
                    if (machine == null)
                        return false;
                    focus = machine.transform;
                    handTarget = machine.GetHintGlass();
                    return true;
                }

            case ObjectType.CapCake:
                {
                    Cooker oven = lc.cupcakeCooker;
                    if (oven == null || !oven.gameObject.activeInHierarchy || lc.AreAllCupcakePlatesFull())
                        return false;
                    if (s.source == TutorialClickSource.Tray)
                    {
                        return oven.state == CookerState.ReadyToCook
                            && OrderWants(lc, ObjectType.CapCake)
                            && SetFocus(ActiveTray(lc.cupcakeobjects), out focus);
                    }
                    // Oven: while it bakes and when it is done (a tap then puts it on a plate).
                    if (!oven.isCupcakeMode || (oven.state != CookerState.Cooking && oven.state != CookerState.Burning))
                        return false;
                    focus = oven.transform;
                    handTarget = oven.baseImage != null ? oven.baseImage.transform : null;
                    return true;
                }

            case ObjectType.CupcakePlate:
                return SetFocus(ServablePlate(lc.cupCakeallDishes), out focus);
        }
        return false;
    }

    private static bool SetFocus(Component target, out Transform focus)
    {
        focus = target != null ? target.transform : null;
        return focus != null;
    }

    /// <summary>A waiting customer (or part of a multi order) asks for this dish / drink.</summary>
    private static bool OrderWants(LevelController lc, ObjectType orderBase)
    {
        return AnyWaitingOrder(lc, (b, toppings) => b == orderBase);
    }

    /// <summary>A waiting customer (or part of a multi order) wants this topping on the dish.</summary>
    private static bool OrderWantsTopping(LevelController lc, ObjectType topping)
    {
        return AnyWaitingOrder(lc, (b, toppings) => toppings != null && System.Array.IndexOf(toppings, topping) >= 0);
    }

    private static bool AnyWaitingOrder(LevelController lc, System.Func<ObjectType, ObjectType[], bool> wants)
    {
        foreach (OrderDetails order in lc.allOrders)
        {
            if (order == null || order.orderStatus != OrderStatus.Waiting)
                continue;

            if (!order.orderCompleted && wants(order.coockBase, order.allToppings))
                return true;

            if (order.multiOrder && order.allMultiOrders != null)
                foreach (MultiOrderDetails sub in order.allMultiOrders)
                    if (sub != null && !sub.orderCompleted && wants(sub.coockBase, sub.allToppings))
                        return true;
        }
        return false;
    }

    private static ClickingObject[] ToppingTrays(LevelController lc, ObjectType topping)
    {
        switch (topping)
        {
            case ObjectType.Topping1: return lc.topping1;
            case ObjectType.Topping2: return lc.topping2;
            case ObjectType.Topping3: return lc.topping3;
            case ObjectType.Topping4: return lc.topping4;
            case ObjectType.Topping5: return lc.topping5;
        }
        return null;
    }

    private static ClickingObject ActiveTray(ClickingObject[] trays)
    {
        if (trays != null)
            foreach (ClickingObject tray in trays)
                if (tray != null && tray.gameObject.activeInHierarchy)
                    return tray;
        return null;
    }

    private static Cooker FreeCooker(Cooker[] cookers)
    {
        if (cookers != null)
            foreach (Cooker cooker in cookers)
                if (cooker != null && cooker.gameObject.activeInHierarchy && cooker.state == CookerState.ReadyToCook)
                    return cooker;
        return null;
    }

    /// <summary>A stove that is cooking, or holds cooked food (cooked food first).</summary>
    private static Cooker BusyCooker(Cooker[] cookers)
    {
        Cooker cooking = null;
        if (cookers != null)
        {
            foreach (Cooker cooker in cookers)
            {
                if (cooker == null || !cooker.gameObject.activeInHierarchy || cooker.isPizzaMode || cooker.isCupcakeMode)
                    continue;
                if (cooker.state == CookerState.Burning)
                    return cooker;
                if (cooker.state == CookerState.Cooking && cooking == null)
                    cooking = cooker;
            }
        }
        return cooking;
    }

    private static MainDish ServablePlate(MainDish[] plates)
    {
        if (plates != null)
            foreach (MainDish plate in plates)
                if (plate != null && plate.CanServeNow())
                    return plate;
        return null;
    }

    private static JuiceMachine ReadyJuice(LevelController lc, JuiceMachine[] machines)
    {
        if (machines == null)
            return null;
        foreach (JuiceMachine machine in machines)
        {
            if (machine != null && machine.gameObject.activeInHierarchy && machine.HasReadyGlass
                && OrderWants(lc, machine.objectType))
                return machine;
        }
        return null;
    }

    // ================================================================== Pizza tutorial (fixed steps)

    public void NextStep()
    {
        step++;
        ShowStep();
    }

    [Header("Hint hand animation")]
    [Tooltip("Hand position offset from the centre of the hinted object (in the hand's canvas units).")]
    public Vector2 handOffset = Vector2.zero;
    [Tooltip("How far the hand moves down on each tap.")]
    public float handTapDistance = 18f;
    public float handMoveTime = 0.35f;

    private Coroutine showRoutine;
    private Sequence handLoop;

    public void ShowStep()
    {
        if (!isActiveAndEnabled || !pizzaTutorialRunning)
            return;
        if (showRoutine != null)
            StopCoroutine(showRoutine);
        showRoutine = StartCoroutine(ShowStepRoutine());
    }

    private System.Collections.IEnumerator ShowStepRoutine()
    {
        // The tap that finished the previous step is still running its action. Wait for it,
        // so the next hint points at the object in its new state.
        yield return null;
        yield return null;

        // Let the "Before Play" panel (level targets) show first.
        if (step == 0)
        {
            HideHint();
            yield return new WaitWhile(() => LevelManager.Instance != null && LevelManager.Instance.IsBeforePlayShowing);
        }

        if (!pizzaTutorialRunning)
        {
            showRoutine = null;
            yield break;
        }

        if (step >= PizzaLastStep)
        {
            showRoutine = null;
            EndPizzaTutorial();
            yield break;
        }

        // Show the hint only when a customer is really waiting.
        if (!AnyOrderWaiting())
        {
            HideHint();
            yield return new WaitUntil(() => !pizzaTutorialRunning || AnyOrderWaiting());
            if (!pizzaTutorialRunning)
            {
                showRoutine = null;
                yield break;
            }
        }
        showRoutine = null;

        Transform focus;
        Transform handTarget;
        GetPizzaStepTarget(out focus, out handTarget);

        currentFocus = focus;
        currentExtra = handTarget;
        TutorialHighlighter.instance.Focus(focus, handTarget);
        MoveHand(handTarget != null ? handTarget : focus);
    }

    private const int PizzaLastStep = 7;

    private bool AnyOrderWaiting()
    {
        LevelController lc = Level;
        if (lc == null || lc.allOrders == null)
            return true;
        foreach (OrderDetails order in lc.allOrders)
            if (order != null && order.orderStatus == OrderStatus.Waiting && !order.orderCompleted)
                return true;
        return false;
    }

    /// <param name="focus">Object shown lit above the dark layer.</param>
    /// <param name="handTarget">Where the hand taps (e.g. the pizza in the oven).</param>
    private void GetPizzaStepTarget(out Transform focus, out Transform handTarget)
    {
        LevelController lc = Level;
        handTarget = null;
        switch (step)
        {
            case 0: focus = Tray(lc.pizzaobjects, pizzabase); return;
            case 1:
                focus = lc.ovenCooker != null ? lc.ovenCooker.transform : ovenclick;
                handTarget = lc.ovenCooker != null && lc.ovenCooker.baseImage != null ? lc.ovenCooker.baseImage.transform : null;
                return;
            case 2: focus = Tray(lc.onionObjects, onionclick); return;
            case 3: focus = Tray(lc.capsicumObjects, capsicumClick); return;
            case 4: focus = Tray(lc.oliveObjects, oliveClick); return;
            case 5: focus = Tray(lc.mushroomObjects, mushroomClick); return;
            default:
                MainDish pizzaPlate = lc.GetPizzaPlate();
                focus = pizzaPlate != null ? pizzaPlate.transform : pizzadish;
                return;
        }
    }

    private static Transform Tray(ClickingObject[] trays, Transform fallback)
    {
        ClickingObject tray = ActiveTray(trays);
        return tray != null ? tray.transform : fallback;
    }

    private void EndPizzaTutorial()
    {
        pizzaTutorialRunning = false;
        HideHint();

        LevelController lc = Level;
        if (lc != null && lc.levelConfig != null)
        {
            PlayerPrefs.SetInt(LevelDoneKey(lc.levelConfig.name), 1);
            PlayerPrefs.Save();
        }
    }

    // ================================================================== Keep the hint on its object

    private Transform currentFocus;
    private Transform currentHandTarget;
    private Transform currentExtra;
    private float followTimer;

    /// <summary>
    /// The hinted object can change while the hint shows (the juice glass is filled and becomes
    /// the ready glass, food lands on the stove...). Move the light / hand when it changed.
    /// </summary>
    private void Update()
    {
        if (!pizzaTutorialRunning)
        {
            UpdateItemHints();
            return;
        }

        if (showRoutine != null || handPointer == null)
            return;

        followTimer += Time.unscaledDeltaTime;
        if (followTimer < 0.25f)
            return;
        followTimer = 0f;

        if (step >= PizzaLastStep)
            return;

        Transform focus, handTarget;
        GetPizzaStepTarget(out focus, out handTarget);
        FollowTarget(focus, handTarget);
    }

    private void FollowTarget(Transform focus, Transform handTarget)
    {
        Transform hand = handTarget != null ? handTarget : focus;

        if (focus != currentFocus || handTarget != currentExtra)
        {
            currentFocus = focus;
            currentExtra = handTarget;
            TutorialHighlighter.instance.Focus(focus, handTarget);
        }
        if (hand != currentHandTarget)
            MoveHand(hand);
    }

    private void HideHint()
    {
        if (handLoop != null)
            handLoop.Kill();
        if (handPointer != null)
        {
            handPointer.transform.DOKill();
            handPointer.SetActive(false);
        }
        currentFocus = null;
        currentExtra = null;
        currentHandTarget = null;
        if (TutorialHighlighter.instance != null)
            TutorialHighlighter.instance.Hide();
    }

    private void MoveHand(Transform target)
    {
        currentHandTarget = target;
        if (handPointer == null)
            return;

        // The hand is always drawn above the dark layer and the lit object.
        TutorialHighlighter.instance.RaiseHand(handPointer);

        bool wasHidden = !handPointer.activeSelf;
        handPointer.SetActive(target != null);
        if (target == null)
            return;

        if (handLoop != null)
            handLoop.Kill();
        handPointer.transform.DOKill();

        Vector3 targetPos = VisualCentre(target);
        Transform hand = handPointer.transform;

        // Rest position of the hand on this object, in the hand's parent space.
        Vector3 restPos = hand.parent != null
            ? hand.parent.InverseTransformPoint(targetPos) + (Vector3)handOffset
            : targetPos;
        restPos.z = hand.localPosition.z;
        Vector3 tapPos = restPos + Vector3.down * handTapDistance;

        Sequence seq = DOTween.Sequence().SetLink(handPointer);
        if (wasHidden)
        {
            // Appear on the object with a pop.
            hand.localPosition = restPos;
            hand.localScale = Vector3.zero;
            seq.Append(hand.DOScale(1f, 0.3f).SetEase(Ease.OutBack));
        }
        else
        {
            // Glide from the old object to the new one.
            hand.localScale = Vector3.one;
            seq.Append(hand.DOLocalMove(restPos, handMoveTime).SetEase(Ease.InOutQuad));
        }

        // Then keep tapping on it.
        seq.AppendCallback(() =>
        {
            Sequence tap = DOTween.Sequence().SetLink(handPointer);
            tap.Append(hand.DOLocalMove(tapPos, 0.28f).SetEase(Ease.InQuad));
            tap.Join(hand.DOScale(0.88f, 0.28f).SetEase(Ease.InQuad));
            tap.Append(hand.DOLocalMove(restPos, 0.32f).SetEase(Ease.OutQuad));
            tap.Join(hand.DOScale(1f, 0.32f).SetEase(Ease.OutQuad));
            tap.AppendInterval(0.25f);
            tap.SetLoops(-1);
            handLoop = tap;
        });
        handLoop = seq;
    }

    private static Vector3 VisualCentre(Transform target)
    {
        RectTransform rect = target as RectTransform;
        return rect != null ? rect.TransformPoint(rect.rect.center) : target.position;
    }

    // ================================================================== Tap filter

    /// <summary>
    /// Every tappable object asks this first.
    /// - Before the level really starts (Before Play panel / countdown) nothing can be tapped.
    /// - While a hint shows, only the hinted object can be tapped; any other tap is ignored.
    /// </summary>
    public bool IsClickBlocked(ObjectType type, TutorialClickSource source)
    {
        if (LevelManager.Instance != null && LevelManager.Instance.IsBeforePlayShowing)
            return true;
        if (UiManager.Instance != null && !UiManager.IsPlaying)
            return true;
        if (IceCreamTutorial.IsRunning)
            return true; // only the ice cream button may be used now

        if (pizzaTutorialRunning)
        {
            bool allowed = IsExpectedPizzaClick(type, source);
            if (!allowed)
                Debug.Log($"Pizza tutorial (step {step}): tap on {type} ({source}) ignored.");
            return !allowed;
        }

        if (itemHintShowing && shownStep != null)
        {
            bool allowed = shownStep.type == type && shownStep.source == source;
            if (!allowed)
                Debug.Log($"Hint on {shownStep.type} ({shownStep.source}): tap on {type} ({source}) ignored.");
            return !allowed;
        }
        return false;
    }

    private bool IsExpectedPizzaClick(ObjectType type, TutorialClickSource source)
    {
        switch (step)
        {
            case 0: return type == ObjectType.Pizza && source == TutorialClickSource.Tray;
            case 1: return source == TutorialClickSource.Cooker;
            case 2: return type == ObjectType.onion;
            case 3: return type == ObjectType.Capsicum;
            case 4: return type == ObjectType.Olive;
            case 5: return type == ObjectType.mushroom;
            case 6: return (type == ObjectType.Pizza || type == ObjectType.PizzaPlate) && source == TutorialClickSource.Plate;
        }
        return false;
    }

    public bool CanClickPizzaTopping(ObjectType type)
    {
        if (!pizzaTutorialRunning) return true;

        switch (step)
        {
            case 2: return type == ObjectType.onion;
            case 3: return type == ObjectType.Capsicum;
            case 4: return type == ObjectType.Olive;
            case 5: return type == ObjectType.mushroom;
        }

        return true;
    }
}
