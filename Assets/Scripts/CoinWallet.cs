using UnityEngine;

// GRUDGE - The player's coins. One global total, saved between runs with PlayerPrefs
// (works in WebGL builds: the browser keeps it). Earned by killing enemies,
// spent on revives. How many coins a kill gives and what a revive costs are set
// on the GameManager in the Inspector (Coins and Revive sections).
//
// Kills only update the total in memory. Writing it to disk can stall a frame, so Save()
// runs at quiet moments instead: the upgrade screen, the revive screen, a purchase,
// leaving the window, and the end of a run.
public static class CoinWallet
{
    static bool dirty;   // coins changed since the last write to disk

    const string Key = "grudge_coins";

    public static int Coins => PlayerPrefs.GetInt(Key, 0);

    public static System.Action<int> OnChanged;   // new total

    public static void Add(int amount)
    {
        if (amount <= 0) return;
        Set(Coins + amount);
    }

    public static bool CanAfford(int amount) => Coins >= amount;

    // Returns false (and spends nothing) if the player doesn't have enough.
    public static bool Spend(int amount)
    {
        if (amount < 0 || Coins < amount) return false;
        Set(Coins - amount);
        Save();   // a purchase is written straight away
        return true;
    }

    // Writes the total to disk, if it changed.
    public static void Save()
    {
        if (!dirty) return;
        dirty = false;
        PlayerPrefs.Save();
    }

    static void Set(int value)
    {
        PlayerPrefs.SetInt(Key, Mathf.Max(0, value));
        dirty = true;
        OnChanged?.Invoke(Coins);
    }
}
