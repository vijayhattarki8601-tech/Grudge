using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// GRUDGE - Run state, HUD and restart.
// The HUD uses Unity's simple OnGUI system so it needs no UI setup.
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
    public static bool IsOver => I != null && I.isOver;

    public Health playerHealth;
    public WaveSpawner spawner;

    public float RunTime { get; private set; }
    public int Kills { get; private set; }

    bool isOver;
    string banner;
    float bannerTimer;
    GUIStyle bigStyle, smallStyle, centerStyle;

    // Palette
    static readonly Color UiPanel = new Color32(0x15, 0x18, 0x21, 230);
    static readonly Color UiText = new Color32(0xF2, 0xF4, 0xF8, 255);
    static readonly Color UiDim = new Color32(0x9A, 0xA3, 0xB5, 255);
    static readonly Color UiAccent = new Color32(0x2E, 0xC4, 0xF0, 255);
    static readonly Color UiDanger = new Color32(0xFF, 0x2E, 0x97, 255);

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
        if (spawner != null)
        {
            spawner.OnWaveStarted += w => ShowBanner("WAVE " + w + " / " + spawner.TotalWaves);
            spawner.OnAllWavesCleared += () => ShowBanner("ALL WAVES CLEARED");
        }
    }

    void HandleEnemyDied(Enemy e) { Kills++; }

    void HandlePlayerDeath()
    {
        isOver = true;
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

    // ---------- HUD ----------
    void BuildStyles()
    {
        float s = Screen.height / 600f;
        bigStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(34 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        bigStyle.normal.textColor = UiText;
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16 * s) };
        smallStyle.normal.textColor = UiText;
        centerStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter };
    }

    void DrawRect(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        if (bigStyle == null) BuildStyles();
        float s = Screen.height / 600f;

        // HP bar (top left)
        if (playerHealth != null)
        {
            Rect bar = new Rect(16 * s, 16 * s, 220 * s, 18 * s);
            DrawRect(bar, UiPanel);
            float pct = playerHealth.HP / (float)playerHealth.maxHP;
            DrawRect(new Rect(bar.x + 2 * s, bar.y + 2 * s, (bar.width - 4 * s) * pct, bar.height - 4 * s), pct > 0.3f ? UiAccent : UiDanger);
            GUI.Label(new Rect(bar.x, bar.yMax + 2 * s, 300 * s, 22 * s), "HP " + playerHealth.HP + " / " + playerHealth.maxHP, smallStyle);
        }

        // Wave + time (top centre)
        string waveTxt = spawner != null && spawner.CurrentWave > 0 ? "Wave " + spawner.CurrentWave + "/" + spawner.TotalWaves : "Get ready";
        GUI.Label(new Rect(0, 12 * s, Screen.width, 24 * s), waveTxt + "    " + FormatTime(RunTime) + "    Kills " + Kills, centerStyle);

        // Banner (centre)
        if (bannerTimer > 0f && !isOver)
            GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 60 * s), banner, bigStyle);

        // Game over
        if (isOver)
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.55f));
            Color old = bigStyle.normal.textColor;
            bigStyle.normal.textColor = UiDanger;
            GUI.Label(new Rect(0, Screen.height * 0.35f, Screen.width, 60 * s), "YOU DIED", bigStyle);
            bigStyle.normal.textColor = old;
            GUI.Label(new Rect(0, Screen.height * 0.35f + 60 * s, Screen.width, 30 * s),
                "Survived " + FormatTime(RunTime) + "  ·  Kills " + Kills + "  ·  Press R to restart", centerStyle);
        }

        // Controls hint (bottom left)
        Color c = smallStyle.normal.textColor;
        smallStyle.normal.textColor = UiDim;
        GUI.Label(new Rect(16 * s, Screen.height - 30 * s, 600 * s, 24 * s), "WASD move · Mouse aim · Hold left-click shoot · Space dash", smallStyle);
        smallStyle.normal.textColor = c;
    }

    static string FormatTime(float t) => Mathf.FloorToInt(t / 60f) + ":" + Mathf.FloorToInt(t % 60f).ToString("00");
}
