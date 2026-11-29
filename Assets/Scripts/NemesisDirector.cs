using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// GRUDGE - When the waves are cleared, reads the PlayProfile, chooses the Nemesis's
// traits from the player's habits, shows the DANGER warning, then spawns it.
public class NemesisDirector : MonoBehaviour
{
    public enum Phase { Waves, Incoming, Fight, Defeated }

    public static NemesisDirector I { get; private set; }

    public Nemesis nemesisPrefab;
    public Vector3 spawnPoint = new Vector3(0f, 1.8f, 6f);
    public float dangerDuration = 4f;

    [Header("Trait thresholds")]
    [Tooltip("Share of the run spent in corners that triggers Corner Flusher.")]
    public float cornerShareThreshold = 0.12f;
    [Tooltip("Average distance from enemies (m) above which you count as a kiter, so the Nemesis becomes a Closer.")]
    public float kiteRange = 6.5f;

    public Phase CurrentPhase { get; private set; } = Phase.Waves;
    public float IncomingTimer { get; private set; }
    public Nemesis Current { get; private set; }
    public readonly List<NemesisTrait> Traits = new List<NemesisTrait>();
    public readonly List<string> TraitReasons = new List<string>();

    void Awake() { I = this; }
    void OnDestroy() { if (I == this) I = null; }

    void Start()
    {
        WaveSpawner spawner = FindFirstObjectByType<WaveSpawner>();
        if (spawner != null) spawner.OnAllWavesCleared += () => StartCoroutine(Summon());
    }

    IEnumerator Summon()
    {
        ChooseTraits();
        CurrentPhase = Phase.Incoming;
        IncomingTimer = dangerDuration;

        GameObject marker = CreateMarker(spawnPoint);
        while (IncomingTimer > 0f)
        {
            if (GameManager.IsOver) { Destroy(marker); yield break; }
            IncomingTimer -= Time.deltaTime;
            yield return null;
        }
        Destroy(marker);

        Current = Instantiate(nemesisPrefab, spawnPoint, Quaternion.identity);
        Current.Setup(Traits, NemesisSave.Data.rank, NemesisSave.Data.hardened);
        Current.Health.OnDeath += () =>
        {
            CurrentPhase = Phase.Defeated;
            if (GameManager.I != null) GameManager.I.Win();
        };
        CurrentPhase = Phase.Fight;
    }

    void ChooseTraits()
    {
        Traits.Clear();
        TraitReasons.Clear();
        PlayProfile p = PlayProfile.I;

        // Predictor: always. It's the Nemesis's signature.
        Traits.Add(NemesisTrait.Predictor);
        TraitReasons.Add(p != null
            ? "It studied " + p.TurnsObserved + " of your direction changes"
            : "It studied how you move");

        // Corner Flusher: only if you camped corners
        if (p != null && p.CornerShare >= cornerShareThreshold)
        {
            Traits.Add(NemesisTrait.CornerFlusher);
            TraitReasons.Add("You hid in the " + PlayProfile.CornerNames[p.FavoriteCorner] + " corner " + Pct(p.FavoriteCornerShare) + " of the time");
        }

        // Learned overnight (saved between sessions)
        if (NemesisSave.HasTrait("DashPunisher"))
        {
            Traits.Add(NemesisTrait.DashPunisher);
            TraitReasons.Add("Learned overnight: you dash a lot, so it fires where you'll land");
        }

        // Range counter: always one of the two
        float range = p != null ? p.AvgRange : 6f;
        if (range >= kiteRange)
        {
            Traits.Add(NemesisTrait.Closer);
            TraitReasons.Add("You kept your distance (avg " + range.ToString("0.0") + " m), so it will charge you");
        }
        else
        {
            Traits.Add(NemesisTrait.Sniper);
            TraitReasons.Add("You fought up close (avg " + range.ToString("0.0") + " m), so it will keep away and snipe");
        }
    }

    public static string TraitName(NemesisTrait t)
    {
        switch (t)
        {
            case NemesisTrait.Predictor: return "PREDICTOR";
            case NemesisTrait.CornerFlusher: return "CORNER FLUSHER";
            case NemesisTrait.Closer: return "CLOSER";
            case NemesisTrait.Sniper: return "SNIPER";
            case NemesisTrait.DashPunisher: return "DASH PUNISHER";
        }
        return t.ToString().ToUpper();
    }

    public static string Pct(float x) => Mathf.RoundToInt(x * 100f) + "%";

    GameObject CreateMarker(Vector3 pos)
    {
        GameObject m = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(m.GetComponent<Collider>());
        m.name = "NemesisSpawnMarker";
        m.transform.position = new Vector3(pos.x, 0.03f, pos.z);
        m.transform.localScale = new Vector3(3f, 0.01f, 3f);
        Renderer r = m.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.material.color = new Color32(0xB0, 0x4D, 0xFF, 0xFF);   // #B04DFF
        return m;
    }
}
