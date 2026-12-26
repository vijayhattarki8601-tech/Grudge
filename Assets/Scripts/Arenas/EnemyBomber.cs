using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Arena 2's ranged enemy: a rooted plant that never moves.
// It leans back (the warning), then spits a bomb in an arc at where the player IS. A circle shows
// where it will land. The bomb leaves a puddle that hurts while you stand in it.
// Like every normal enemy it never predicts: only the Nemesis does that.
// Damage matches the Gunner: 10 for the bomb, 5 for a touch.
public class EnemyBomber : Enemy
{
    [Tooltip("The landing circle that explodes (Assets/Prefab/DangerZone).")]
    public DangerZone dangerZonePrefab;

    [Header("Throwing")]
    [Tooltip("Seconds between bombs.")]
    public float throwInterval = 2.5f;
    [Tooltip("How long it leans back before each throw: the warning.")]
    public float leanTime = 0.5f;
    [Tooltip("Seconds the bomb is in the air: the time to leave the circle.")]
    public float flightTime = 1.2f;
    public float arcHeight = 3.5f;

    [Header("Bomb")]
    public int bombDamage = 10;
    public float blastRadius = 1.5f;
    public Color circleColor = new Color(1f, 0.62f, 0.11f, 0.42f);

    [Header("Puddle")]
    [Tooltip("Seconds the puddle stays. 0 = no puddle.")]
    public float puddleTime = 2f;
    public float puddleRadius = 1.4f;
    [Tooltip("Damage each second while the player stands in it. Overlapping puddles don't add up.")]
    public int puddleDamagePerSecond = 5;

    [Header("Touching it")]
    public int contactDamage = 5;
    public float contactRange = 1.2f;
    public float contactCooldown = 0.8f;

    [Header("Look")]
    public float bodyHeight = 1.7f;
    public float turnSpeed = 240f;
    [Tooltip("Metres between Bombers when a wave spawns.")]
    public float spawnSpacing = 6f;

    public override float SpawnSpacing => spawnSpacing;

    readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
    Transform stem, head, jaw;
    float throwTimer, sinceThrow = 99f, nextContactTime, swayOffset;

    protected override void Awake()
    {
        base.Awake();
        EnemyBody.Build(transform, "BomberPlant", bodyHeight, parts);
        parts.TryGetValue("stem", out stem);
        parts.TryGetValue("head", out head);
        parts.TryGetValue("jaw", out jaw);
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
        if (!CanAct) { Pose(0f); return; }

        Vector3 to = FlatDirTo(player.position);
        Face(to, turnSpeed);

        throwTimer -= Time.deltaTime;
        if (throwTimer <= 0f)
        {
            throwTimer = throwInterval;
            Throw();
        }
        Pose(Mathf.Clamp01(1f - throwTimer / Mathf.Max(0.05f, leanTime)));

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

    // lean: 0 = resting, 1 = fully back with the mouth open. After a throw it whips forward and settles.
    void Pose(float lean)
    {
        float whip = Mathf.Clamp01(1f - sinceThrow / 0.35f);
        float sway = Mathf.Sin(Time.time * 2f + swayOffset) * 3f;
        lean = Mathf.SmoothStep(0f, 1f, lean);
        if (stem) stem.localRotation = Quaternion.Euler(-28f * lean + 30f * whip, 0f, sway);
        if (head) head.localRotation = Quaternion.Euler(-22f * lean + 18f * whip, 0f, sway * 0.5f);
        if (jaw) jaw.localRotation = Quaternion.Euler(28f * Mathf.Max(lean, whip), 0f, 0f);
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

        Vector3 mouth = transform.position + transform.forward * 0.5f;
        mouth.y = bodyHeight * 0.7f;
        SporeBomb.Launch(mouth, target, flightTime, arcHeight, puddleTime, puddleRadius, puddleDamagePerSecond);
    }
}
