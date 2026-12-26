using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Arena 2's melee enemy: a beetle that turns into a ball.
//  1. Creep:   walks slowly toward the player for 1 to 2 seconds (random, so a group doesn't roll together).
//  2. Warning: stops, glows red and shakes.
//  3. Roll:    curls up and rolls fast in a straight line at where the player was. It can't turn.
//  4. Hop:     a small hop when it stops (or hits a wall), then it creeps again. That is the moment to hit it.
// Damage matches the Chaser: 10 for the roll (once per roll) and 10 for a touch.
public class EnemyRoller : Enemy
{
    enum State { Creep, Warning, Roll, Hop }

    [Header("Creep")]
    public float creepSpeed = 1.4f;
    public float creepTimeMin = 1f;
    public float creepTimeMax = 2f;

    [Header("Roll")]
    [Tooltip("Seconds it glows red before rolling.")]
    public float warningTime = 0.4f;
    [Tooltip("Metres per second. The player runs at 5.")]
    public float rollSpeed = 10f;
    public float rollTime = 0.7f;
    [Tooltip("The pause after a roll, while it hops.")]
    public float hopTime = 0.45f;
    public float hopHeight = 0.7f;

    [Header("Damage")]
    public int rollDamage = 10;
    public int contactDamage = 10;
    public float contactRange = 1.1f;
    public float contactCooldown = 0.8f;

    [Header("Look")]
    public float beetleHeight = 0.95f;
    public float ballSize = 1.1f;
    public Color warningGlow = new Color(1f, 0.12f, 0.08f);

    readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
    Transform beetle, ball, ballMesh, legL, legR;
    Renderer[] beetleRenderers;
    State state;
    float timer, nextHitTime, lastDamagedTime = -9f, walkPhase;
    bool rollHit;
    Vector3 rollDir;

    protected override void Awake()
    {
        base.Awake();
        beetle = EnemyBody.Build(transform, "RollerBeetle", beetleHeight, parts);
        parts.TryGetValue("legL", out legL);
        parts.TryGetValue("legR", out legR);
        beetleRenderers = beetle.GetComponentsInChildren<Renderer>();

        var ballParts = new Dictionary<string, Transform>();
        ball = EnemyBody.Build(transform, "RollerBall", ballSize, ballParts);
        ballParts.TryGetValue("ball", out ballMesh);
        // Only switch the renderers, so HitFlash (which collects them once) knows both shapes
        ShowBall(false);
        health.OnDamaged += _ => lastDamagedTime = Time.time;
    }

    protected override void Start()
    {
        base.Start();
        Enter(State.Creep);
        if (player != null) Face(FlatDirTo(player.position));
    }

    void Update()
    {
        if (!CanAct) return;
        Vector3 to = FlatDirTo(player.position);
        timer -= Time.deltaTime;

        switch (state)
        {
            case State.Creep:
                Vector3 dir = to.normalized + Separation(1.6f) * 1.2f;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f) transform.position += dir.normalized * creepSpeed * Time.deltaTime;
                Face(to);
                walkPhase += Time.deltaTime * 14f;
                SetLegs(Mathf.Sin(walkPhase) * 18f);
                if (timer <= 0f) Enter(State.Warning);
                break;

            case State.Warning:
                Face(to);
                float pulse = 0.55f + 0.45f * Mathf.Sin(timer * 40f);
                if (Time.time - lastDamagedTime > 0.07f) EnemyBody.Glow(beetleRenderers, warningGlow * pulse);   // let the white hit flash show
                beetle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(timer * 70f) * 5f);
                if (timer <= 0f)
                {
                    rollDir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
                    Enter(State.Roll);
                }
                break;

            case State.Roll:
                Vector3 before = transform.position;
                transform.position += rollDir * rollSpeed * Time.deltaTime;
                Vector3 wanted = transform.position;
                ClampToArena();
                if (ballMesh)
                    ballMesh.Rotate(Vector3.right, (transform.position - before).magnitude / Mathf.Max(0.1f, ballSize * 0.5f) * Mathf.Rad2Deg, Space.Self);
                bool hitWall = (wanted - transform.position).sqrMagnitude > 0.0001f;
                if (timer <= 0f || hitWall) Enter(State.Hop);
                break;

            case State.Hop:
                float t = 1f - Mathf.Clamp01(timer / Mathf.Max(0.05f, hopTime));
                SetHeight(4f * hopHeight * t * (1f - t));
                if (timer <= 0f) Enter(State.Creep);
                break;
        }

        ClampToArena();
        TryHit();
    }

    void TryHit()
    {
        if (playerHealth == null || FlatDirTo(player.position).magnitude >= contactRange) return;
        if (state == State.Roll)
        {
            if (rollHit || playerHealth.IsDead || playerHealth.IsHitInvulnerable) return;
            var pc = player.GetComponent<PlayerController>();
            if (pc != null && pc.IsInvulnerable) return;   // dashed through it
            rollHit = true;
            nextHitTime = Time.time + contactCooldown;
            playerHealth.TakeDamage(rollDamage);
        }
        else if (Time.time >= nextHitTime)
        {
            nextHitTime = Time.time + contactCooldown;
            playerHealth.TakeDamage(contactDamage);
        }
    }

    void Enter(State s)
    {
        if (state == State.Warning)
        {
            EnemyBody.ClearGlow(beetleRenderers);
            beetle.localRotation = Quaternion.identity;
        }
        if (state == State.Hop) SetHeight(0f);

        state = s;
        ShowBall(s == State.Roll);
        switch (s)
        {
            case State.Creep:
                timer = Random.Range(creepTimeMin, Mathf.Max(creepTimeMin, creepTimeMax));
                break;
            case State.Warning:
                timer = warningTime;
                SetLegs(0f);
                break;
            case State.Roll:
                timer = rollTime;
                rollHit = false;
                Face(rollDir);
                if (ballMesh) ballMesh.localRotation = Quaternion.identity;
                if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_dash", 0.6f, 0.05f, 0.8f);
                break;
            case State.Hop:
                timer = hopTime;
                break;
        }
    }

    void ShowBall(bool on)
    {
        foreach (Renderer r in beetle.GetComponentsInChildren<Renderer>()) r.enabled = !on;
        foreach (Renderer r in ball.GetComponentsInChildren<Renderer>()) r.enabled = on;
    }

    void SetLegs(float angle)
    {
        if (legL) legL.localRotation = Quaternion.Euler(0f, angle, 0f);
        if (legR) legR.localRotation = Quaternion.Euler(0f, angle, 0f);
    }

    void SetHeight(float y)
    {
        Vector3 p = transform.position;
        beetle.position = new Vector3(p.x, y, p.z);
    }

    void Face(Vector3 d)
    {
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }
}
