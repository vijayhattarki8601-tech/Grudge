using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// GRUDGE - Run state, Nemesis Dossier, HUD, Nemesis warning,
// end screens, restart, and game feel (screen shake + hit-stop).
// The start screen is MainScreen (uGUI, built in code). Its Dossier button opens the
// Dossier drawn here, which has a Back button to the main screen.
// The HUD uses Unity's simple OnGUI system so it needs no UI setup.
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
    public static bool IsOver => I != null && I.isOver;
    // True while the "You died" revive screen is up (the game is paused).
    public static bool IsDowned => I != null && I.downed;

    public Health playerHealth;
    public WaveSpawner spawner;

    [Header("Hit pause (short slow-motion on impact)")]
    [Tooltip("Seconds the game nearly stops each time the PLAYER is hit. 0 = never. It was 0.06, which felt like the game sticking when hits came close together.")]
    [Range(0f, 0.3f)] public float playerHitPause = 0f;
    [Tooltip("Seconds the game nearly stops when the Nemesis dies.")]
    [Range(0f, 0.5f)] public float nemesisDeathPause = 0.25f;

    [Header("Coins")]
    [Tooltip("Coins earned for each regular enemy killed (the Nemesis gives none).")]
    public int coinsPerKill = 1;

    [Header("Revive (waves only, never against the Nemesis)")]
    [Tooltip("Coins it costs to revive.")]
    public int reviveCost = 10;
    [Tooltip("Share of max HP the player comes back with. 0.5 = 50%.")]
    [Range(0.05f, 1f)] public float reviveHealthPercent = 0.5f;
    [Tooltip("Seconds the player can't be hurt after reviving (they blink white).")]
    public float reviveInvulnSeconds = 2f;
    [Tooltip("Enemies closer than this (m) are pushed away when the player revives. 0 = no push.")]
    public float revivePushRadius = 4f;
    [Tooltip("How far (m) those enemies are pushed.")]
    public float revivePushDistance = 2.5f;
    [Tooltip("Placeholder ad: how many seconds the fake 'Ad playing' screen lasts.")]
    public float placeholderAdSeconds = 3f;

    public float RunTime { get; private set; }
    public int Kills { get; private set; }
    public bool Won { get; private set; }

    public bool InDossier { get; private set; } = true;

    bool isOver;
    bool downed;
    float downedAt;   // unscaled time the revive screen opened; buttons and keys wait a moment
    bool CanUseReviveScreen => Time.unscaledTime - downedAt > 0.6f && !RewardedAd.IsPlaying;

    // "Fight again" reloads the scene and skips the Dossier, so a new run starts in one click.
    static bool skipDossierOnce;

    // Debug-only buttons (Simulate next day, Reset save). Hidden in release web builds.
    public static bool ShowDebug => Application.isEditor || Debug.isDebugBuild;

    // Mute, saved between sessions (web portals require a mute option).
    const string MuteKey = "grudge_muted";
    public static bool Muted
    {
        get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
        set { PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); PlayerPrefs.Save(); AudioListener.volume = value ? 0f : 1f; }
    }

    bool firstEverRun;
    float overAt;   // unscaled time the run ended; keys are ignored for a moment so a held Space doesn't skip the end screen
    bool CanLeaveEndScreen => Time.unscaledTime - overAt > 1f;
    bool recorded;
    string dossierMsg = "";
    string banner;
    float bannerTimer;
    GUIStyle bigStyle, smallStyle, centerStyle, leftStyle, buttonStyle, smallButtonStyle;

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
        RewardedAd.ResetState();
        Enemy.All.Clear();   // static list survives scene reloads, so reset it
        Enemy.OnAnyEnemyDied += HandleEnemyDied;

        // Open on the Nemesis Dossier. Time is paused until the player starts the run.
        NemesisSave.Load();
        NemesisSave.TryEvolveAll();
        ArenaStage.Show(ArenaManager.Current);   // the arena picked on the main screen
        AudioListener.volume = Muted ? 0f : 1f;
        firstEverRun = NemesisSave.TotalRuns == 0;
        InDossier = true;
        Time.timeScale = 0f;
    }

    // Leaving the window or tab: write the coins to disk in case the game is closed.
    void OnApplicationFocus(bool focused) { if (!focused) CoinWallet.Save(); }

    void OnDestroy()
    {
        CoinWallet.Save();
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

        if (playerHealth != null)
        {
            playerHealth.OnDeath += HandlePlayerDeath;
            playerHealth.OnDamaged += _ => { CameraShake.Add(0.45f); HitStop(playerHitPause); };
        }
        SetPlayerEnabled(false);

        // Build these models now, behind the menu, instead of in the middle of a fight.
        VoxelModel.Prewarm("KauravaSwordsman", "KauravaArcher", "Duryodhana", "ArrowPlayer", "ArrowRed");

        if (spawner != null) spawner.OnWaveStarted += w => ShowBanner("WAVE " + w + " / " + spawner.TotalWaves);

        if (skipDossierOnce)
        {
            skipDossierOnce = false;
            StartRun();
        }
        else if (InDossier && useMainScreen)
        {
            MainScreen.Open();
        }
    }

    [Header("Start screen")]
    [Tooltip("Open on the Indian-style main screen. Off = open straight on the old Dossier screen.")]
    public bool useMainScreen = true;

    // Main screen > Dossier: hide the main screen and draw the Dossier (with a Back button).
    public void ShowDossierFromMenu()
    {
        if (!InDossier) return;
        MainScreen.Close();
    }

    void FightAgain()
    {
        skipDossierOnce = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void OpenDossier()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void HandleEnemyDied(Enemy e)
    {
        Kills++;
        if (e is Nemesis) { CameraShake.Add(1f); HitStop(nemesisDeathPause); }
        else { CameraShake.Add(0.12f); CoinWallet.Add(coinsPerKill); }
    }

    public void StartRun()
    {
        if (!InDossier) return;
        MainScreen.Close();
        InDossier = false;
        ApplyStolenTricks();
        SetPlayerEnabled(true);
        Time.timeScale = 1f;
    }

    // Tricks stolen from a defeated Nemesis make every future run a little stronger.
    void ApplyStolenTricks()
    {
        if (playerHealth == null) return;
        var pc = playerHealth.GetComponent<PlayerController>();
        var ps = playerHealth.GetComponent<PlayerShooter>();
        foreach (string t in NemesisSave.StolenTricks)
        {
            if (t == "Predictor" && ps) ps.bulletSpeed *= 1.15f;
            else if (t == "Sniper" && ps) ps.damage += 2;
            else if ((t == "Closer" || t == "DashPunisher") && pc) pc.dashCooldown *= 0.85f;
            else if (t == "CornerFlusher") playerHealth.AddMax(15, true);
        }
    }

    void SetPlayerEnabled(bool on)
    {
        if (playerHealth == null) return;
        var pc = playerHealth.GetComponent<PlayerController>();
        var ps = playerHealth.GetComponent<PlayerShooter>();
        if (pc) pc.enabled = on;
        if (ps) ps.enabled = on;
    }

    public void HitStop(float seconds)
    {
        if (seconds <= 0f) return;
        if (Time.timeScale < 0.99f) return;   // already paused (dossier, upgrade, another hit-stop)
        StartCoroutine(HitStopRoutine(seconds));
    }

    IEnumerator HitStopRoutine(float seconds)
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seconds);
        if (Mathf.Approximately(Time.timeScale, 0.05f)) Time.timeScale = 1f;
    }

    void RecordRun()
    {
        if (recorded) return;
        recorded = true;
        NemesisDirector dir = NemesisDirector.I;
        bool fought = dir != null && (dir.CurrentPhase == NemesisDirector.Phase.Fight || dir.CurrentPhase == NemesisDirector.Phase.Defeated);
        IReadOnlyList<NemesisTrait> traits = dir != null ? dir.Traits : null;
        List<string> build = UpgradeManager.I != null ? UpgradeManager.I.Picked : null;
        NemesisSave.RecordRun(Won, fought, RunTime, PlayProfile.I, LearnedLines(), traits, build, Kills);
    }

    void HandlePlayerDeath()
    {
        if (isOver || downed) return;

        // Revive is offered only before the Nemesis arrives. Losing to the Nemesis is
        // always a real loss: no coins or ads can buy a way past it.
        NemesisDirector dir = NemesisDirector.I;
        bool beforeNemesis = dir == null || dir.CurrentPhase == NemesisDirector.Phase.Waves || dir.CurrentPhase == NemesisDirector.Phase.Incoming;
        if (beforeNemesis)
        {
            downed = true;
            downedAt = Time.unscaledTime;
            DisablePlayer();
            CoinWallet.Save();
            StopAllCoroutines();   // cancel a running hit-stop so it can't unpause the game
            Time.timeScale = 0f;
            return;
        }
        FinishDeath();
    }

    // "Give up" on the revive screen, or any death against the Nemesis: the normal lose flow.
    void FinishDeath()
    {
        if (isOver) return;
        if (downed)
        {
            downed = false;
            Time.timeScale = 1f;
        }
        isOver = true;
        overAt = Time.unscaledTime;
        Won = false;
        DisablePlayer();
        RecordRun();
    }

    void ReviveWithCoins()
    {
        if (!downed || !CanUseReviveScreen) return;
        if (!CoinWallet.Spend(reviveCost)) return;
        Revive();
    }

    void ReviveWithAd()
    {
        if (!downed || !CanUseReviveScreen) return;
        RewardedAd.Show(this, placeholderAdSeconds, () => { if (downed) Revive(); }, null);
    }

    void GiveUp()
    {
        if (!downed || !CanUseReviveScreen) return;
        FinishDeath();
    }

    // Back on the same spot, at the same moment, with some HP and a short untouchable window.
    void Revive()
    {
        if (!downed || playerHealth == null) return;
        downed = false;

        int hp = Mathf.CeilToInt(playerHealth.maxHP * reviveHealthPercent);
        playerHealth.Revive(hp, reviveInvulnSeconds);
        var flash = playerHealth.GetComponent<HitFlash>();
        if (flash) flash.Blink(reviveInvulnSeconds);

        PushEnemiesAway(playerHealth.transform.position);

        Time.timeScale = 1f;
        SetPlayerEnabled(true);
        ShowBanner("BACK IN THE FIGHT", 1.2f);
    }

    // A light shove so the player isn't revived inside a crowd. Enemy arrows close by are removed.
    void PushEnemiesAway(Vector3 center)
    {
        if (revivePushRadius <= 0f) return;
        foreach (Enemy e in Enemy.All)
        {
            if (e == null || e is Nemesis) continue;
            Vector3 d = e.transform.position - center;
            d.y = 0f;
            float m = d.magnitude;
            if (m >= revivePushRadius) continue;
            Vector3 dir = m > 0.01f ? d / m : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 p = e.transform.position + dir * revivePushDistance * (1f - m / revivePushRadius * 0.5f);
            p.x = Mathf.Clamp(p.x, -e.boundX, e.boundX);
            p.z = Mathf.Clamp(p.z, -e.boundZ, e.boundZ);
            e.transform.position = p;
        }
        foreach (Bullet b in FindObjectsByType<Bullet>(FindObjectsSortMode.None))
        {
            if (b == null || b.FromPlayer) continue;
            Vector3 d = b.transform.position - center;
            d.y = 0f;
            if (d.magnitude < revivePushRadius) Destroy(b.gameObject);
        }
    }

    public void Win()
    {
        if (isOver) return;
        isOver = true;
        overAt = Time.unscaledTime;
        Won = true;
        DisablePlayer();
        RecordRun();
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
        if (InDossier && kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            StartRun();
        if (downed && CanUseReviveScreen && kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame) ReviveWithAd();
            else if (kb.digit2Key.wasPressedThisFrame) ReviveWithCoins();
            else if (kb.digit3Key.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) GiveUp();
        }
        if (isOver && CanLeaveEndScreen && kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            FightAgain();
        if (isOver && CanLeaveEndScreen && kb != null && kb.rKey.wasPressedThisFrame)
            OpenDossier();
        if (kb != null && kb.mKey.wasPressedThisFrame)
            Muted = !Muted;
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
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(17 * s), fontStyle = FontStyle.Bold };
        smallButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(12 * s) };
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

        if (InDossier)
        {
            if (MainScreen.IsOpen) return;   // the main screen draws itself (uGUI)
            DrawDossier();
            DrawMuteButton();
            if (useMainScreen && GUI.Button(new Rect(16 * s, 12 * s, 110 * s, 30 * s), "<  BACK", smallButtonStyle))
                MainScreen.Open();
            return;
        }
        DrawMuteButton();

        // HP bar (top left)
        if (playerHealth != null)
        {
            Rect bar = new Rect(16 * s, 16 * s, 220 * s, 18 * s);
            DrawRect(bar, UiPanel);
            float pct = playerHealth.HP / (float)playerHealth.maxHP;
            DrawRect(new Rect(bar.x + 2 * s, bar.y + 2 * s, (bar.width - 4 * s) * pct, bar.height - 4 * s), pct > 0.3f ? UiAccent : UiDanger);
            GUI.Label(new Rect(bar.x, bar.yMax + 2 * s, 300 * s, 22 * s), "HP " + playerHealth.HP + " / " + playerHealth.maxHP, smallStyle);
            Label(new Rect(bar.x, bar.yMax + 22 * s, 300 * s, 22 * s), "Coins " + CoinWallet.Coins, smallStyle, UiHighlight);
        }

        // Status line (top centre)
        string status;
        if (dir != null && dir.CurrentPhase != NemesisDirector.Phase.Waves) status = "NEMESIS";
        else status = spawner != null && spawner.CurrentWave > 0 ? "Wave " + spawner.CurrentWave + "/" + spawner.TotalWaves : "Get ready";
        GUI.Label(new Rect(0, 12 * s, Screen.width, 24 * s), status + "    " + FormatTime(RunTime) + "    Kills " + Kills, centerStyle);

        // Wave banner
        if (bannerTimer > 0f && !isOver && (dir == null || dir.CurrentPhase == NemesisDirector.Phase.Waves))
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 60 * s), banner, bigStyle);

        bool choosing = UpgradeManager.I != null && UpgradeManager.I.Choosing;
        if (!isOver && !downed && !choosing && dir != null && dir.CurrentPhase == NemesisDirector.Phase.Incoming) DrawIncoming(dir);
        if (!isOver && dir != null && dir.CurrentPhase == NemesisDirector.Phase.Fight && dir.Current != null) DrawBossBar(dir);
        if (isOver) DrawEndScreen(dir);
        if (downed) DrawReviveScreen();

        // First-ever run: a short how-to in the middle of the screen for the first few seconds
        if (firstEverRun && !isOver && !downed && RunTime < 8f)
        {
            float w = 540 * s, rowH = 26 * s;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.62f, w, rowH * 3.4f);
            DrawRect(panel, UiPanel);
            Label(new Rect(panel.x, panel.y + 6 * s, w, rowH), "WASD move  ·  Mouse aim  ·  Hold left-click shoot  ·  Space dash", centerStyle, UiText);
            Label(new Rect(panel.x, panel.y + 6 * s + rowH, w, rowH), "Survive the waves. Your Nemesis is watching how you move.", centerStyle, UiDim);
            Label(new Rect(panel.x, panel.y + 6 * s + rowH * 2, w, rowH), "Then it comes for you, built to beat YOUR habits.", centerStyle, NemesisViolet);
        }

        // Controls hint (bottom left)
        if (!isOver && !downed)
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
        Label(new Rect(0, bar.yMax + 2 * s, Screen.width, 22 * s), ArenaManager.Current.hudName + " (Rank " + dir.Current.Rank + ")  ·  " + string.Join("  ·  ", names), centerStyle, NemesisViolet);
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
            title = ArenaManager.Current.hudName + " DEFEATED";
            string stolen = NemesisSave.Data.lastStolen;
            subtitle = string.IsNullOrEmpty(stolen) ? "It will remember this." : "You stole a trick: " + NemesisSave.TrickPerk(stolen);
            titleColor = UiAccent;
        }
        else if (foughtNemesis)
        {
            title = ArenaManager.Current.hudName + " WINS";
            subtitle = "It ranks up to Rank " + NemesisSave.Data.rank + ". It remembers you.";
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

        float bw = 240 * s, bh = 44 * s, gap = 16 * s;
        float by = Screen.height - 90 * s;
        string again = Won ? "FIGHT AGAIN  (Space)" : "REVENGE  (Space)";
        if (GUI.Button(new Rect(Screen.width / 2f - bw - gap / 2f, by, bw, bh), again, buttonStyle)) FightAgain();
        if (GUI.Button(new Rect(Screen.width / 2f + gap / 2f, by, bw, bh), (useMainScreen ? "MENU  (R)" : "DOSSIER  (R)"), buttonStyle)) OpenDossier();
    }

    // ================= REVIVE SCREEN (waves only) =================
    void DrawReviveScreen()
    {
        float s = S;
        DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.6f));

        if (RewardedAd.IsPlaying)
        {
            // Placeholder ad. A real rewarded ad covers the screen itself.
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.04f, 0.06f, 0.95f));
            Label(new Rect(0, Screen.height * 0.4f, Screen.width, 50 * s), "Ad playing...", bigStyle, UiText);
            Label(new Rect(0, Screen.height * 0.4f + 48 * s, Screen.width, 24 * s),
                "You'll be back in " + Mathf.CeilToInt(RewardedAd.PlaceholderSecondsLeft) + "s", centerStyle, UiDim);
            return;
        }

        float top = Screen.height * 0.2f;
        Label(new Rect(0, top, Screen.width, 50 * s), "YOU DIED", bigStyle, UiDanger);
        Label(new Rect(0, top + 44 * s, Screen.width, 24 * s), "Get back up right here, with half your HP?", centerStyle, UiText);
        Label(new Rect(0, top + 68 * s, Screen.width, 24 * s), "Time " + FormatTime(RunTime) + "  ·  Kills " + Kills + "  ·  Coins " + CoinWallet.Coins, centerStyle, UiDim);

        float bw = 300 * s, bh = 44 * s, gap = 12 * s;
        float x = (Screen.width - bw) / 2f;
        float y = top + 112 * s;
        bool ready = CanUseReviveScreen;

        GUI.enabled = ready;
        if (GUI.Button(new Rect(x, y, bw, bh), "WATCH AN AD  (1)", buttonStyle)) ReviveWithAd();
        y += bh + gap;

        bool canPay = CoinWallet.CanAfford(reviveCost);
        GUI.enabled = ready && canPay;
        if (GUI.Button(new Rect(x, y, bw, bh), "USE " + reviveCost + " COINS  (2)", buttonStyle)) ReviveWithCoins();
        if (!canPay)
            Label(new Rect(0, y + bh, Screen.width, 20 * s), "You have " + CoinWallet.Coins + ". Each enemy you kill gives " + coinsPerKill + ".", centerStyle, UiDim);
        y += bh + gap + (canPay ? 0f : 18 * s);

        GUI.enabled = ready;
        if (GUI.Button(new Rect(x, y, bw, bh), "GIVE UP  (3)", buttonStyle)) GiveUp();
        GUI.enabled = true;

        Label(new Rect(0, y + bh + 14 * s, Screen.width, 22 * s), "No revives against the Nemesis.", centerStyle, NemesisViolet);
    }

    // ================= NEMESIS DOSSIER (start screen) =================
    void DrawDossier()
    {
        float s = S;
        NemesisSaveData d = NemesisSave.Data;
        DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.04f, 0.06f, 0.92f));

        float w = 620 * s, x = (Screen.width - w) / 2f, y = 22 * s, row = 22 * s;
        Label(new Rect(0, y, Screen.width, 44 * s), "NEMESIS DOSSIER", bigStyle, NemesisViolet);
        y += 44 * s;

        if (d.runs == 0)
        {
            Label(new Rect(0, y, Screen.width, row), ArenaManager.Current.hudName + " hasn't met you yet.", centerStyle, UiText);
            Label(new Rect(0, y + row, Screen.width, row), "Survive the waves. While you fight, it studies how you move.", centerStyle, UiDim);
            Label(new Rect(0, y + row * 2, Screen.width, row), "Then it comes for you, built to beat YOUR habits.", centerStyle, UiDim);
            y += row * 3.6f;
        }
        else
        {
            Label(new Rect(0, y, Screen.width, row), ArenaManager.Current.hudName + "  ·  Rank " + d.rank + (d.hardened ? "  ·  Hardened" : ""), centerStyle, UiText);
            Label(new Rect(0, y + row, Screen.width, row), "It has beaten you " + d.beatYou + "x  ·  You have beaten it " + d.youBeatIt + "x  ·  Runs " + d.runs, centerStyle, UiDim);
            y += row * 2.4f;

            // Overnight evolution: the D1 hook
            if (NemesisSave.EvolvedToday)
            {
                Rect box = new Rect(x, y, w, row * 3.2f);
                DrawRect(box, new Color(0.69f, 0.30f, 1f, 0.18f));
                Label(new Rect(x + 14 * s, y + 4 * s, w - 28 * s, row), "OVERNIGHT, IT EVOLVED: " + d.evolvedTonight, leftStyle, UiDanger);
                Label(new Rect(x + 14 * s, y + row * 1.1f, w - 28 * s, row * 2f), d.evolvedReason, smallStyle, UiText);
                y += row * 3.6f;
            }

            // What it learned last time
            if (d.lastLearnedLines.Count > 0)
            {
                int n = Mathf.Min(4, d.lastLearnedLines.Count);
                Rect panel = new Rect(x, y, w, row * (n + 1.4f));
                DrawRect(panel, UiPanel);
                Label(new Rect(x + 14 * s, y + 4 * s, w, row), "WHAT IT LEARNED LAST RUN", leftStyle, NemesisViolet);
                for (int i = 0; i < n; i++)
                    Label(new Rect(x + 14 * s, y + 4 * s + row * (i + 1), w - 28 * s, row), "•  " + d.lastLearnedLines[i], leftStyle, UiText);
                y += panel.height + 8 * s;
            }

            if (NemesisSave.StolenTricks.Count > 0)
            {
                var perks = new List<string>();
                foreach (string t in NemesisSave.StolenTricks) perks.Add(NemesisSave.TrickPerk(t));
                Label(new Rect(x, y, w, row * 2f), "Your stolen tricks: " + string.Join("  ·  ", perks), smallStyle, UiAccent);
                y += row * 2f;
            }
            if (d.lastBuild.Count > 0)
            {
                Label(new Rect(x, y, w, row), "Your last build: " + string.Join(", ", d.lastBuild), leftStyle, UiDim);
                y += row * 1.2f;
            }
        }

        // Buttons
        float bw = 260 * s, bh = 44 * s, by = Mathf.Max(y + 10 * s, Screen.height - 150 * s);
        if (GUI.Button(new Rect((Screen.width - bw) / 2f, by, bw, bh), "START RUN  (Enter)", buttonStyle)) StartRun();

        float sw = 260 * s, sh = 30 * s;
        if (d.runs > 0 && ShowDebug)
        {
            if (GUI.Button(new Rect((Screen.width - sw) / 2f, by + bh + 10 * s, sw, sh), "Simulate next day  >>", smallButtonStyle))
            {
                NemesisSave.SimulateNextDay();
                dossierMsg = NemesisSave.EvolvedToday ? "" : "Nothing new to learn yet. Play a run, then simulate the next day.";
            }
            string hint = string.IsNullOrEmpty(dossierMsg) ? "For reviewers: skips to tomorrow so you can see your Nemesis evolve overnight." : dossierMsg;
            Label(new Rect(0, by + bh + sh + 12 * s, Screen.width, row), hint, centerStyle, string.IsNullOrEmpty(dossierMsg) ? UiDim : UiHighlight);
        }
        if (ShowDebug && GUI.Button(new Rect(Screen.width - 110 * s, Screen.height - 34 * s, 96 * s, 24 * s), "Reset save", smallButtonStyle))
        {
            NemesisSave.ResetAll();
            dossierMsg = "";
        }

        Label(new Rect(16 * s, Screen.height - 30 * s, 600 * s, 24 * s), "WASD move · Mouse aim · Hold left-click shoot · Space dash", smallStyle, UiDim);
    }

    void DrawMuteButton()
    {
        float s = S;
        if (GUI.Button(new Rect(Screen.width - 96 * s, 12 * s, 84 * s, 26 * s), Muted ? "Sound: off" : "Sound: on", smallButtonStyle))
            Muted = !Muted;
    }

    List<string> LearnedLines()
    {
        var lines = new List<string>();
        PlayProfile p = PlayProfile.I;
        if (p == null || p.TrackedTime < 5f) return lines;

        if (p.TurnsObserved >= 8)
            lines.Add("It predicted your turns " + NemesisDirector.Pct(p.TurnPredictability) + " of the time (random: 13%)");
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
