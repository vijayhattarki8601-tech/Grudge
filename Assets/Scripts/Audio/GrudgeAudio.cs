using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// GRUDGE - Music and sound effects. Creates itself when the game starts (no scene setup needed)
// and survives the scene reloads between runs, so the music never restarts with a hiccup.
// Clips live in Assets/Resources/Audio (made by Tools/VoxelGen/audiogen.py).
// Mute is the existing Sound button / M key: it sets AudioListener.volume, which silences everything here.
public class GrudgeAudio : MonoBehaviour
{
    public static GrudgeAudio I { get; private set; }

    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;
    public float crossfadeSeconds = 1.2f;

    // Per-clip balance (the Nemesis track and the conch are mastered hotter)
    static readonly Dictionary<string, float> Trim = new Dictionary<string, float>
    {
        { "music_nemesis", 0.55f }, { "music_waves", 0.9f }, { "music_dossier", 1f },
        { "stinger_danger", 0.55f }, { "sfx_bow", 0.35f }, { "sfx_arrow_hit", 0.45f },
        { "sfx_enemy_death", 0.6f }, { "sfx_gada_slam", 0.9f }, { "sfx_click", 0.8f }, { "sfx_upgrade", 1f },
    };

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    readonly HashSet<int> hookedEnemies = new HashSet<int>();
    AudioSource musicA, musicB;
    readonly AudioSource[] sfxPool = new AudioSource[8];   // several voices, so each sound keeps its own pitch
    int nextVoice;
    bool aIsCurrent = true;
    string currentMusic;

    // Edge detection for game events
    bool wasOver, wasChoosing, wasInDossier = true;
    float incomingT, nextStep;
    int stepIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (I != null) return;
        var go = new GameObject("GrudgeAudio");
        DontDestroyOnLoad(go);
        go.AddComponent<GrudgeAudio>();
    }

    void Awake()
    {
        I = this;
        musicA = gameObject.AddComponent<AudioSource>();
        musicB = gameObject.AddComponent<AudioSource>();
        foreach (var m in new[] { musicA, musicB }) { m.loop = true; m.playOnAwake = false; m.volume = 0f; }
        for (int i = 0; i < sfxPool.Length; i++)
        {
            sfxPool[i] = gameObject.AddComponent<AudioSource>();
            sfxPool[i].playOnAwake = false;
        }

        Bullet.OnFired += OnBulletFired;
        Enemy.OnAnyEnemyDied += OnEnemyDied;
        DangerZone.OnExploded += () => Play("sfx_bomb", 0.7f);
        GadaCrack.OnSlam += () => Play("sfx_gada_slam", 1f, 0.08f);
        SceneManager.sceneLoaded += (s, m) => HookScene();
        HookScene();
        PreloadClips();
    }

    // Decode every clip at startup. Otherwise each one is decoded the first time it plays,
    // which stalls a frame mid-game (worst for the music when a run starts or the Nemesis arrives).
    void PreloadClips()
    {
        foreach (AudioClip c in Resources.LoadAll<AudioClip>("Audio"))
        {
            clips[c.name] = c;
            c.LoadAudioData();
        }
    }

    void OnDestroy()
    {
        Bullet.OnFired -= OnBulletFired;
        Enemy.OnAnyEnemyDied -= OnEnemyDied;
    }

    // ---------- Hooks that need the objects of the current scene
    void HookScene()
    {
        hookedEnemies.Clear();
        wasOver = false;
        wasChoosing = false;
        wasInDossier = true;
        incomingT = 0f; nextStep = 0f; stepIndex = 0;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            if (p.TryGetComponent(out PlayerController pc)) pc.OnDash += _ => Play("sfx_dash", 0.8f, 0.08f);
            if (p.TryGetComponent(out Health h)) h.OnDamaged += _ => Play("sfx_player_hurt", 1f, 0.06f);
        }
        WaveSpawner spawner = FindFirstObjectByType<WaveSpawner>();
        if (spawner != null) spawner.OnWaveStarted += _ => Play("sfx_wave", 0.9f);
    }

    void OnBulletFired(Bullet b, bool fromPlayer)
    {
        if (fromPlayer) Play("sfx_bow", 1f, 0.1f);
        else Play("sfx_bow", 0.8f, 0.15f, 0.72f);   // enemy bows: lower and heavier
    }

    void OnEnemyDied(Enemy e)
    {
        if (e is Nemesis) Play("sfx_nemesis_death", 1f);
        else Play("sfx_enemy_death", 1f, 0.1f);
    }

    // ---------- Per-frame: music state and event edges
    void Update()
    {
        // New enemies: hook their hit sound (arrow thunk on goons, metal clank on the Nemesis)
        foreach (Enemy e in Enemy.All)
        {
            if (e == null || !hookedEnemies.Add(e.GetInstanceID())) continue;
            if (e.TryGetComponent(out Health h))
            {
                bool boss = e is Nemesis;
                h.OnDamaged += _ => { if (boss) Play("sfx_sword", 0.7f, 0.06f, 0.8f); else Play("sfx_arrow_hit", 1f, 0.05f); };
            }
        }

        GameManager gm = GameManager.I;
        NemesisDirector dir = NemesisDirector.I;
        bool over = GameManager.IsOver;
        bool inDossier = gm != null && gm.InDossier;
        NemesisDirector.Phase phase = dir != null ? dir.CurrentPhase : NemesisDirector.Phase.Waves;

        if (wasInDossier && !inDossier) Play("sfx_click", 1f);
        bool choosingNow = UpgradeManager.I != null && UpgradeManager.I.Choosing;
        if (phase == NemesisDirector.Phase.Incoming && !choosingNow && !over)
        {
            // DANGER: a giant walks in. The 2 s footsteps clip repeats for the whole warning
            // (audio only, no camera shake).
            if (incomingT >= nextStep)
            {
                if (stepIndex % 4 == 0) Play("stinger_danger", 1f);
                stepIndex++;
                nextStep += 0.5f;
            }
            incomingT += Time.deltaTime;
        }
        if (over && !wasOver) Play(gm != null && gm.Won ? "stinger_win" : "stinger_lose", 1f);

        bool choosing = UpgradeManager.I != null && UpgradeManager.I.Choosing;
        if (wasChoosing && !choosing) Play("sfx_upgrade", 1f);

        wasInDossier = inDossier;
        wasOver = over;
        wasChoosing = choosing;

        // Music
        string want;
        if (inDossier) want = "music_dossier";
        else if (over) want = null;   // let the win/lose stinger speak; the Dossier track returns on the next screen
        else if (phase == NemesisDirector.Phase.Fight || phase == NemesisDirector.Phase.Incoming) want = "music_nemesis";
        else want = "music_waves";
        SetMusic(want);
        UpdateCrossfade();
    }

    // ---------- Music crossfade
    void SetMusic(string name)
    {
        if (name == currentMusic) return;
        currentMusic = name;
        AudioSource next = aIsCurrent ? musicB : musicA;
        aIsCurrent = !aIsCurrent;
        if (name != null)
        {
            next.clip = Clip(name);
            next.volume = 0f;
            if (next.clip != null) next.Play();
        }
        else next.clip = null;
    }

    void UpdateCrossfade()
    {
        AudioSource cur = aIsCurrent ? musicA : musicB;
        AudioSource old = aIsCurrent ? musicB : musicA;
        float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, crossfadeSeconds);
        float target = cur.clip != null ? musicVolume * TrimOf(currentMusic) : 0f;
        cur.volume = Mathf.MoveTowards(cur.volume, target, step * Mathf.Max(0.05f, musicVolume));
        old.volume = Mathf.MoveTowards(old.volume, 0f, step * Mathf.Max(0.05f, musicVolume));
        if (old.volume <= 0f && old.isPlaying) old.Stop();
    }

    // ---------- SFX
    // minGap stops machine-gun stacking (e.g. 6 bow shots a second); pitch gets a little random variation.
    public void Play(string name, float volume = 1f, float minGap = 0f, float pitch = 1f)
    {
        float now = Time.unscaledTime;
        if (minGap > 0f && lastPlayed.TryGetValue(name, out float t) && now - t < minGap) return;
        lastPlayed[name] = now;
        AudioClip c = Clip(name);
        if (c == null) return;
        AudioSource v = sfxPool[nextVoice];
        nextVoice = (nextVoice + 1) % sfxPool.Length;
        v.Stop();
        v.clip = c;
        v.pitch = pitch * Random.Range(0.94f, 1.06f);
        v.volume = volume * sfxVolume * TrimOf(name);
        v.Play();
    }

    static float TrimOf(string name) => name != null && Trim.TryGetValue(name, out float v) ? v : 1f;

    AudioClip Clip(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (!clips.TryGetValue(name, out AudioClip c))
        {
            c = Resources.Load<AudioClip>("Audio/" + name);
            if (c == null) Debug.LogWarning("GrudgeAudio: missing Resources/Audio/" + name);
            clips[name] = c;
        }
        return c;
    }
}
