using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum NemesisTrait { Predictor, CornerFlusher, Closer, Sniper, DashPunisher }

// GRUDGE - The boss that is built from how you play.
//  Predictor (always):  fires bursts at where the model thinks you'll BE, and briefly
//                       shows a violet "ghost" mark at that predicted spot.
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

    [Header("Corner Flusher")]
    public float bombInterval = 4.5f;

    [Header("Dash Punisher")]
    public float punishCooldown = 1.2f;
    public float punishBulletSpeedMult = 1.6f;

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
    PlayerController pc;
    float nextPunishTime;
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
    }

    void OnDestroy()
    {
        if (pc != null) pc.OnDash -= OnPlayerDash;
    }

    // --- Dash Punisher: fire at where the dash will LAND, timed to arrive just after the dash ends
    void OnPlayerDash(Vector3 dir)
    {
        if (!Has(NemesisTrait.DashPunisher) || !CanAct || Time.time < nextPunishTime || bulletPrefab == null) return;
        nextPunishTime = Time.time + punishCooldown;
        StartCoroutine(Punish(dir));
    }

    IEnumerator Punish(Vector3 dir)
    {
        Vector3 landing = player.position + dir * pc.dashSpeed * pc.dashDuration;
        landing.x = Mathf.Clamp(landing.x, -14.3f, 14.3f);
        landing.z = Mathf.Clamp(landing.z, -9.3f, 9.3f);
        SpawnGhost(landing);

        Vector3 origin = new Vector3(transform.position.x, 1f, transform.position.z);
        float speed = bulletSpeed * punishBulletSpeedMult;
        float travel = Vector3.Distance(origin, landing) / speed;
        float wait = Mathf.Max(0f, pc.dashDuration + 0.05f - travel);
        if (wait > 0f) yield return new WaitForSeconds(wait);
        if (!CanAct) yield break;

        Vector3 d = landing - origin;
        d.y = 0f;
        if (d.sqrMagnitude < 0.01f) yield break;
        d.Normalize();
        Bullet b = Instantiate(bulletPrefab, origin + d * 1.2f, Quaternion.LookRotation(d));
        b.Init(speed, bulletDamage, false);
    }

    void Update()
    {
        if (!CanAct) return;

        bool enraged = health.HP < health.maxHP * 0.5f;
        float rate = enraged ? 1.35f : 1f;

        Vector3 to = FlatDirTo(player.position);
        float dist = to.magnitude;
        Vector3 toN = dist > 0.001f ? to / dist : transform.forward;

        // --- Charge in progress (Closer)
        if (charging)
        {
            transform.position += chargeDir * chargeSpeed * Time.deltaTime;
            chargeTime -= Time.deltaTime;
            if (chargeTime <= 0f) charging = false;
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

        if (Has(NemesisTrait.Closer))
        {
            chargeTimer -= Time.deltaTime * rate;
            if (chargeTimer <= 0f)
            {
                chargeTimer = chargeInterval;
                windingUp = true;
                windupTime = chargeWindup;
                return;
            }
        }

        // --- Movement: hold a preferred range, strafe when there
        float preferred = Has(NemesisTrait.Closer) ? 4f : Has(NemesisTrait.Sniper) ? 9.5f : 6.5f;
        Vector3 move;
        if (dist > preferred + 1f) move = toN;
        else if (dist < preferred - 1f) move = -toN;
        else move = Vector3.Cross(Vector3.up, toN) * strafeSign;
        transform.position += move * moveSpeed * Time.deltaTime;
        transform.rotation = Quaternion.LookRotation(toN);
        ClampToArena();
        TryContact(dist);

        // --- Predicted bursts (Predictor)
        fireTimer -= Time.deltaTime * rate;
        transform.localScale = fireTimer <= telegraphTime ? baseScale * 1.12f : baseScale;
        if (fireTimer <= 0f)
        {
            fireTimer = fireInterval;
            if (Random.value < 0.35f) strafeSign = -strafeSign;
            StartCoroutine(Burst());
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

    void TryContact(float dist)
    {
        if (dist < 1.7f && Time.time >= nextContactTime)
        {
            nextContactTime = Time.time + 1f;
            if (playerHealth != null) playerHealth.TakeDamage(contactDamage);
        }
    }

    IEnumerator Burst()
    {
        for (int i = 0; i < burstCount; i++)
        {
            if (!CanAct || bulletPrefab == null) yield break;

            Vector3 origin = new Vector3(transform.position.x, 1f, transform.position.z);
            float travel = Vector3.Distance(origin, player.position) / bulletSpeed;
            Vector3 target = PlayProfile.I != null ? PlayProfile.I.PredictPosition(travel) : player.position;

            Vector3 dir = target - origin;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();

            Bullet b = Instantiate(bulletPrefab, origin + dir * 1.2f, Quaternion.LookRotation(dir));
            b.Init(bulletSpeed, bulletDamage, false);

            if (showPredictionGhost && i == 0) SpawnGhost(target);
            yield return new WaitForSeconds(burstGap);
        }
    }

    void DropBombs()
    {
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

    // A small violet mark where the Nemesis predicted you would be: makes the "it read me" moment visible.
    void SpawnGhost(Vector3 pos)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(g.GetComponent<Collider>());
        g.name = "PredictionGhost";
        g.transform.position = new Vector3(pos.x, 0.04f, pos.z);
        g.transform.localScale = new Vector3(0.9f, 0.01f, 0.9f);
        Renderer r = g.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.material.color = new Color32(0xE0, 0x70, 0xFF, 0xFF);   // #E070FF
        Destroy(g, 0.6f);
    }
}
