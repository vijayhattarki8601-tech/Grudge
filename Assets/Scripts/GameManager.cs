using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// GRUDGE - Run state, HUD, Nemesis warning, end screens and restart.
// The HUD uses Unity's simple OnGUI system so it needs no UI setup.
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
    public static bool IsOver => I != null && I.isOver;

    public Health playerHealth;
    public WaveSpawner spawner;

    public float RunTime { get; private set; }
    public int Kills { get; private set; }
    public bool Won { get; private set; }

    bool isOver;
    string banner;
    float bannerTimer;
    GUIStyle bigStyle, smallStyle, centerStyle, leftStyle;

    // Palette
    static readonly Color UiPanel = new Color32(0x15, 0x18, 0x21, 235);
    static readonly Color UiText = new Color32(0xF2, 0xF4, 0xF8, 255);
    static readonly Color UiDim = new Color32(0x9A, 0xA3, 0xB5, 255);
    static readonly Color UiAccent = new Color32(0x2E, 0xC4, 0xF0, 255);
    static readonly Color UiDanger = new Color32(0xFF, 0x2E, 0x97, 255);
    static readonly Color UiHighlight = new Color32(0xFF, 0xE1, 0x4D, 255);
    static readonly Color NemesisViolet = new Color32(0xB0, 0x4D, 0xFF, 255);

    void Awake()
    {
        I = this;
        Enemy.All.Clear();   // static list survives scene reloads, so reset it
        Enemy.OnAnyEnemyDied += HandleEnemyDied;
    }

    void OnDestroy()
    {
        Enemy.OnAnyEnemyDied -= HandleEnemyDied;
        if (I == this) I = null;
    }

    void Start()
    {
        if (playerHealth == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) playerHealth = p.GetComponent<Health>();
        }
        if (spawner == null) spawner = FindFirstObjectByType<WaveSpawner>();

        if (playerHealth != null) playerHealth.OnDeath += HandlePlayerDeath;
        if (spawner != null) spawner.OnWaveStarted += w => ShowBanner("WAVE " + w + " / " + spawner.TotalWaves);
    }

    void HandleEnemyDied(Enemy e) { Kills++; }

    void HandlePlayerDeath()
    {
        if (isOver) return;
        isOver = true;
        Won = false;
        DisablePlayer();
    }

    public void Win()
    {
        if (isOver) return;
        isOver = true;
        Won = true;
        DisablePlayer();
    }

    void DisablePlayer()
    {
        if (playerHealth == null) return;
        var pc = playerHealth.GetComponent<PlayerController>();
        var ps = playerHealth.GetComponent<PlayerShooter>();
        if (pc) pc.enabled = false;
        if (ps) ps.enabled = false;
    }

    public void ShowBanner(string text, float seconds = 1.6f)
    {
        banner = text;
        bannerTimer = seconds;
    }

    void Update()
    {
        if (!isOver) RunTime += Time.deltaTime;
        if (bannerTimer > 0f) bannerTimer -= Time.deltaTime;

        var kb = Keyboard.current;
        if (isOver && kb != null && kb.rKey.wasPressedThisFrame)
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ================= HUD =================
    float S => Screen.height / 600f;

    void BuildStyles()
    {
        float s = S;
        bigStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(34 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bigStyle.normal.textColor = UiText;
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * s), wordWrap = true };
        smallStyle.normal.textColor = UiText;
        centerStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter };
        leftStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleLeft };
    }

    void DrawRect(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void Label(Rect r, string text, GUIStyle style, Color color)
    {
        Color old = style.normal.textColor;
        style.normal.textColor = color;
        GUI.Label(r, text, style);
        style.normal.textColor = old;
    }

    void OnGUI()
    {
        if (bigStyle == null) BuildStyles();
        float s = S;
        NemesisDirector dir = NemesisDirector.I;

        // HP bar (top left)
        if (playerHealth != null)
        {
            Rect bar = new Rect(16 * s, 16 * s, 220 * s, 18 * s);
            DrawRect(bar, UiPanel);
            float pct = playerHealth.HP / (float)playerHealth.maxHP;
            DrawRect(new Rect(bar.x + 2 * s, bar.y + 2 * s, (bar.width - 4 * s) * pct, bar.height - 4 * s), pct > 0.3f ? UiAccent : UiDanger);
            GUI.Label(new Rect(bar.x, bar.yMax + 2 * s, 300 * s, 22 * s), "HP " + playerHealth.HP + " / " + playerHealth.maxHP, smallStyle);
        }

        // Status line (top centre)
        string status;
        if (dir != null && dir.CurrentPhase != NemesisDirector.Phase.Waves) status = "NEMESIS";
        else status = spawner != null && spawner.CurrentWave > 0 ? "Wave " + spawner.CurrentWave + "/" + spawner.TotalWaves : "Get ready";
        GUI.Label(new Rect(0, 12 * s, Screen.width, 24 * s), status + "    " + FormatTime(RunTime) + "    Kills " + Kills, centerStyle);

        // Wave banner
        if (bannerTimer > 0f && !isOver && (dir == null || dir.CurrentPhase == NemesisDirector.Phase.Waves))
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 60 * s), banner, bigStyle);

        if (!isOver && dir != null && dir.CurrentPhase == NemesisDirector.Phase.Incoming) DrawIncoming(dir);
        if (!isOver && dir != null && dir.CurrentPhase == NemesisDirector.Phase.Fight && dir.Current != null) DrawBossBar(dir);
        if (isOver) DrawEndScreen(dir);

        // Controls hint (bottom left)
        if (!isOver)
            Label(new Rect(16 * s, Screen.height - 30 * s, 600 * s, 24 * s), "WASD move · Mouse aim · Hold left-click shoot · Space dash", smallStyle, UiDim);
    }

    void DrawIncoming(NemesisDirector dir)
    {
        float s = S;
        bool flash = Mathf.Repeat(Time.time, 0.5f) < 0.3f;
        if (flash) Label(new Rect(0, Screen.height * 0.16f, Screen.width, 60 * s), "DANGER", bigStyle, UiDanger);
        Label(new Rect(0, Screen.height * 0.16f + 50 * s, Screen.width, 26 * s), "Your Nemesis has studied you", centerStyle, UiText);

        float w = 520 * s, rowH = 26 * s;
        float h = (dir.Traits.Count * 2 + 1) * rowH;
        Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.16f + 84 * s, w, h);
        DrawRect(panel, UiPanel);

        float y = panel.y + rowH * 0.5f;
        for (int i = 0; i < dir.Traits.Count; i++)
        {
            Label(new Rect(panel.x + 18 * s, y, w - 36 * s, rowH), NemesisDirector.TraitName(dir.Traits[i]), leftStyle, NemesisViolet);
            Label(new Rect(panel.x + 18 * s, y + rowH * 0.85f, w - 36 * s, rowH), dir.TraitReasons[i], leftStyle, UiText);
            y += rowH * 2f;
        }
    }

    void DrawBossBar(NemesisDirector dir)
    {
        float s = S;
        Health h = dir.Current.Health;
        float w = 420 * s;
        Rect bar = new Rect((Screen.width - w) / 2f, 40 * s, w, 14 * s);
        DrawRect(bar, UiPanel);
        float pct = h.HP / (float)h.maxHP;
        DrawRect(new Rect(bar.x + 2 * s, bar.y + 2 * s, (bar.width - 4 * s) * pct, bar.height - 4 * s), NemesisViolet);

        var names = new List<string>();
        foreach (NemesisTrait t in dir.Traits) names.Add(NemesisDirector.TraitName(t));
        Label(new Rect(0, bar.yMax + 2 * s, Screen.width, 22 * s), "GRUDGE  ·  " + string.Join("  ·  ", names), centerStyle, NemesisViolet);
    }

    void DrawEndScreen(NemesisDirector dir)
    {
        float s = S;
        DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.6f));

        bool foughtNemesis = dir != null && (dir.CurrentPhase == NemesisDirector.Phase.Fight || dir.CurrentPhase == NemesisDirector.Phase.Defeated);
        string title, subtitle;
        Color titleColor;
        if (Won)
        {
            title = "GRUDGE DEFEATED";
            subtitle = "It will remember this.";
            titleColor = UiAccent;
        }
        else if (foughtNemesis)
        {
            title = "GRUDGE WINS";
            subtitle = "It ranks up. It remembers you.";
            titleColor = NemesisViolet;
        }
        else
        {
            title = "YOU DIED";
            subtitle = "The Nemesis was watching anyway.";
            titleColor = UiDanger;
        }

        float top = Screen.height * 0.14f;
        Label(new Rect(0, top, Screen.width, 50 * s), title, bigStyle, titleColor);
        Label(new Rect(0, top + 44 * s, Screen.width, 24 * s), subtitle, centerStyle, UiText);
        Label(new Rect(0, top + 68 * s, Screen.width, 24 * s), "Time " + FormatTime(RunTime) + "  ·  Kills " + Kills, centerStyle, UiDim);

        // What it learned
        List<string> lines = LearnedLines();
        if (lines.Count > 0)
        {
            float w = 560 * s, rowH = 24 * s;
            Rect panel = new Rect((Screen.width - w) / 2f, top + 104 * s, w, (lines.Count + 1.6f) * rowH);
            DrawRect(panel, UiPanel);
            Label(new Rect(panel.x + 18 * s, panel.y + 6 * s, w, rowH), "WHAT IT LEARNED ABOUT YOU", leftStyle, NemesisViolet);
            for (int i = 0; i < lines.Count; i++)
                Label(new Rect(panel.x + 18 * s, panel.y + 6 * s + rowH * (i + 1.1f), w - 36 * s, rowH), "•  " + lines[i], leftStyle, UiText);
        }

        Label(new Rect(0, Screen.height - 50 * s, Screen.width, 26 * s), "Press R to play again", centerStyle, UiHighlight);
    }

    List<string> LearnedLines()
    {
        var lines = new List<string>();
        PlayProfile p = PlayProfile.I;
        if (p == null || p.TrackedTime < 5f) return lines;

        if (p.TurnsObserved >= 8)
            lines.Add("When you changed direction, it guessed which way " + NemesisDirector.Pct(p.TurnPredictability) + " of the time (random guessing: 13%)");
        if (p.TotalDashes >= 3)
            lines.Add("You dashed " + PlayProfile.DashNames[p.FavoriteDashDir] + " " + NemesisDirector.Pct(p.FavoriteDashShare) + " of the time (" + p.TotalDashes + " dashes)");
        if (p.FavoriteCornerShare >= 0.05f)
            lines.Add("You spent " + NemesisDirector.Pct(p.FavoriteCornerShare) + " of the run in the " + PlayProfile.CornerNames[p.FavoriteCorner] + " corner");
        lines.Add("Average distance from enemies: " + p.AvgRange.ToString("0.0") + " m (" + (p.AvgRange >= 6.5f ? "you kite" : "you brawl") + ")");
        if (p.IdleShare >= 0.1f)
            lines.Add("You stood still " + NemesisDirector.Pct(p.IdleShare) + " of the time");
        return lines;
    }

    static string FormatTime(float t) => Mathf.FloorToInt(t / 60f) + ":" + Mathf.FloorToInt(t % 60f).ToString("00");
}
