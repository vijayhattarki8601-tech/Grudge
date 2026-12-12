using UnityEngine;

// GRUDGE - Runs straight at the player and deals contact damage.
public class EnemyChaser : Enemy
{
    public float speed = 4.5f;
    public int contactDamage = 10;
    public float contactRange = 1.1f;
    public float contactCooldown = 0.8f;

    float nextHitTime;

    void Update()
    {
        if (!CanAct) return;

        Vector3 to = FlatDirTo(player.position);
        Vector3 dir = to.normalized + Separation(1.6f) * 1.2f;
        dir.y = 0f;

        if (dir.sqrMagnitude > 0.001f)
            transform.position += dir.normalized * speed * Time.deltaTime;
        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(to);

        ClampToArena();

        if (to.magnitude < contactRange && Time.time >= nextHitTime)
        {
            nextHitTime = Time.time + contactCooldown;
            if (playerHealth != null) playerHealth.TakeDamage(contactDamage);
            PlayAttackAnim();
        }
    }
}
