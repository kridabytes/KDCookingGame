using MultiTechStudio.Cooking2D;
using UnityEngine;

/// <summary>Name, description and picture of each booster, for the Pause and Not Enough Boost popups.</summary>
public static class BoosterTexts
{
    public static string Name(BoosterType type)
    {
        switch (type)
        {
            case BoosterType.SuperCooker: return "Super Cooker";
            case BoosterType.DoubleProfit: return "Double Profit";
            case BoosterType.InstantCook: return "Instant Cook";
            case BoosterType.HelpingHand: return "Helping Hand";
            case BoosterType.ComboExtender: return "Combo Extender";
            default: return type.ToString();
        }
    }

    public static string Description(BoosterType type)
    {
        switch (type)
        {
            case BoosterType.SuperCooker: return "Food never burns on the stove.";
            case BoosterType.DoubleProfit: return "Earn double coins from every order.";
            case BoosterType.InstantCook: return "Food and juice are ready instantly.";
            case BoosterType.HelpingHand: return "Ready dishes are served to customers by themselves.";
            case BoosterType.ComboExtender: return "Your combo lasts twice as long.";
            default: return "";
        }
    }

    /// <summary>The booster's picture: the same one shown in the play screen while it runs.</summary>
    public static Sprite Icon(BoosterData data)
    {
        if (data == null)
            return null;
        return data.selSprite != null ? data.selSprite : data.deselSprite;
    }
}
