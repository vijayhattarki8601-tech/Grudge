using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Arena 2's melee enemy: an acrobat who rolls at you like a ball.
//  1. Creep:   walks slowly toward the player for 1 to 2 seconds (random, so a group doesn't roll together).
//  2. Warning: stops, crouches, glows red and shakes.
//  3. Roll:    tucks in and rolls fast in a straight line at where the player was. He can't turn.
//  4. Hop:     jumps out of the roll when he stops (or hits a wall), then creeps again. That is the moment to hit him.
// Damage matches the Chaser: 10 for the roll (once per roll) and 10 for a touch.
public class EnemyRoller : Enemy
{
    enum State { Creep, Warning, Roll, Hop }

    [Header("Creep")]
    public float creepSpeed = 1.4f;
    public float creepTimeMin = 1f;
    public float creepTimeMax = 2f;

    [Header("Roll")]
    [Tooltip("Seconds he glows red before rolling.")]
    public float warningTime = 0.4f;
    [Tooltip("Metres per second. The player runs at 5.")]
    public float rollSpeed = 10f;
    public float rollTime = 0.7f;
    [Tooltip("The pause after a roll, while he jumps out of it.")]
    public float hopTime = 0.45f;
    public float hopHeight = 0.7f;

    [Header("Damage")]
    public int rollDamage = 10;
    public int contactDamage = 10;
    public float contactRange = 1.1f;
    public float contactCooldown = 0.8f;

    [Header("Look")]
    public float bodyHeight = 1.7f;
    [Tooltip("How big the rolling body is, in metres. Sets how fast it spins.")]
    public float tuckedSize = 1.1f;
    public Color warningGlow = new Color(1f, 0.12f, 0.08f);

    readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
    Transform body, pivot, torso, head, armL, armR, foreL, foreR, legL, legR, shinL, shinR;
    Renderer[] renderers;
    State state;
    float timer, nextHitTime, lastDamagedTime = -9f, walkPhase;
    float tuck, spin, hop, standingCentre;     // tuck: 0 = standing, 1 = rolled up. spin: degrees of the somersault
    bool rollHit;
    Vector3 rollDir;

    protected override void Awake()
    {
        base.Awake();
        body = EnemyBody.Build(transform, "JungleRoller", bodyHeight, parts);
        parts.TryGetValue("torso", out torso);
        parts.TryGetValue("head", out head);
        parts.TryGetValue("armL", out armL);
        parts.TryGetValue("armR", out armR);
        parts.TryGetValue("foreL", out foreL);
        parts.TryGetValue("foreR", out foreR);
        parts.TryGetValue("legL", out legL);
        parts.TryGetValue("legR", out legR);
        parts.TryGetValue("shinL", out shinL);
        parts.TryGetValue("shinR", out shinR);
        renderers = body.GetComponentsInChildren<Renderer>();

        // A joint in the middle of the body, so the roll turns around it
        standingCentre = bodyHeight * CentreHeight;
        pivot = new GameObject("pivot").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = new Vector3(0f, standingCentre, 0f);
        if (torso) torso.parent.SetParent(pivot, true);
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
                walkPhase += Time.deltaTime * 9f;
                if (timer <= 0f) Enter(State.Warning);
                break;

            case State.Warning:
                Face(to);
                float pulse = 0.55f + 0.45f * Mathf.Sin(timer * 40f);
                if (Time.time - lastDamagedTime > 0.07f) EnemyBody.Glow(renderers, warningGlow * pulse);   // let the white hit flash show
                body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(timer * 70f) * 5f);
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
                spin += (transform.position - before).magnitude / Mathf.Max(0.1f, tuckedSize * 0.5f) * Mathf.Rad2Deg;
                bool hitWall = (wanted - transform.position).sqrMagnitude > 0.0001f;
                if (timer <= 0f || hitWall) Enter(State.Hop);
                break;

            case State.Hop:
                float t = 1f - Mathf.Clamp01(timer / Mathf.Max(0.05f, hopTime));
                hop = 4f * hopHeight * t * (1f - t);
                if (timer <= 0f) Enter(State.Creep);
                break;
        }

        ClampToArena();
        Animate();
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
            EnemyBody.ClearGlow(renderers);
            body.localRotation = Quaternion.identity;
        }
        if (state == State.Hop) hop = spin = 0f;

        state = s;
        switch (s)
        {
            case State.Creep:
                timer = Random.Range(creepTimeMin, Mathf.Max(creepTimeMin, creepTimeMax));
                break;
            case State.Warning:
                timer = warningTime;
                break;
            case State.Roll:
                timer = rollTime;
                rollHit = false;
                Face(rollDir);
                spin = 0f;
                if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_dash", 0.6f, 0.05f, 0.8f);
                break;
            case State.Hop:
                timer = hopTime;
                break;
        }
    }

    // ---------------- Animation
    const float CentreHeight = 0.4f;      // the middle of the body, as a part of its height
    const float TuckTime = 0.12f;         // seconds to go from standing to a ball

    void Animate()
    {
        float target = state == State.Roll ? 1f : state == State.Warning ? 0.5f : 0f;
        tuck = Mathf.MoveTowards(tuck, target, Time.deltaTime / TuckTime);
        if (state == State.Hop) spin = Mathf.MoveTowards(spin, Mathf.Ceil(spin / 360f) * 360f, 1000f * Time.deltaTime);   // land on his feet

        pivot.localPosition = new Vector3(0f, Mathf.Lerp(standingCentre, tuckedSize * 0.5f, tuck) + hop, 0f);
        pivot.localRotation = Quaternion.Euler(spin, 0f, 0f);

        // Sneaking walk: knees bend as each leg comes forward
        float walk = state == State.Creep ? 1f - tuck : 0f;
        float swing = Mathf.Sin(walkPhase) * 28f * walk;
        float bendL = Mathf.Max(0f, Mathf.Cos(walkPhase)) * 35f * walk, bendR = Mathf.Max(0f, -Mathf.Cos(walkPhase)) * 35f * walk;

        Bend(torso, 14f, 62f);
        Bend(head, -8f, 45f);
        Bend(legL, -swing, -132f);
        Bend(legR, swing, -132f);
        Bend(shinL, bendL, 135f);
        Bend(shinR, bendR, 135f);
        Bend(armL, -15f + swing, -70f);
        Bend(armR, -15f - swing, -70f);
        Bend(foreL, -55f, -50f);
        Bend(foreR, -55f, -50f);
    }

    void Bend(Transform part, float standing, float tucked)
    {
        if (part) part.localRotation = Quaternion.Euler(Mathf.Lerp(standing, tucked, tuck), 0f, 0f);
    }

    void Face(Vector3 d)
    {
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }
}
