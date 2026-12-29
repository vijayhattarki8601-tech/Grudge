using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Arena 2's melee enemy: an acrobat who rolls at you like a ball.
//  1. Creep:   walks slowly toward the player for 1 to 2 seconds (random, so a group doesn't roll together).
//  2. Warning: stops, crouches, glows red and shakes.
//  3. Roll:    tucks in and rolls fast in a straight line at where the player was. He can't turn.
//  4. Hop:     flips back to his feet while he slows down, then creeps again. That is the moment to hit him.
// The turn of the body always follows the distance travelled, and a roll is a whole number of turns, so he never
// spins in one place.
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
    [Tooltip("Roll Speed x Roll Time = how far he goes, landing included.")]
    public float rollTime = 0.7f;
    [Tooltip("How long he takes to slow down and land on his feet.")]
    public float hopTime = 0.45f;
    public float hopHeight = 0.35f;

    [Header("Damage")]
    public int rollDamage = 10;
    public int contactDamage = 10;
    public float contactRange = 1.1f;
    public float contactCooldown = 0.8f;

    [Header("Look")]
    public float bodyHeight = 1.7f;
    [Tooltip("How big the rolling body is, in metres. Sets how fast it spins.")]
    public float tuckedSize = 1.2f;
    [Tooltip("How fast he turns toward the player while creeping (degrees per second).")]
    public float turnSpeed = 480f;
    public Color warningGlow = new Color(1f, 0.12f, 0.08f);

    readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
    Transform body, pivot, model, torso, head, armL, armR, foreL, foreR, legL, legR, shinL, shinR;
    Renderer[] renderers;
    State state;
    float timer, nextHitTime, lastDamagedTime = -9f, walkPhase;
    float tuck, hop, walk, standingCentre;     // tuck: 0 = standing, 1 = rolled up
    Vector3 modelHome;
    float reach, speed, rollSeconds, travelled;     // this roll: metres in all, metres per second, seconds before the landing, metres so far
    int turns;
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
        if (torso)
        {
            model = torso.parent;
            model.SetParent(pivot, true);
            modelHome = model.localPosition;
        }
        health.OnDamaged += _ => lastDamagedTime = Time.time;
    }

    protected override void Start()
    {
        base.Start();
        Enter(State.Creep);
        if (player != null) Face(FlatDirTo(player.position), 360f);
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
                Face(to, turnSpeed * Time.deltaTime);
                walkPhase += Time.deltaTime * 9f;
                if (timer <= 0f) Enter(State.Warning);
                break;

            case State.Warning:
                Face(to, turnSpeed * Time.deltaTime);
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
                if (timer > 0f) { Travel(speed * (rollSeconds - timer)); break; }
                float late = timer;
                Enter(State.Hop);
                timer += late;       // carry the rest of this frame over, so there is no hitch
                goto case State.Hop;

            case State.Hop:
                // Slows down evenly from full speed to a stop
                float t = 1f - Mathf.Clamp01(timer / Landing), left = 1f - t;
                Travel(speed * (rollSeconds + Landing / 3f * (1f - left * left * left)));
                hop = 4f * hopHeight * t * left;
                if (timer <= 0f) Enter(State.Creep);
                break;
        }

        ClampToArena();
        Animate();
        TryHit();
    }

    float Landing => Mathf.Max(0.05f, hopTime);

    // Works out the whole roll before it starts: it ends at the wall at the latest, on his feet.
    void PlanRoll()
    {
        reach = Mathf.Max(0.1f, Mathf.Min(rollSpeed * rollTime, DistanceToWall(rollDir)));
        rollSeconds = Mathf.Max(0.2f, reach / Mathf.Max(0.1f, rollSpeed) - Landing / 3f);
        speed = reach / (rollSeconds + Landing / 3f);
        turns = Mathf.Max(1, Mathf.RoundToInt(reach / (Mathf.PI * Mathf.Max(0.1f, tuckedSize))));
        travelled = 0f;
    }

    void Travel(float metres)
    {
        transform.position += rollDir * (metres - travelled);
        travelled = metres;
    }

    float DistanceToWall(Vector3 dir)
    {
        Vector3 p = transform.position;
        float x = Mathf.Abs(dir.x) < 0.001f ? 999f : ((dir.x > 0f ? boundX : -boundX) - p.x) / dir.x;
        float z = Mathf.Abs(dir.z) < 0.001f ? 999f : ((dir.z > 0f ? boundZ : -boundZ) - p.z) / dir.z;
        return Mathf.Max(0f, Mathf.Min(x, z));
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
        if (state == State.Hop) hop = travelled = 0f;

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
                PlanRoll();
                timer = rollSeconds;
                rollHit = false;
                Face(rollDir, 360f);
                if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_dash", 0.6f, 0.05f, 0.8f);
                break;
            case State.Hop:
                timer = Landing;
                break;
        }
    }

    // ---------------- Animation
    const float CentreHeight = 0.4f;                             // the middle of the standing body, as a part of its height
    const float TuckedCentreHeight = 0.351f, TuckedCentreForward = 0.301f;     // the middle of the rolled-up body
    const float TuckTime = 0.12f;                                // seconds to go from standing to a ball

    void Animate()
    {
        if (state == State.Hop)
            tuck = 1f - Mathf.SmoothStep(0f, 1f, (1f - Mathf.Clamp01(timer / Landing)) * 1.15f);       // unfolds during the landing
        else
            tuck = Mathf.MoveTowards(tuck, state == State.Roll ? 1f : state == State.Warning ? 0.5f : 0f, Time.deltaTime / TuckTime);

        float spin = state == State.Roll || state == State.Hop ? 360f * turns * travelled / reach : 0f;
        pivot.localPosition = new Vector3(0f, Mathf.Lerp(standingCentre, tuckedSize * 0.5f, tuck) + hop, 0f);
        pivot.localRotation = Quaternion.Euler(spin, 0f, 0f);

        // Rolled up, his middle is further forward. Move it onto the joint, or the roll wobbles and jerks.
        if (model)
            model.localPosition = modelHome - new Vector3(0f, bodyHeight * TuckedCentreHeight - standingCentre, bodyHeight * TuckedCentreForward) * (tuck * tuck);

        // Sneaking walk: knees bend as each leg comes forward
        walk = Mathf.MoveTowards(walk, state == State.Creep ? 1f : 0f, Time.deltaTime / 0.15f);
        float swing = Mathf.Sin(walkPhase) * 28f * walk;
        float bendL = Mathf.Max(0f, Mathf.Cos(walkPhase)) * 35f * walk, bendR = Mathf.Max(0f, -Mathf.Cos(walkPhase)) * 35f * walk;

        Bend(torso, 14f, 75f);
        Bend(head, -8f, 90f);
        Bend(legL, -swing, -132f);
        Bend(legR, swing, -132f);
        Bend(shinL, bendL, 125f);
        Bend(shinR, bendR, 125f);
        Bend(armL, -15f + swing, -70f);
        Bend(armR, -15f - swing, -70f);
        Bend(foreL, -55f, -50f);
        Bend(foreR, -55f, -50f);
    }

    void Bend(Transform part, float standing, float tucked)
    {
        if (part) part.localRotation = Quaternion.Euler(Mathf.Lerp(standing, tucked, tuck), 0f, 0f);
    }

    void Face(Vector3 d, float maxDegrees)
    {
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), maxDegrees);
    }
}
