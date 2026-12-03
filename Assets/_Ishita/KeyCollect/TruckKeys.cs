using MultiTechStudio.Cooking2D;
using UnityEngine;

/// <summary>
/// Truck / chest key rules (4 trucks, one levels popup each: Levels01..04).
///
///   - Every truck's levels popup has a chest (lockObj) at the end of its scroll view.
///   - The keys won in that truck's levels are collected in that chest ("have / need").
///     need = all the keys that truck's levels give (counted from the level configs).
///   - When the chest is full, tapping it unlocks the NEXT truck (truck 1 chest -> truck 2, ...)
///     and the new truck plays its unlock animation on Home.
///   - Truck 4 is the last one: its chest only collects.
///
/// Truck numbers here are 0-based: 0 = truck 1 ... 3 = truck 4.
/// </summary>
public static class TruckKeys
{
    public const int TruckCount = 4;
    private const string UnlockedPref = "TruckUnlocked_";      // + truck number (2..4)
    private const string AnimShownPref = "TruckUnlockShown_";  // + truck number (2..4)

    /// <summary>The levels popups (Levels01..04), in truck order.</summary>
    public static GameObject[] Popups()
    {
        UiManager ui = UiManager.Instance;
        if (ui == null)
            return new GameObject[TruckCount];
        return new[] { ui.level1open, ui.level2open, ui.level3open, ui.level4open };
    }

    /// <summary>Which truck's levels popup holds <paramref name="t"/>. -1 = none.</summary>
    public static int TruckOf(Transform t)
    {
        if (t == null)
            return -1;

        // One popup for every truck: it knows which truck each level button / chest belongs to.
        TruckLevelsPopup shared = TruckLevelsPopup.Get();
        if (shared != null)
        {
            int truck = shared.TruckOfItem(t);
            if (truck >= 0)
                return truck;
        }

        GameObject[] popups = Popups();
        for (int i = 0; i < popups.Length; i++)
        {
            if (popups[i] != null && t.IsChildOf(popups[i].transform))
                return i;
        }
        return -1;
    }

    /// <summary>Truck of the level button with index <paramref name="buttonIndex"/> in LevelManager.allLevelButtons.</summary>
    public static int TruckOfButton(int buttonIndex)
    {
        LevelManager lm = LevelManager.Instance;
        if (lm == null || lm.allLevelButtons == null || buttonIndex < 0 || buttonIndex >= lm.allLevelButtons.Length)
            return -1;
        LevelButton b = lm.allLevelButtons[buttonIndex];
        return b != null ? TruckOf(b.transform) : -1;
    }

    /// <summary>All keys the levels of <paramref name="truck"/> give.</summary>
    public static int NeedFor(int truck) => CountKeys(truck, false);

    /// <summary>Keys already won in the levels of <paramref name="truck"/> (saved progress).</summary>
    public static int EarnedFor(int truck) => CountKeys(truck, true);

    /// <summary>
    /// Keys the chest of <paramref name="truck"/> shows right now: a key that was just won but has
    /// not flown into the chest yet is not counted until it lands.
    /// </summary>
    public static int ShownFor(int truck)
    {
        return Mathf.Max(0, EarnedFor(truck) - KeyCollectFx.PendingKeysIn(truck));
    }

    public static bool IsChestFull(int truck)
    {
        int need = NeedFor(truck);
        return need > 0 && ShownFor(truck) >= need;
    }

    private static int CountKeys(int truck, bool onlyDone)
    {
        LevelManager lm = LevelManager.Instance;
        if (lm == null || lm.allLevelButtons == null || lm.allLevelConfigs == null)
            return 0;

        int keys = 0;
        for (int i = 0; i < lm.allLevelButtons.Length; i++)
        {
            LevelButton b = lm.allLevelButtons[i];
            if (b == null || TruckOf(b.transform) != truck)
                continue;
            for (int s = i * 3; s < i * 3 + 3 && s < lm.allLevelConfigs.Length; s++)
            {
                LevelConfig c = lm.allLevelConfigs[s];
                if (c == null || c.rewardType != MultiTechStudio.Cooking2D.RewardType.Key)
                    continue;
                if (onlyDone && PlayerPrefs.GetInt(c.name, 0) <= 0)
                    continue;
                keys += Mathf.Max(0, c.rewardAmount);
            }
        }
        return keys;
    }

    /// <summary>True when any level of <paramref name="truck"/> was already played.</summary>
    private static bool HasProgressIn(int truck)
    {
        LevelManager lm = LevelManager.Instance;
        if (lm == null || lm.allLevelButtons == null || lm.allLevelConfigs == null)
            return false;
        for (int i = 0; i < lm.allLevelButtons.Length; i++)
        {
            LevelButton b = lm.allLevelButtons[i];
            if (b == null || TruckOf(b.transform) != truck)
                continue;
            for (int s = i * 3; s < i * 3 + 3 && s < lm.allLevelConfigs.Length; s++)
            {
                LevelConfig c = lm.allLevelConfigs[s];
                if (c != null && PlayerPrefs.GetInt(c.name, 0) > 0)
                    return true;
            }
        }
        return false;
    }

    /// <summary>Truck 1 is always open. Others open when the previous truck's chest was opened.</summary>
    public static bool IsUnlocked(int truck)
    {
        if (truck <= 0)
            return true;
        if (truck >= TruckCount)
            return false;
        if (PlayerPrefs.GetInt(UnlockedPref + (truck + 1), 0) == 1)
            return true;

        // Old saves: the player already plays in this truck -> it stays open, no animation.
        if (HasProgressIn(truck))
        {
            PlayerPrefs.SetInt(UnlockedPref + (truck + 1), 1);
            PlayerPrefs.SetInt(AnimShownPref + (truck + 1), 1);
            return true;
        }
        return false;
    }

    public static void SetUnlocked(int truck)
    {
        if (truck <= 0 || truck >= TruckCount)
            return;
        PlayerPrefs.SetInt(UnlockedPref + (truck + 1), 1);
        PlayerPrefs.Save();
    }

    /// <summary>True when the unlock animation of <paramref name="truck"/> was already played.</summary>
    public static bool AnimShown(int truck) => truck <= 0 || PlayerPrefs.GetInt(AnimShownPref + (truck + 1), 0) == 1;

    public static void SetAnimShown(int truck)
    {
        PlayerPrefs.SetInt(AnimShownPref + (truck + 1), 1);
        PlayerPrefs.Save();
    }
}
