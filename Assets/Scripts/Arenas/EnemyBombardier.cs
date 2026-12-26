using UnityEngine;

// GRUDGE - Arena 2's ranged enemy. Keeps its distance and lobs fire pots at where the player IS.
// An amber circle shows where the pot will land, so keep moving. Like every normal enemy it
// never predicts: only the Nemesis does that.
public class EnemyBombardier : Enemy
{
    public DangerZone dangerZonePrefab;
    public float speed = 2.6f;
    public float preferredRange = 9f;
    public float throwInterval = 2.6f;
    public float telegraphTime = 0.4f;   // raises the pot over its head just before throwing

    [Header("Fire pot")]
    [Tooltip("Seconds in the air: the time the player has to leave the circle.")]
    public float flightTime = 1.1f;
    public float blastRadius = 1.7f;
    public int damage = 12;
    public float arcHeight = 3.5f;
    [Tooltip("Colour of the landing circle. Amber, so it is not mistaken for the Nemesis's pink bombs.")]
    public Color circleColor = new Color(1f, 0.62f, 0.11f, 0.42f);

    [Header("Contact damage")]
    public int contactDamage = 5;
    public float contactRange = 1.2f;
    public float contactCooldown = 0.8f;

    float throwTimer, nextContactTime, strafeSign;
    Vector3 baseScale;

    protected override void Start()
    {
        base.Start();
        baseScale = transform.localScale;
        throwTimer = Random.Range(1f, throwInterval);
        strafeSign = Random.value < 0.5f ? -1f : 1f;
    }

    void Update()
    {
        if (!CanAct) return;

        Vector3 to = FlatDirTo(player.position);
        float dist = to.magnitude;
        Vector3 toN = dist > 0.001f ? to / dist : transform.forward;

        // Approach if far, back off if close, otherwise strafe
        Vector3 move;
        if (dist > preferredRange + 1f) move = toN;
        else if (dist < preferredRange - 1f) move = -toN;
        else move = Vector3.Cross(Vector3.up, toN) * strafeSign;
        move += Separation(1.8f) * 1.2f;
        move.y = 0f;

        throwTimer -= Time.deltaTime;
        bool raising = throwTimer <= telegraphTime;
        if (!raising && move.sqrMagnitude > 0.001f)
            transform.position += move.normalized * speed * Time.deltaTime;
        transform.rotation = Quaternion.LookRotation(toN);
        transform.localScale = raising ? baseScale * 1.15f : baseScale;
        ClampToArena();

        if (dist < contactRange && Time.time >= nextContactTime)
        {
            nextContactTime = Time.time + contactCooldown;
            if (playerHealth != null) playerHealth.TakeDamage(contactDamage);
        }

        if (throwTimer <= 0f)
        {
            throwTimer = throwInterval;
            if (Random.value < 0.3f) strafeSign = -strafeSign;
            Throw();
        }
    }

    void Throw()
    {
        PlayAttackAnim();
        if (dangerZonePrefab == null) return;
        Vector3 target = new Vector3(player.position.x, 0.03f, player.position.z);

        DangerZone zone = Instantiate(dangerZonePrefab, target, Quaternion.identity);
        zone.Init(blastRadius);
        zone.delay = flightTime;
        zone.damage = damage;
        if (zone.TryGetComponent(out Renderer r)) r.material.color = circleColor;

        FirePot.Launch(transform.position + Vector3.up * 1.2f, target, flightTime, arcHeight);
    }
}
