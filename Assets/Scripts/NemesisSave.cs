using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Everything the Nemesis remembers between sessions, saved with PlayerPrefs
// (works in WebGL builds: the browser keeps it).
//
// THE D1 HOOK: when a new calendar day starts after you played, the Nemesis "trains
// overnight" on your last run and evolves. "Simulate next day" lets reviewers skip ahead.
//
// Each arena has its own Nemesis, so each arena has its own save: rank, what it learned, wins and losses.
// What belongs to the PLAYER is shared by all arenas and kept in Arena 1's save: stolen tricks,
// the first day played and the simulated days. Arena 1 keeps the old save key, so no progress is lost.
[System.Serializable]
public class NemesisSaveData
{
    public int rank = 1;
    public int beatYou;          // times the Nemesis killed the player
    public int youBeatIt;        // times the player defeated the Nemesis
    public int runs;
    public int totalKills;       // every enemy killed, all runs (main screen's Fight stats)
    public float bestTime;

    public int dayOffset;        // + days added by "Simulate next day"
    public string lastPlayDay = "";
    public string firstPlayDay = "";   // for the main screen's "Day N" counter
    public string lastEvolveDay = "";

    public List<string> learnedTraits = new List<string>();   // e.g. "DashPunisher"
    public bool hardened;                                     // +25% health, learned overnight
    public List<string> stolenTricks = new List<string>();    // trait names the player stole (Arena 1's save only: read NemesisSave.StolenTricks)
    public string lastStolen = "";

    public string evolvedTonight = "";
    public string evolvedReason = "";

    public int lastRunDashes;
    public string lastRunDashDir = "";
    public float lastRunDashShare;
    public List<string> lastLearnedLines = new List<string>();
    public List<string> lastBuild = new List<string>();
}

public static class NemesisSave
{
    const string Key = "grudge_save_v1";
    static readonly Dictionary<int, NemesisSaveData> saves = new Dictionary<int, NemesisSaveData>();

    // The Nemesis of the arena picked on the main screen.
    public static NemesisSaveData Data => For(ArenaManager.Current.number);

    // Shared player progress lives in Arena 1's save.
    static NemesisSaveData Player => For(1);
    public static List<string> StolenTricks => Player.stolenTricks;

    static string KeyOf(int arena) => arena == 1 ? Key : Key + "_arena" + arena;

    static NemesisSaveData For(int arena)
    {
        if (saves.TryGetValue(arena, out NemesisSaveData d) && d != null) return d;
        string json = PlayerPrefs.GetString(KeyOf(arena), "");
        d = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<NemesisSaveData>(json);
        if (d == null) d = new NemesisSaveData();
        saves[arena] = d;
        return d;
    }

    // ---- Totals over every arena (Fight stats)
    static int Sum(System.Func<NemesisSaveData, int> pick)
    {
        int n = 0;
        foreach (ArenaDef a in ArenaManager.All) n += pick(For(a.number));
        return n;
    }
    public static int TotalRuns => Sum(d => d.runs);
    public static int TotalKills => Sum(d => d.totalKills);
    public static int TotalWins => Sum(d => d.youBeatIt);
    public static int TotalLosses => Sum(d => d.beatYou);
    public static float BestTime
    {
        get
        {
            float best = 0f;
            foreach (ArenaDef a in ArenaManager.All) best = Mathf.Max(best, For(a.number).bestTime);
            return best;
        }
    }

    public static void Load()
    {
        saves.Clear();
        foreach (ArenaDef a in ArenaManager.All) For(a.number);
    }

    public static void Save()
    {
        foreach (var kv in saves) PlayerPrefs.SetString(KeyOf(kv.Key), JsonUtility.ToJson(kv.Value));
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        saves.Clear();
        saves[1] = new NemesisSaveData();
        foreach (ArenaDef a in ArenaManager.All) saves[a.number] = new NemesisSaveData();
        Save();
    }

    public static string Today => System.DateTime.Now.Date.AddDays(Player.dayOffset).ToString("yyyy-MM-dd");
    // "Day N" on the main screen: Day 1 is the day of the first run (counts simulated days too).
    public static int DayNumber
    {
        get
        {
            string first = string.IsNullOrEmpty(Player.firstPlayDay) ? Player.lastPlayDay : Player.firstPlayDay;
            if (TotalRuns == 0 || string.IsNullOrEmpty(first)) return 1;
            if (!System.DateTime.TryParseExact(first, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out System.DateTime f)) return 1;
            System.DateTime today = System.DateTime.Now.Date.AddDays(Player.dayOffset);
            return Mathf.Max(1, (int)(today - f).TotalDays + 1);
        }
    }

    public static bool HasTrait(string t) => Data.learnedTraits.Contains(t);
    public static bool EvolvedToday => Data.lastEvolveDay == Today && !string.IsNullOrEmpty(Data.evolvedTonight);

    // Called when the game opens, and after "Simulate next day". Every arena's Nemesis trains overnight.
    public static void TryEvolveAll()
    {
        foreach (ArenaDef a in ArenaManager.All) TryEvolve(For(a.number));
    }

    // Returns true if it evolved.
    static bool TryEvolve(NemesisSaveData d)
    {
        if (d.runs == 0 || string.IsNullOrEmpty(d.lastPlayDay)) return false;          // never met you
        if (string.CompareOrdinal(Today, d.lastPlayDay) <= 0) return false;            // still the same day
        if (d.lastEvolveDay == Today) return false;                                    // already evolved today
        if (!string.IsNullOrEmpty(d.lastEvolveDay) && string.CompareOrdinal(d.lastPlayDay, d.lastEvolveDay) < 0)
            return false;                                                              // needs a new run to learn from

        if (!d.learnedTraits.Contains("DashPunisher") && d.lastRunDashes >= 6)
        {
            d.learnedTraits.Add("DashPunisher");
            d.evolvedTonight = "DASH PUNISHER";
            d.evolvedReason = "You dashed " + d.lastRunDashes + " times last run (" + Mathf.RoundToInt(d.lastRunDashShare * 100f) + "% " + d.lastRunDashDir + "). Now it fires where your dash will land.";
        }
        else if (!d.hardened)
        {
            d.hardened = true;
            d.evolvedTonight = "HARDENED";
            d.evolvedReason = "It trained all night. +25% health.";
        }
        else
        {
            d.rank++;
            d.evolvedTonight = "RANK " + d.rank;
            d.evolvedReason = "It trained all night and ranked up. Tougher than ever.";
        }

        d.lastEvolveDay = Today;
        Save();
        return true;
    }

    public static void SimulateNextDay()
    {
        Player.dayOffset++;
        Save();
        TryEvolveAll();
    }

    public static void RecordRun(bool won, bool foughtNemesis, float time, PlayProfile p,
                                 List<string> learnedLines, IReadOnlyList<NemesisTrait> traits, List<string> build, int kills = 0)
    {
        NemesisSaveData d = Data;
        d.runs++;
        d.totalKills += Mathf.Max(0, kills);
        d.lastPlayDay = Today;
        if (string.IsNullOrEmpty(Player.firstPlayDay)) Player.firstPlayDay = Today;
        d.bestTime = Mathf.Max(d.bestTime, time);

        if (p != null)
        {
            d.lastRunDashes = p.TotalDashes;
            d.lastRunDashDir = PlayProfile.DashNames[p.FavoriteDashDir];
            d.lastRunDashShare = p.FavoriteDashShare;
        }
        d.lastLearnedLines = new List<string>(learnedLines);
        d.lastBuild = build != null ? new List<string>(build) : new List<string>();
        d.lastStolen = "";

        if (won)
        {
            d.youBeatIt++;
            if (traits != null)
            {
                foreach (NemesisTrait t in traits)
                {
                    string n = t.ToString();
                    if (!StolenTricks.Contains(n))
                    {
                        StolenTricks.Add(n);
                        d.lastStolen = n;
                        break;
                    }
                }
            }
        }
        else if (foughtNemesis)
        {
            d.beatYou++;
            d.rank++;
        }

        Save();
    }

    // What each stolen trick gives the player (applied at the start of every run).
    public static string TrickPerk(string trait)
    {
        switch (trait)
        {
            case "Predictor": return "Predictor's Eye: +15% bullet speed";
            case "Sniper": return "Sniper's Edge: +2 bullet damage";
            case "Closer": return "Closer's Rush: dash recharges 15% faster";
            case "CornerFlusher": return "Flusher's Hide: +15 max HP";
            case "DashPunisher": return "Punisher's Step: dash recharges 15% faster";
        }
        return trait;
    }
}
