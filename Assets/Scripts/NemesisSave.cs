using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Everything the Nemesis remembers between sessions, saved with PlayerPrefs
// (works in WebGL builds: the browser keeps it).
//
// THE D1 HOOK: when a new calendar day starts after you played, the Nemesis "trains
// overnight" on your last run and evolves. "Simulate next day" lets reviewers skip ahead.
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
    public List<string> stolenTricks = new List<string>();    // trait names the player stole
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
    static NemesisSaveData data;

    public static NemesisSaveData Data
    {
        get
        {
            if (data == null) Load();
            return data;
        }
    }

    public static void Load()
    {
        string json = PlayerPrefs.GetString(Key, "");
        data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<NemesisSaveData>(json);
        if (data == null) data = new NemesisSaveData();
    }

    public static void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
        PlayerPrefs.Save();
    }

    public static void ResetAll()
    {
        data = new NemesisSaveData();
        Save();
    }

    public static string Today => System.DateTime.Now.Date.AddDays(Data.dayOffset).ToString("yyyy-MM-dd");
    // "Day N" on the main screen: Day 1 is the day of the first run (counts simulated days too).
    public static int DayNumber
    {
        get
        {
            string first = string.IsNullOrEmpty(Data.firstPlayDay) ? Data.lastPlayDay : Data.firstPlayDay;
            if (Data.runs == 0 || string.IsNullOrEmpty(first)) return 1;
            if (!System.DateTime.TryParseExact(first, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out System.DateTime f)) return 1;
            System.DateTime today = System.DateTime.Now.Date.AddDays(Data.dayOffset);
            return Mathf.Max(1, (int)(today - f).TotalDays + 1);
        }
    }

    public static bool HasTrait(string t) => Data.learnedTraits.Contains(t);
    public static bool EvolvedToday => Data.lastEvolveDay == Today && !string.IsNullOrEmpty(Data.evolvedTonight);

    // Called when the game opens, and after "Simulate next day". Returns true if it evolved.
    public static bool TryEvolve()
    {
        NemesisSaveData d = Data;
        if (d.runs == 0 || string.IsNullOrEmpty(d.lastPlayDay)) return false;          // never met you
        if (string.CompareOrdinal(Today, d.lastPlayDay) <= 0) return false;            // still the same day
        if (d.lastEvolveDay == Today) return false;                                    // already evolved today
        if (!string.IsNullOrEmpty(d.lastEvolveDay) && string.CompareOrdinal(d.lastPlayDay, d.lastEvolveDay) < 0)
            return false;                                                              // needs a new run to learn from

        if (!HasTrait("DashPunisher") && d.lastRunDashes >= 6)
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
        Data.dayOffset++;
        Save();
        TryEvolve();
    }

    public static void RecordRun(bool won, bool foughtNemesis, float time, PlayProfile p,
                                 List<string> learnedLines, IReadOnlyList<NemesisTrait> traits, List<string> build, int kills = 0)
    {
        NemesisSaveData d = Data;
        d.runs++;
        d.totalKills += Mathf.Max(0, kills);
        d.lastPlayDay = Today;
        if (string.IsNullOrEmpty(d.firstPlayDay)) d.firstPlayDay = Today;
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
                    if (!d.stolenTricks.Contains(n))
                    {
                        d.stolenTricks.Add(n);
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
