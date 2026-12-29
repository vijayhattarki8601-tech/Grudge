using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum NemesisTrait { Predictor, CornerFlusher, Closer, Sniper, DashPunisher }

// GRUDGE - The boss that is built from how you play.
//  Predictor (always):  fires bursts at where the model thinks you'll BE, and briefly
//                       shows a cherry red "ghost" mark at that predicted spot.
//  Corner Flusher:      bombs your favourite corner and your predicted position.
//  Closer:              if you kept your distance, it winds up and charges you.
//  Sniper:              if you fought up close, it keeps away and fires faster.
//  Dash Punisher:       learned OVERNIGHT if you dash a lot. When you dash, it fires
//                       at the spot where your dash will land.
public class Nemesis : Enemy
{
    public Bullet bulletPrefab;
    public DangerZone dangerZonePrefab;

    [Header("Base attack")]
    public float moveSpeed = 3.2f;
    public float fireInterval = 1.5f;
    public float telegraphTime = 0.45f;
    public int burstCount = 3;
    public float burstGap = 0.12f;
    public float bulletSpeed = 13f;
    public int bulletDamage = 12;
    public int contactDamage = 20;
    public bool showPredictionGhost = true;

    [Header("Threat (playtest fix: the Nemesis barely landed hits)")]
    [Tooltip("Burst covers 3 spots: the model's best guess, its second guess, and where you are now.")]
    public bool bracketShots = true;
    [Tooltip("For every second you go without getting hit, it fires this much faster.")]
    public float pressurePerSecond = 0.06f;
    [Tooltip("Cap on that speed-up (1.6 = 60% faster). Resets the moment you take damage.")]
    public float maxPressure = 1.6f;
    [Tooltip("Extra fire rate per rank above 1 (0.08 = 8% faster per rank).")]
    public float fireRatePerRank = 0.08f;

    [Header("Gada slam (replaces the bullet bursts)")]
    [Tooltip("How far each floor crack runs (m). Stops at the walls.")]
    public float crackLength = 12f;
    [Tooltip("How fast the crack races across the floor (m/s).")]
    public float crackSpeed = 20f;
    public int crackDamage = 15;
    [Tooltip("Half the width of the crack that can hit you (m).")]
    public float crackHalfWidth = 0.7f;
    [Tooltip("How far in front of Duryodhana the gada hits the floor (m).")]
    public float slamReach = 2f;
    [Tooltip("Below half HP, each crack splits in two at its end.")]
    public bool forkWhenEnraged = true;
    [Tooltip("Closer: when the charge ends, cracks burst out all around him.")]
    public int ringCracks = 6;
    public float ringLength = 4.5f;

    [Header("Slam Warning Laser (the line where the crack will run)")]
    [Tooltip("Tick to show the warning laser and the predicted-spot circle before each slam. Off = the slam comes with no warning.")]
    public bool showSlamWarning = false;
    public GadaCrack.LaserStyle slamLaser = new GadaCrack.LaserStyle();
    [Tooltip("Centre colour of the mark where the Nemesis predicts you'll be.")]
    public Color ghostColor = new Color32(0x9B, 0x11, 0x1E, 0xFF);      // #9B111E
    [Tooltip("Edge colour of that mark.")]
    public Color ghostEdgeColor = new Color32(0xD2, 0x04, 0x2D, 0xFF);  // #D2042D

    [Header("Corner Flusher")]
    public float bombInterval = 4.5f;

    [Header("Dash Punisher")]
    public float punishCooldown = 1.2f;
    public float punishBulletSpeedMult = 1.6f;
    [Tooltip("No dash crack this many seconds before or after a normal slam, so two cracks never go off together.")]
    public float punishSlamGap = 0.6f;

    [Header("Rank scaling")]
    public float hpPerRank = 0.12f;      // +12% health per rank above 1
    public float hardenedBonus = 0.25f;  // +25% health if it trained overnight

    [Header("Closer")]
    public float chargeInterval = 4f;
    public float chargeWindup = 0.6f;
    public float chargeSpeed = 18f;
    public float chargeDuration = 0.45f;

    readonly List<NemesisTrait> traits = new List<NemesisTrait>();
    public IReadOnlyList<NemesisTrait> Traits => traits;
    public bool Has(NemesisTrait t) => traits.Contains(t);
    public Health Health => health;

    float fireTimer, bombTimer, chargeTimer;
    float strafeSign = 1f;
    bool windingUp, charging;
    float windupTime, chargeTime, nextContactTime;
    Vector3 chargeDir, baseScale;
    protected PlayerController pc;
    float nextPunishTime;
    float lastPlayerHitTime;
    protected float lastSlamTime = -99f;
    readonly List<GadaCrack> pendingCracks = new List<GadaCrack>();
    protected Vector3 slamFacing;   // where the boss looks while winding up an attack
    // True once the next attack is planned (its direction is locked in). Bosses with their own attack override this.
    protected virtual bool HasPlannedAttack => pendingCracks.Count > 0;
    public float Pressure => Mathf.Min(maxPressure, 1f + pressurePerSecond * (Time.time - lastPlayerHitTime));
    public int Rank { get; private set; } = 1;

    public void Setup(List<NemesisTrait> chosen, int rank, bool hardened)
    {
        traits.Clear();
        traits.AddRange(chosen);
        Rank = Mathf.Max(1, rank);
        if (Has(NemesisTrait.Sniper))
        {
            fireInterval *= 0.75f;
            bulletSpeed *= 1.2f;
        }

        float mult = 1f + hpPerRank * (Rank - 1);
        if (hardened) mult *= 1f + hardenedBonus;
        health.SetMax(Mathf.RoundToInt(health.maxHP * mult));
    }

    protected override void Start()
    {
        base.Start();
        baseScale = transform.localScale;
        fireTimer = 1.5f;
        bombTimer = 2.5f;
        chargeTimer = 3f;
        if (player != null) pc = player.GetComponent<PlayerController>();
        if (pc != null) pc.OnDash += OnPlayerDash;
        lastPlayerHitTime = Time.time;
        if (playerHealth != null) playerHealth.OnDamaged += OnPlayerDamaged;
    }

    protected virtual void OnDestroy()
    {
        CancelPendingSlam();
        if (pc != null) pc.OnDash -= OnPlayerDash;
        if (playerHealth != null) playerHealth.OnDamaged -= OnPlayerDamaged;
    }

    void OnPlayerDamaged(int amount) { lastPlayerHitTime = Time.time; }

    // --- Dash Punisher: fire at where the dash will LAND, timed to arrive just after the dash ends
    void OnPlayerDash(Vector3 dir)
    {
        if (!Has(NemesisTrait.DashPunisher) || !CanAct || Time.time < nextPunishTime) return;
        if (TooCloseToSlam()) return;
        nextPunishTime = Time.time + punishCooldown;
        StartCoroutine(Punish(dir));
    }

    protected virtual IEnumerator Punish(Vector3 dir)
    {
        Vector3 landing = player.position + dir * pc.dashSpeed * pc.dashDuration;
        landing.x = Mathf.Clamp(landing.x, -14.3f, 14.3f);
        landing.z = Mathf.Clamp(landing.z, -9.3f, 9.3f);
        SpawnGhost(landing);

        Vector3 facing = FlatDirTo(landing);
        if (facing.sqrMagnitude < 0.01f) yield break;
        facing.Normalize();
        Vector3 origin = SlamOrigin(facing);
        float speed = crackSpeed * punishBulletSpeedMult;
        float travel = Vector3.Distance(origin, landing) / speed;
        float wait = Mathf.Max(0f, pc.dashDuration + 0.05f - travel);
        if (wait > 0f) yield return new WaitForSeconds(wait);
        if (!CanAct || TooCloseToSlam()) yield break;

        Vector3 d = landing - origin;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) yield break;
        GadaCrack.Create(origin, d, d.magnitude + 2f, speed, crackDamage, crackHalfWidth, this, false, false).Release();
        PlayAttackAnim();
        GadaCrack.OnSlam?.Invoke();
    }

    protected virtual bool IsCharging => windingUp || charging;
    // Bosses with their own way to close in turn the Closer charge off.
    protected virtual bool UsesCharge => true;

    // True if a normal slam just happened, or the gada is already raised for the next one
    protected bool TooCloseToSlam()
    {
        if (Time.time - lastSlamTime < punishSlamGap) return true;
        if (IsCharging || HasPlannedAttack) return true;
        return false;
    }

    protected virtual void Update()
    {
        if (!CanAct) return;

        bool enraged = health.HP < health.maxHP * 0.5f;
        float rate = enraged ? 1.35f : 1f;
        float fireRate = rate * Pressure * (1f + fireRatePerRank * (Rank - 1));

        Vector3 to = FlatDirTo(player.position);
        float dist = to.magnitude;
        Vector3 toN = dist > 0.001f ? to / dist : transform.forward;

        // --- Charge in progress (Closer)
        if (charging)
        {
            transform.position += chargeDir * chargeSpeed * Time.deltaTime;
            chargeTime -= Time.deltaTime;
            if (chargeTime <= 0f)
            {
                charging = false;
                RingSlam(enraged);
            }
            ClampToArena();
            TryContact(dist);
            return;
        }

        // --- Winding up a charge: swell, then rush at where you'll be
        if (windingUp)
        {
            windupTime -= Time.deltaTime;
            transform.localScale = baseScale * 1.25f;
            transform.rotation = Quaternion.LookRotation(toN);
            if (windupTime <= 0f)
            {
                windingUp = false;
                transform.localScale = baseScale;
                Vector3 target = PlayProfile.I != null ? PlayProfile.I.PredictPosition(0.35f) : player.position;
                Vector3 d = target - transform.position;
                d.y = 0f;
                chargeDir = d.sqrMagnitude > 0.01f ? d.normalized : toN;
                charging = true;
                chargeTime = chargeDuration;
            }
            return;
        }

        if (UsesCharge && Has(NemesisTrait.Closer))
        {
            chargeTimer -= Time.deltaTime * rate;
            if (chargeTimer <= 0f)
            {
                chargeTimer = chargeInterval;
                CancelPendingSlam();
                transform.localScale = baseScale;
                windingUp = true;
                windupTime = chargeWindup;
                return;
            }
        }

        bool slamWindup = fireTimer <= telegraphTime;

        // --- Movement: hold a preferred range, strafe when there (stands still while raising the gada)
        float preferred = Has(NemesisTrait.Closer) ? 4f : Has(NemesisTrait.Sniper) ? 9.5f : 6.5f;
        Vector3 move;
        if (dist > preferred + 1f) move = toN;
        else if (dist < preferred - 1f) move = -toN;
        else move = Vector3.Cross(Vector3.up, toN) * strafeSign;
        if (!slamWindup)
        {
            transform.position += move * moveSpeed * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(toN);
        }
        else if (slamFacing.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(slamFacing);
        ClampToArena();
        TryContact(dist);

        // --- Gada slam (Predictor): raise the gada, show where the cracks will run, then slam
        fireTimer -= Time.deltaTime * fireRate;
        bool raising = fireTimer <= telegraphTime;
        transform.localScale = raising ? baseScale * 1.12f : baseScale;
        if (raising && !HasPlannedAttack) PlanSlam(Mathf.Max(0f, fireTimer) / Mathf.Max(0.01f, fireRate), enraged);
        if (fireTimer <= 0f)
        {
            fireTimer = fireInterval;
            if (Random.value < 0.35f) strafeSign = -strafeSign;
            Slam();
        }

        // --- Bombs (Corner Flusher)
        if (Has(NemesisTrait.CornerFlusher))
        {
            bombTimer -= Time.deltaTime * rate;
            if (bombTimer <= 0f)
            {
                bombTimer = bombInterval;
                DropBombs();
            }
        }
    }

    protected void TryContact(float dist)
    {
        if (dist < 1.7f && Time.time >= nextContactTime)
        {
            nextContactTime = Time.time + 1f;
            if (playerHealth != null) playerHealth.TakeDamage(contactDamage);
        }
    }

    Vector3 SlamOrigin(Vector3 facing)
    {
        Vector3 o = transform.position + facing * slamReach;
        o.y = 0f;
        return o;
    }

    // Decide where the cracks will run and show the warning lines. One line per burstCount:
    // the model's best guess, its second guess, and where you are now (bracketShots).
    protected virtual void PlanSlam(float secondsToSlam, bool enraged)
    {
        CancelPendingSlam();
        PlayProfile p = PlayProfile.I;
        Vector3 toPlayer = FlatDirTo(player.position);
        slamFacing = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward;
        Vector3 origin = SlamOrigin(slamFacing);

        int lines = Mathf.Clamp(burstCount, 1, 5);
        GadaCrack.Style = slamLaser;
        var used = new List<Vector3>();
        for (int i = 0; i < lines; i++)
        {
            float travel = secondsToSlam + Vector3.Distance(origin, player.position) / Mathf.Max(1f, crackSpeed);
            Vector3 target;
            if (p == null) target = player.position;
            else if (!bracketShots) target = p.PredictPosition(travel);
            else
            {
                int slot = i % 3;
                target = slot == 0 ? p.PredictPosition(travel) : slot == 1 ? p.PredictPositionAlt(travel) : player.position;
            }
            Vector3 d = target - origin;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = slamFacing;
            d.Normalize();
            // Keep the lines apart so three cracks never stack into one
            foreach (Vector3 u in used)
                if (Vector3.Angle(u, d) < 9f) d = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * 14f, 0f) * d;
            used.Add(d);

            GadaCrack crack = GadaCrack.Create(origin, d, crackLength, crackSpeed, crackDamage, crackHalfWidth, this, showSlamWarning, enraged && forkWhenEnraged);
            crack.SetSlamIn(secondsToSlam);
            pendingCracks.Add(crack);
            if (showSlamWarning && showPredictionGhost && i == 0) SpawnGhost(target);
        }
    }

    protected virtual void Slam()
    {
        if (pendingCracks.Count == 0) PlanSlam(0f, health.HP < health.maxHP * 0.5f);
        foreach (GadaCrack c in pendingCracks) if (c != null) c.Release();
        pendingCracks.Clear();
        slamFacing = Vector3.zero;
        lastSlamTime = Time.time;
        PlayAttackAnim();
        CameraShake.Add(0.45f);
        GadaCrack.OnSlam?.Invoke();
    }

    protected virtual void CancelPendingSlam()
    {
        foreach (GadaCrack c in pendingCracks) if (c != null) c.Cancel();
        pendingCracks.Clear();
    }

    // Closer: the charge ends with the gada hitting the floor, cracks bursting out all around
    protected virtual void RingSlam(bool enraged)
    {
        int n = Mathf.Max(3, ringCracks);
        float offset = Random.Range(0f, 360f / n);
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Quaternion.Euler(0f, offset + i * 360f / n, 0f) * Vector3.forward;
            GadaCrack.Create(transform.position, d, ringLength, crackSpeed, crackDamage, crackHalfWidth, this, false, false).Release();
        }
        lastSlamTime = Time.time;
        PlayAttackAnim();
        CameraShake.Add(0.6f);
        GadaCrack.OnSlam?.Invoke();
    }

    void DropBombs()
    {
        PlayAttackAnim();
        if (dangerZonePrefab == null) return;
        PlayProfile p = PlayProfile.I;

        // 1. Where it thinks you'll be in a second
        Vector3 predicted = p != null ? p.PredictPosition(1.1f) : player.position;
        SpawnZone(predicted, 2.2f);

        // 2. Your favourite hiding corner
        if (p != null) SpawnZone(p.CornerCenter(p.FavoriteCorner), 3.2f);
    }

    void SpawnZone(Vector3 pos, float radius)
    {
        pos.y = 0.03f;
        DangerZone z = Instantiate(dangerZonePrefab, pos, Quaternion.identity);
        z.Init(radius);
    }

    // A small cherry red mark where the Nemesis predicted you would be: makes the "it read me" moment visible.
    // Two flat discs: a brighter red rim under a deep red centre.
    void SpawnGhost(Vector3 pos)
    {
        GameObject g = GhostDisc(new Vector3(pos.x, 0.04f, pos.z), 0.9f, ghostEdgeColor);
        g.name = "PredictionGhost";
        GameObject inner = GhostDisc(new Vector3(pos.x, 0.05f, pos.z), 0.72f, ghostColor);
        inner.transform.SetParent(g.transform, true);
        Destroy(g, 0.6f);
    }

    static GameObject GhostDisc(Vector3 at, float size, Color c)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(g.GetComponent<Collider>());
        g.transform.position = at;
        g.transform.localScale = new Vector3(size, 0.01f, size);
        Renderer r = g.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.material.color = c;
        return g;
    }
}
