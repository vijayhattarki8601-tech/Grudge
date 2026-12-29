using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Arena 2's ranged enemy: a big man with a sack of clay bombs who never leaves his spot.
// He swings his arm back (the warning), then throws a bomb in an arc at where the player IS. A circle
// shows where it will land. The bomb leaves burning oil that hurts while you stand in it.
// Like every normal enemy it never predicts: only the Nemesis does that.
// Damage matches the Gunner: 10 for the bomb, 5 for a touch.
public class EnemyBomber : Enemy
{
    [Tooltip("The landing circle that explodes (Assets/Prefab/DangerZone).")]
    public DangerZone dangerZonePrefab;

    [Header("Throwing")]
    [Tooltip("Seconds between bombs.")]
    public float throwInterval = 2.5f;
    [Tooltip("How long he swings his arm back before each throw: the warning.")]
    public float windUpTime = 0.5f;
    [Tooltip("Seconds the bomb is in the air: the time to leave the circle.")]
    public float flightTime = 1.2f;
    public float arcHeight = 3.5f;

    [Header("Bomb")]
    public int bombDamage = 10;
    public float blastRadius = 1.5f;
    public Color circleColor = new Color(1f, 0.62f, 0.11f, 0.42f);

    [Header("Burning oil")]
    [Tooltip("Seconds the oil burns. 0 = no oil.")]
    public float puddleTime = 2f;
    public float puddleRadius = 1.4f;
    [Tooltip("Damage each second while the player stands in it. Overlapping puddles don't add up.")]
    public int puddleDamagePerSecond = 5;

    [Header("Touching him")]
    public int contactDamage = 5;
    public float contactRange = 1.2f;
    public float contactCooldown = 0.8f;

    [Header("Look")]
    public float bodyHeight = 1.8f;
    public float turnSpeed = 240f;
    [Tooltip("Metres between Bombers when a wave spawns.")]
    public float spawnSpacing = 6f;

    public override float SpawnSpacing => spawnSpacing;

    readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
    Transform torso, head, armL, armR, foreL, foreR, legL, legR, bomb;
    Renderer[] bombRenderers = new Renderer[0];
    Pose pose = Rest;
    float throwTimer, sinceThrow = 99f, nextContactTime, swayOffset;
    bool bombShown = true;

    protected override void Awake()
    {
        base.Awake();
        EnemyBody.Build(transform, "JungleBomber", bodyHeight, parts);
        parts.TryGetValue("torso", out torso);
        parts.TryGetValue("head", out head);
        parts.TryGetValue("armL", out armL);
        parts.TryGetValue("armR", out armR);
        parts.TryGetValue("foreL", out foreL);
        parts.TryGetValue("foreR", out foreR);
        parts.TryGetValue("legL", out legL);
        parts.TryGetValue("legR", out legR);
        parts.TryGetValue("bomb", out bomb);
        if (bomb) bombRenderers = bomb.GetComponentsInChildren<Renderer>();
        swayOffset = Random.Range(0f, 10f);
    }

    protected override void Start()
    {
        base.Start();
        throwTimer = Random.Range(1f, Mathf.Max(1f, throwInterval));   // so a group doesn't throw together
        if (player != null) Face(FlatDirTo(player.position), 9999f);
    }

    void Update()
    {
        sinceThrow += Time.deltaTime;
        if (!CanAct) { Animate(0f); return; }

        Vector3 to = FlatDirTo(player.position);
        Face(to, turnSpeed);

        throwTimer -= Time.deltaTime;
        if (throwTimer <= 0f)
        {
            throwTimer = throwInterval;
            Throw();
        }
        Animate(Mathf.Clamp01(1f - throwTimer / Mathf.Max(0.05f, windUpTime)));

        if (to.magnitude < contactRange && Time.time >= nextContactTime)
        {
            nextContactTime = Time.time + contactCooldown;
            if (playerHealth != null) playerHealth.TakeDamage(contactDamage);
        }
    }

    void Face(Vector3 d, float degreesPerSecond)
    {
        if (d.sqrMagnitude < 0.01f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degreesPerSecond * Time.deltaTime);
    }

    // ---------------- Animation. Angles in degrees: negative = the limb swings forward and up.
    struct Pose
    {
        public float torso, twist, armR, foreR, armL, foreL, step;

        public static Pose Lerp(Pose a, Pose b, float t) => new Pose
        {
            torso = Mathf.Lerp(a.torso, b.torso, t), twist = Mathf.Lerp(a.twist, b.twist, t),
            armR = Mathf.Lerp(a.armR, b.armR, t), foreR = Mathf.Lerp(a.foreR, b.foreR, t),
            armL = Mathf.Lerp(a.armL, b.armL, t), foreL = Mathf.Lerp(a.foreL, b.foreL, t),
            step = Mathf.Lerp(a.step, b.step, t)
        };
    }

    // Bomb held in front of the belly / arm far back, other hand pointing at the player / arm swung through
    static readonly Pose Rest = new Pose { armR = -25f, foreR = -65f, armL = 8f, foreL = -40f, step = 6f };
    static readonly Pose Back = new Pose { torso = -14f, twist = 38f, armR = -200f, foreR = -35f, armL = -95f, foreL = 0f, step = 18f };
    static readonly Pose Through = new Pose { torso = 24f, twist = -28f, armR = -62f, foreR = -8f, armL = 25f, foreL = -45f, step = 24f };
    const float FollowThrough = 0.3f, NewBombAfter = 0.7f;      // seconds after a throw

    // windUp: 0 = resting, 1 = arm fully back
    void Animate(float windUp)
    {
        bool swinging = sinceThrow < FollowThrough;
        Pose target = swinging ? Through : Pose.Lerp(Rest, Back, Mathf.SmoothStep(0f, 1f, windUp));
        pose = Pose.Lerp(pose, target, 1f - Mathf.Exp(-(swinging ? 24f : 12f) * Time.deltaTime));

        float breathe = Mathf.Sin(Time.time * 2.2f + swayOffset) * 2f;
        if (torso) torso.localRotation = Quaternion.Euler(pose.torso + breathe * 0.5f, pose.twist, 0f);
        if (head) head.localRotation = Quaternion.Euler(-pose.torso * 0.6f, -pose.twist, 0f);     // eyes stay on the player
        if (armR) armR.localRotation = Quaternion.Euler(pose.armR + breathe, 0f, 0f);
        if (foreR) foreR.localRotation = Quaternion.Euler(pose.foreR, 0f, 0f);
        if (armL) armL.localRotation = Quaternion.Euler(pose.armL - breathe, 0f, 0f);
        if (foreL) foreL.localRotation = Quaternion.Euler(pose.foreL, 0f, 0f);
        if (legL) legL.localRotation = Quaternion.Euler(-pose.step, 0f, 0f);
        if (legR) legR.localRotation = Quaternion.Euler(pose.step, 0f, 0f);

        ShowBomb(windUp > 0f || sinceThrow > NewBombAfter);
    }

    void ShowBomb(bool on)
    {
        if (on == bombShown) return;
        bombShown = on;
        foreach (Renderer r in bombRenderers) r.enabled = on;
    }

    void Throw()
    {
        sinceThrow = 0f;
        if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_dash", 0.5f, 0.05f, 0.7f);
        Vector3 target = new Vector3(player.position.x, 0.03f, player.position.z);

        if (dangerZonePrefab != null)
        {
            DangerZone zone = Instantiate(dangerZonePrefab, target, Quaternion.identity);
            zone.Init(blastRadius);
            zone.delay = flightTime;
            zone.damage = bombDamage;
            if (zone.TryGetComponent(out Renderer r)) r.material.color = circleColor;
        }

        // The bomb leaves from the hand
        Vector3 hand = bombRenderers.Length > 0 ? bombRenderers[0].bounds.center : new Vector3(transform.position.x, bodyHeight, transform.position.z);
        ClayBomb.Launch(hand, target, flightTime, arcHeight, puddleTime, puddleRadius, puddleDamagePerSecond);
    }
}
