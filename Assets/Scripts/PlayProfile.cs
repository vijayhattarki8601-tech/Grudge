using UnityEngine;

// GRUDGE - The "brain" that studies the player.
//
// Every 0.2 s it records which way the player is moving (9 options: idle + 8 directions)
// and learns a small n-gram model: "after moving A then B, what does this player do next?"
// The Nemesis uses that model to aim where you are ABOUT to be.
//
// It also keeps simple, explainable stats for the dossier: dash direction bias,
// favourite corner, average distance from enemies, time standing still.
public class PlayProfile : MonoBehaviour
{
    public static PlayProfile I { get; private set; }

    [Header("Sampling")]
    public float sampleInterval = 0.2f;

    [Header("Corner detection (arena is 30 x 20)")]
    public float cornerX = 9f;
    public float cornerZ = 5f;

    public static readonly string[] CornerNames = { "top-left", "top-right", "bottom-left", "bottom-right" };
    public static readonly string[] DashNames = { "left", "right", "up", "down" };

    // ---- Movement model: 0 = idle, 1..8 = compass directions (1 = right, counter-clockwise)
    const int Dirs = 9;
    readonly int[,,] trigram = new int[Dirs, Dirs, Dirs];
    readonly int[,] bigram = new int[Dirs, Dirs];
    int prev2, prev1;

    // ---- Stats
    public float TrackedTime { get; private set; }
    float idleTime;
    readonly float[] cornerTime = new float[4];   // top-left, top-right, bottom-left, bottom-right
    readonly int[] dashCounts = new int[4];       // left, right, up, down
    float rangeSum;
    int rangeSamples;
    int steps, stepsPredicted;                    // every sample
    int turns, turnsPredicted;                    // only samples where the player changed direction

    PlayerController pc;
    Transform player;
    float timer;

    void Awake() { I = this; }
    void OnDestroy() { if (I == this) I = null; }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            pc = p.GetComponent<PlayerController>();
        }
        if (pc != null) pc.OnDash += RecordDash;
    }

    void Update()
    {
        if (pc == null || GameManager.IsOver) return;
        timer += Time.deltaTime;
        while (timer >= sampleInterval)
        {
            timer -= sampleInterval;
            Sample();
        }
    }

    void Sample()
    {
        int dir = Quantize(pc.MoveInput);

        // 1. Score the model BEFORE it learns from this sample (honest accuracy)
        int guess = PredictNext(prev2, prev1, -1);
        if (guess >= 0)
        {
            steps++;
            if (guess == dir) stepsPredicted++;
        }
        if (dir != prev1)
        {
            // The player turned. Did the model guess WHICH way?
            int turnGuess = PredictNext(prev2, prev1, prev1);
            if (turnGuess >= 0)
            {
                turns++;
                if (turnGuess == dir) turnsPredicted++;
            }
        }

        // 2. Learn
        trigram[prev2, prev1, dir]++;
        bigram[prev1, dir]++;
        prev2 = prev1;
        prev1 = dir;

        // 3. Stats
        float dt = sampleInterval;
        TrackedTime += dt;
        if (dir == 0) idleTime += dt;

        Vector3 pos = player.position;
        if (Mathf.Abs(pos.x) > cornerX && Mathf.Abs(pos.z) > cornerZ)
            cornerTime[CornerIndex(pos)] += dt;

        float nearest = float.MaxValue;
        foreach (Enemy e in Enemy.All)
        {
            if (e == null) continue;
            Vector3 d = e.transform.position - pos;
            d.y = 0f;
            nearest = Mathf.Min(nearest, d.magnitude);
        }
        if (nearest < 40f)
        {
            rangeSum += nearest;
            rangeSamples++;
        }
    }

    void RecordDash(Vector3 d)
    {
        if (GameManager.IsOver) return;
        if (Mathf.Abs(d.x) >= Mathf.Abs(d.z)) dashCounts[d.x < 0f ? 0 : 1]++;
        else dashCounts[d.z > 0f ? 2 : 3]++;
    }

    // Most likely next direction after (a, b). 'exclude' lets us ask "if you turn, which way?".
    // Falls back to a shorter context when there isn't enough data yet. Returns -1 if unknown.
    int PredictNext(int a, int b, int exclude)
    {
        int best = -1, bestCount = 0, total = 0;
        for (int c = 0; c < Dirs; c++)
        {
            if (c == exclude) continue;
            int n = trigram[a, b, c];
            total += n;
            if (n > bestCount) { bestCount = n; best = c; }
        }
        if (total >= 2) return best;

        best = -1; bestCount = 0; total = 0;
        for (int c = 0; c < Dirs; c++)
        {
            if (c == exclude) continue;
            int n = bigram[b, c];
            total += n;
            if (n > bestCount) { bestCount = n; best = c; }
        }
        return total >= 2 ? best : -1;
    }

    // Where will the player be in 'secondsAhead'? Rolls the model forward step by step.
    public Vector3 PredictPosition(float secondsAhead)
    {
        if (player == null) return Vector3.zero;

        Vector3 pos = player.position;
        int a = prev2, b = prev1;
        int current = Quantize(pc.MoveInput);
        if (current != b) { a = b; b = current; }

        float t = 0f;
        while (t < secondsAhead)
        {
            float step = Mathf.Min(sampleInterval, secondsAhead - t);
            int next = PredictNext(a, b, -1);
            if (next < 0) next = b;   // no data yet: assume you keep doing what you're doing
            pos += DirToVec(next) * pc.moveSpeed * step;
            a = b;
            b = next;
            t += step;
        }

        pos.x = Mathf.Clamp(pos.x, -14.3f, 14.3f);
        pos.z = Mathf.Clamp(pos.z, -9.3f, 9.3f);
        return pos;
    }

    // The model's SECOND guess: same roll-forward, but the first step skips the most likely
    // direction. The Nemesis fires one bullet here so a player who dodges "the other way" can still be caught.
    public Vector3 PredictPositionAlt(float secondsAhead)
    {
        if (player == null) return Vector3.zero;

        Vector3 pos = player.position;
        int a = prev2, b = prev1;
        int current = Quantize(pc.MoveInput);
        if (current != b) { a = b; b = current; }

        int top = PredictNext(a, b, -1);
        if (top < 0) top = b;
        float t = 0f;
        bool first = true;
        while (t < secondsAhead)
        {
            float step = Mathf.Min(sampleInterval, secondsAhead - t);
            int next = first ? PredictNext(a, b, top) : PredictNext(a, b, -1);
            if (next < 0) next = b;
            first = false;
            pos += DirToVec(next) * pc.moveSpeed * step;
            a = b;
            b = next;
            t += step;
        }

        pos.x = Mathf.Clamp(pos.x, -14.3f, 14.3f);
        pos.z = Mathf.Clamp(pos.z, -9.3f, 9.3f);
        return pos;
    }

    // ---- Readable stats for the Nemesis and the dossier
    public float StepPredictability => steps > 0 ? stepsPredicted / (float)steps : 0f;
    public float TurnPredictability => turns > 0 ? turnsPredicted / (float)turns : 0f;
    public int TurnsObserved => turns;
    public float IdleShare => TrackedTime > 0f ? idleTime / TrackedTime : 0f;
    public float AvgRange => rangeSamples > 0 ? rangeSum / rangeSamples : 6f;

    public float CornerShare
    {
        get
        {
            float s = 0f;
            foreach (float c in cornerTime) s += c;
            return TrackedTime > 0f ? s / TrackedTime : 0f;
        }
    }

    public int FavoriteCorner
    {
        get
        {
            int best = 0;
            for (int i = 1; i < 4; i++) if (cornerTime[i] > cornerTime[best]) best = i;
            return best;
        }
    }

    public float FavoriteCornerShare => TrackedTime > 0f ? cornerTime[FavoriteCorner] / TrackedTime : 0f;

    public int TotalDashes => dashCounts[0] + dashCounts[1] + dashCounts[2] + dashCounts[3];

    public int FavoriteDashDir
    {
        get
        {
            int best = 0;
            for (int i = 1; i < 4; i++) if (dashCounts[i] > dashCounts[best]) best = i;
            return best;
        }
    }

    public float FavoriteDashShare => TotalDashes > 0 ? dashCounts[FavoriteDashDir] / (float)TotalDashes : 0f;

    public Vector3 CornerCenter(int i) => new Vector3(i % 2 == 0 ? -12f : 12f, 0f, i < 2 ? 7.5f : -7.5f);

    // ---- Helpers
    static int CornerIndex(Vector3 p)
    {
        if (p.z > 0f) return p.x < 0f ? 0 : 1;
        return p.x < 0f ? 2 : 3;
    }

    public static int Quantize(Vector3 v)
    {
        if (v.sqrMagnitude < 0.04f) return 0;
        float ang = Mathf.Atan2(v.z, v.x) * Mathf.Rad2Deg;
        if (ang < 0f) ang += 360f;
        return Mathf.RoundToInt(ang / 45f) % 8 + 1;
    }

    public static Vector3 DirToVec(int d)
    {
        if (d <= 0) return Vector3.zero;
        float a = (d - 1) * 45f * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }
}
