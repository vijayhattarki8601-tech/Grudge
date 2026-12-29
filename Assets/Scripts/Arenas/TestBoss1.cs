using System.Collections;
using UnityEngine;

// GRUDGE - Arena 2's Nemesis (placeholder name "Test Boss 1"): the master of the Bomber and the Roller.
// It reads the player exactly like the first Nemesis (same traits, learned from your habits), but:
//  - Every attack:     puffs up its cheeks, then spits a fan of slow round bombs at where the model thinks you'll BE.
//  - Every 3rd attack: crouches and glows red, then rolls at you. After the roll it rests: the moment to hit back.
//  - Closer:           rolls after every 2nd attack, and after the rest it spits a ring of bombs in all directions.
//  - Dash Punisher:    one faster bomb at the spot where your dash lands.
//  - Corner Flusher:   bombs from above, same as the first Nemesis.
public class TestBoss1 : Nemesis
{
    enum Move { Fight, Crouch, Roll, Rest }

    [Header("Spitting bombs (their speed is Bullet Speed, the cheek puff is Telegraph Time)")]
    public int fanBalls = 3;
    [Tooltip("Degrees between two bombs in the fan. Bigger = more room to dodge between them.")]
    public float fanSpacing = 20f;
    [Tooltip("Extra bombs in the fan below half HP.")]
    public int enragedExtraBalls = 2;
    [Tooltip("Closer: bombs in the ring it spits when the rest after a roll is over.")]
    public int ringBalls = 10;
    [Tooltip("Height the bombs fly at. The player is about 2 m tall.")]
    public float ballHeight = 1f;

    [Header("Roll (touching it does Contact Damage)")]
    [Tooltip("Rolls after every Nth attack. 0 = never.")]
    public int rollEvery = 3;
    [Tooltip("The same, if it learned Closer.")]
    public int closerRollEvery = 2;
    [Tooltip("Seconds it crouches and glows red first: the warning.")]
    public float crouchTime = 0.8f;
    [Tooltip("The last part of the crouch, when its direction is locked.")]
    public float aimLockTime = 0.25f;
    public float rollSpeed = 12f;
    [Tooltip("Roll Speed x Roll Time = how far it goes, landing included.")]
    public float rollTime = 0.9f;
    public float landingTime = 0.6f;
    public float hopHeight = 0.5f;
    [Tooltip("Seconds it rests after a roll. It never spits before this is over: the player's chance.")]
    public float restTime = 1f;

    [Header("Look")]
    public float bodyHeight = 3.2f;
    [Tooltip("How big the rolling body is, in metres.")]
    public float tuckedSize = 2.2f;
    public Color warningGlow = new Color(1f, 0.12f, 0.08f);

    static readonly Vector2 TuckedCentre = new Vector2(0.233f, 0.197f);     // measured on the TestBoss1 model
    const float SnapTime = 0.3f;          // the head stays forward this long after a spit
    const float RingPuffTime = 0.45f;     // the cheek puff at the end of the rest, before the ring
    const float RollAfterSpit = 0.35f;    // seconds between the spit and the crouch

    RollingBody body;
    RollMove roll;
    Transform jaw, cheekL, cheekR, lipBall;
    Move move;
    bool planned;
    int attacks;
    float timer, rollAt, puffStart, puffTime, sinceSpit = 99f, lastDamagedTime = -9f, puff, snap, tired;
    Vector3 rollDir, normalScale;

    protected override bool HasPlannedAttack => planned;
    protected override bool UsesCharge => false;                                   // it rolls instead
    protected override bool IsCharging => base.IsCharging || move != Move.Fight || rollAt > 0f;

    bool Enraged => Health.HP < Health.maxHP * 0.5f;

    protected override void Awake()
    {
        base.Awake();
        normalScale = transform.localScale;
        body = new RollingBody(transform, "TestBoss1", bodyHeight, tuckedSize, TuckedCentre);
        body.Parts.TryGetValue("jaw", out jaw);
        body.Parts.TryGetValue("cheekL", out cheekL);
        body.Parts.TryGetValue("cheekR", out cheekR);
        body.Parts.TryGetValue("lipBall", out lipBall);
        health.OnDamaged += _ => lastDamagedTime = Time.time;
        Animate(0f);
    }

    protected override void Update()
    {
        if (!CanAct) return;
        float dt = Time.deltaTime, shake = 0f;
        timer -= dt;
        sinceSpit += dt;

        switch (move)
        {
            case Move.Fight:
                base.Update();
                if (rollAt > 0f && Time.time >= rollAt) Enter(Move.Crouch);
                break;

            case Move.Crouch:
                if (timer > aimLockTime) AimRoll();
                Turn(rollDir, 540f * dt);
                shake = Mathf.Sin(timer * 60f) * 3f;
                float pulse = 0.6f + 0.4f * Mathf.Sin(timer * 26f);
                if (Time.time - lastDamagedTime > 0.07f) EnemyBody.Glow(body.Renderers, warningGlow * pulse);   // let the white hit flash show
                TryContact(FlatDirTo(player.position).magnitude);
                if (timer <= 0f) Enter(Move.Roll);
                break;

            case Move.Roll:
                transform.position += roll.Step(dt);
                ClampToArena();
                TryContact(FlatDirTo(player.position).magnitude);
                if (roll.Done) Enter(Move.Rest);
                break;

            case Move.Rest:
                Turn(FlatDirTo(player.position), 180f * dt);
                TryContact(FlatDirTo(player.position).magnitude);
                if (Has(NemesisTrait.Closer) && !planned && timer <= RingPuffTime) StartPuff(timer);
                if (timer <= 0f) Enter(Move.Fight);
                break;
        }
        Animate(dt, shake);
    }

    void Enter(Move next)
    {
        if (move == Move.Crouch) EnemyBody.ClearGlow(body.Renderers);
        move = next;
        switch (next)
        {
            case Move.Crouch:
                rollAt = 0f;
                CancelPendingSlam();
                transform.localScale = normalScale;     // in case it was already swelling for the next spit
                timer = crouchTime;
                AimRoll();
                break;
            case Move.Roll:
                Turn(rollDir, 360f);
                roll = new RollMove(transform.position, rollDir, rollSpeed, rollTime, landingTime, tuckedSize, boundX, boundZ);
                if (GrudgeAudio.I != null) GrudgeAudio.I.Play("sfx_dash", 0.9f, 0.05f, 0.6f);
                break;
            case Move.Rest:
                roll = null;
                timer = restTime;
                CameraShake.Add(0.3f);
                break;
            case Move.Fight:
                if (Has(NemesisTrait.Closer)) RingSlam(Enraged);
                break;
        }
    }

    // It rolls at where the model thinks you'll be when it gets there.
    void AimRoll()
    {
        Vector3 d = FlatDirTo(Guess(rollSpeed));
        rollDir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
    }

    void Turn(Vector3 d, float maxDegrees)
    {
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), maxDegrees);
    }

    // Where the player will be when something at this speed gets there.
    Vector3 Guess(float speed)
    {
        PlayProfile p = PlayProfile.I;
        return p == null ? player.position : p.PredictPosition(FlatDirTo(player.position).magnitude / Mathf.Max(1f, speed));
    }

    // ---------------- Spitting
    // Cheeks filling up: lock the direction it faces, so the player can see the shot coming.
    protected override void PlanSlam(float secondsToSlam, bool enraged)
    {
        StartPuff(secondsToSlam);
        Vector3 d = FlatDirTo(Guess(bulletSpeed));
        slamFacing = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
    }

    void StartPuff(float seconds)
    {
        planned = true;
        puffStart = Time.time;
        puffTime = Mathf.Max(0.05f, seconds);
    }

    protected override void CancelPendingSlam() { planned = false; }

    protected override void Slam()
    {
        Vector3 facing = slamFacing.sqrMagnitude > 0.01f ? slamFacing : transform.forward;
        planned = false;
        slamFacing = Vector3.zero;
        lastSlamTime = Time.time;
        attacks++;

        int n = Mathf.Max(1, fanBalls + (Enraged ? enragedExtraBalls : 0));
        for (int i = 0; i < n; i++)
            Spit(Quaternion.Euler(0f, (i - (n - 1) * 0.5f) * fanSpacing, 0f) * facing, bulletSpeed);

        int every = Has(NemesisTrait.Closer) ? closerRollEvery : rollEvery;
        if (every > 0 && attacks % every == 0) rollAt = Time.time + RollAfterSpit;
    }

    void Spit(Vector3 dir, float speed)
    {
        sinceSpit = 0f;
        if (bulletPrefab == null) return;
        dir.y = 0f;
        dir.Normalize();
        Vector3 from = transform.position + dir * 1.2f;
        from.y = ballHeight;
        Bullet b = Instantiate(bulletPrefab, from, Quaternion.LookRotation(dir));
        if (lipBall && b.TryGetComponent(out SpitBall look)) look.StartAbove(lipBall.position.y - ballHeight);
        b.Init(speed, bulletDamage, false);
    }

    // Closer: a ring of bombs once it has rested after a roll
    protected override void RingSlam(bool enraged)
    {
        planned = false;
        lastSlamTime = Time.time;
        int n = Mathf.Max(4, ringBalls);
        float offset = Random.Range(0f, 360f / n);
        for (int i = 0; i < n; i++)
            Spit(Quaternion.Euler(0f, offset + i * 360f / n, 0f) * Vector3.forward, bulletSpeed * 0.8f);
    }

    // Dash Punisher: one faster bomb at the spot where the dash lands
    protected override IEnumerator Punish(Vector3 dir)
    {
        Vector3 landing = player.position + dir * pc.dashSpeed * pc.dashDuration;
        landing.x = Mathf.Clamp(landing.x, -14.3f, 14.3f);
        landing.z = Mathf.Clamp(landing.z, -9.3f, 9.3f);

        float speed = bulletSpeed * punishBulletSpeedMult;
        float wait = pc.dashDuration + 0.05f - FlatDirTo(landing).magnitude / Mathf.Max(1f, speed);
        if (wait > 0f) yield return new WaitForSeconds(wait);
        if (!CanAct || TooCloseToSlam()) yield break;
        Vector3 d = FlatDirTo(landing);
        if (d.sqrMagnitude < 0.01f) yield break;
        Spit(d, speed);
    }

    // ---------------- Animation
    void Animate(float dt, float shake = 0f)
    {
        // Three poses, blended: cheeks full (head back), just spat (head thrown forward), resting (bent over)
        float full = planned ? Mathf.SmoothStep(0f, 1f, (Time.time - puffStart) / puffTime) : 0f;
        puff = planned ? full : Mathf.MoveTowards(puff, 0f, dt / 0.08f);
        snap = Mathf.MoveTowards(snap, sinceSpit < SnapTime ? 1f : 0f, dt / (sinceSpit < SnapTime ? 0.06f : 0.25f));
        tired = Mathf.MoveTowards(tired, move == Move.Rest && !planned ? 1f : 0f, dt / 0.2f);
        float breath = Mathf.Sin(Time.time * 7f) * 4f * tired;

        body.torso = 6f - 16f * puff + 18f * snap + 32f * tired + breath;
        body.head = -4f - 24f * puff + 12f * snap + 10f * tired - breath;
        body.arms = -12f + 45f * puff + 20f * snap - 30f * tired;
        body.forearms = -45f - 15f * puff + 15f * tired;
        body.knees = 45f * tired + 20f * puff;

        float cheeks = Mathf.Lerp(0.3f, 1.35f, puff);
        if (cheekL) cheekL.localScale = Vector3.one * cheeks;
        if (cheekR) cheekR.localScale = Vector3.one * cheeks;
        if (jaw) jaw.localRotation = Quaternion.Euler(8f * puff + 34f * snap, 0f, 0f);
        if (lipBall) lipBall.localScale = Vector3.one * 0.8f * Mathf.Clamp01(puff * 1.6f - 0.6f);     // the bomb shows between its lips

        body.Animate(dt, move == Move.Crouch ? 0.5f : 0f, roll, hopHeight, shake);
    }
}
