using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Knows every arena and which one is picked. The pick is saved, so "Fight again"
// and the next visit open on the same arena.
public static class ArenaManager
{
    const string Key = "grudge_arena";
    static List<ArenaDef> all;
    static int index = -1;

    public static IReadOnlyList<ArenaDef> All
    {
        get
        {
            if (all != null && all.Count > 0 && all.TrueForAll(a => a != null)) return all;
            all = new List<ArenaDef>(Resources.LoadAll<ArenaDef>("Arenas"));
            all.Sort((a, b) => a.number.CompareTo(b.number));
            if (all.Count == 0)
            {
                Debug.LogWarning("ArenaManager: no arenas in Resources/Arenas, using the scene as Arena 1");
                all.Add(ScriptableObject.CreateInstance<ArenaDef>());   // its defaults are Arena 1
            }
            index = -1;
            return all;
        }
    }

    static int Index
    {
        get
        {
            int count = All.Count;   // first: loading the list resets the index
            if (index < 0)
            {
                int saved = PlayerPrefs.GetInt(Key, 1);
                index = Mathf.Max(0, all.FindIndex(a => a.number == saved));
            }
            return Mathf.Clamp(index, 0, count - 1);
        }
    }

    public static ArenaDef Current => All[Index];
    public static bool HasNext => Index < All.Count - 1;
    public static bool HasPrevious => Index > 0;

    // Moves to the next (+1) or previous (-1) arena and loads it. Returns false at either end.
    public static bool Step(int step)
    {
        int to = Index + step;
        if (to < 0 || to >= All.Count) return false;
        index = to;
        PlayerPrefs.SetInt(Key, Current.number);
        PlayerPrefs.Save();
        ArenaStage.Show(Current);
        return true;
    }
}
