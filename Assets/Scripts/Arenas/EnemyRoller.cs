using UnityEngine;

// GRUDGE - Arena 2's melee enemy: an acrobat who rolls at you like a ball.
//  1. Creep:   walks slowly toward the player for 1 to 2 seconds (random, so a group doesn't roll together).
//  2. Warning: stops, crouches, glows red and shakes.
//  3. Roll:    tucks in and rolls fast in a straight line at where the player was. He can't turn.
//  4. Hop:     flips back to his feet while he slows down, then creeps again. That is the moment to hit him.
// RollMove plans the roll and RollingBody animates him.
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

    static readonly Vector2 TuckedCentre = new Vector2(0.351f, 0.301f);     // measured on the JungleRoller model

    RollingBody body;
    RollMove roll;
    State state;
    float timer, nextHitTime, lastDamagedTime = -9f;
    bool rollHit;
    Vector3 rollDir;

    protected override void Awake()
    {
        base.Awake();
        body = new RollingBody(transform, "JungleRoller", bodyHeight, tuckedSize, TuckedCentre);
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
        float shake = 0f;

        switch (state)
        {
            case State.Creep:
                Vector3 dir = to.normalized + Separation(1.6f) * 1.2f;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f) transform.position += dir.normalized * creepSpeed * Time.deltaTime;
                Face(to, turnSpeed * Time.deltaTime);
                if (timer <= 0f) Enter(State.Warning);
                break;

            case State.Warning:
                Face(to, turnSpeed * Time.deltaTime);
                float pulse = 0.55f + 0.45f * Mathf.Sin(timer * 40f);
                if (Time.time - lastDamagedTime > 0.07f) EnemyBody.Glow(body.Renderers, warningGlow * pulse);   // let the white hit flash show
                shake = Mathf.Sin(timer * 70f) * 5f;
                if (timer <= 0f)
                {
                    rollDir = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
                    Enter(State.Roll);
                }
                break;

            case State.Roll:
            case State.Hop:
                transform.position += roll.Step(Time.deltaTime);
                if (roll.Done) Enter(State.Creep);
                else if (state == State.Roll && roll.IsLanding) Enter(State.Hop);
                break;
        }

        ClampToArena();
        body.Animate(Time.deltaTime, state == State.Warning ? 0.5f : 0f, roll, hopHeight, shake);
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
        if (state == State.Warning) EnemyBody.ClearGlow(body.Renderers);

        state = s;
        switch (s)
        {
            case State.Creep:
                roll = null;
                timer = Random.Range(creepTimeMin, Mathf.Max(creepTimeMin, creepTimeMax));
                break;
            case State.Warning:
                timer = warningTime;
                break;
            case State.Roll:
                roll = new RollMove(transform.position, rollDir, rollSpeed, rollTime, hopTime, tuckedSize, boundX, boundZ);
                rollHit = false;
                Face(rollDir, 360f);
                if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_dash", 0.6f, 0.05f, 0.8f);
                break;
        }
    }

    void Face(Vector3 d, float maxDegrees)
    {
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), maxDegrees);
    }
}
