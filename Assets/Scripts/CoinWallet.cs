using UnityEngine;

// GRUDGE - The player's coins. One global total, saved between runs with PlayerPrefs
// (works in WebGL builds: the browser keeps it). Earned by killing enemies,
// spent on revives. How many coins a kill gives and what a revive costs are set
// on the GameManager in the Inspector (Coins and Revive sections).
public static class CoinWallet
{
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
        return true;
    }

    static void Set(int value)
    {
        PlayerPrefs.SetInt(Key, Mathf.Max(0, value));
        PlayerPrefs.Save();
        OnChanged?.Invoke(Coins);
    }
}
