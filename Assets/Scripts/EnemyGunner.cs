using UnityEngine;

// GRUDGE - Keeps its distance, strafes, and fires at where the player IS.
// Touching it also hurts a little (lighter than a Chaser), so every enemy has a cost on contact.
// (It does NOT predict movement. That is the Nemesis's special power, so the
//  contrast teaches the player what "being read" feels like.)
public class EnemyGunner : Enemy
{
    public Bullet bulletPrefab;
    public float speed = 3f;
    public float preferredRange = 8f;
    public float fireInterval = 1.6f;
    public float telegraphTime = 0.35f;   // swells up just before firing
    public float bulletSpeed = 11f;
    public int damage = 10;

    [Header("Contact damage (playtest fix, 9 Dec)")]
    public int contactDamage = 5;
    public float contactRange = 1.2f;
    public float contactCooldown = 0.8f;

    float fireTimer;
    float nextContactTime;
    float strafeSign;
    Vector3 baseScale;

    protected override void Start()
    {
        base.Start();
        baseScale = transform.localScale;
        fireTimer = Random.Range(0.8f, fireInterval);
        strafeSign = Random.value < 0.5f ? -1f : 1f;
    }

    void Update()
    {
        if (!CanAct) return;

        Vector3 to = FlatDirTo(player.position);
        float dist = to.magnitude;
        Vector3 toN = dist > 0.001f ? to / dist : transform.forward;

        // Move: approach if far, back off if close, otherwise strafe sideways
        Vector3 move;
        if (dist > preferredRange + 1f) move = toN;
        else if (dist < preferredRange - 1f) move = -toN;
        else move = Vector3.Cross(Vector3.up, toN) * strafeSign;

        move += Separation(1.8f) * 1.2f;
        move.y = 0f;
        if (move.sqrMagnitude > 0.001f)
            transform.position += move.normalized * speed * Time.deltaTime;

        transform.rotation = Quaternion.LookRotation(toN);
        ClampToArena();

        // Contact damage: lighter than a Chaser's, because shooting is the Gunner's real attack
        if (dist < contactRange && Time.time >= nextContactTime)
        {
            nextContactTime = Time.time + contactCooldown;
            if (playerHealth != null) playerHealth.TakeDamage(contactDamage);
        }

        // Fire with a short telegraph (the gunner swells up)
        fireTimer -= Time.deltaTime;
        transform.localScale = fireTimer <= telegraphTime ? baseScale * 1.2f : baseScale;

        if (fireTimer <= 0f)
        {
            fireTimer = fireInterval;
            if (Random.value < 0.3f) strafeSign = -strafeSign;
            Fire(toN);
        }
    }

    void Fire(Vector3 dir)
    {
        if (bulletPrefab == null) return;
        Vector3 spawn = transform.position + dir * 0.9f;
        Bullet b = Instantiate(bulletPrefab, spawn, Quaternion.LookRotation(dir));
        b.Init(bulletSpeed, damage, false);
        PlayAttackAnim();
    }
}
