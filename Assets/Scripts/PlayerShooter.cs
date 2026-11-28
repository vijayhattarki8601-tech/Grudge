using UnityEngine;
using UnityEngine.InputSystem;

// GRUDGE - Hold left mouse button to fire toward the cursor.
// Fire rate, damage and projectile count are public so upgrades can change them later.
public class PlayerShooter : MonoBehaviour
{
    public Bullet bulletPrefab;
    public Transform muzzle;

    [Header("Stats (upgrades modify these)")]
    public float fireRate = 6f;        // shots per second
    public float bulletSpeed = 20f;
    public int damage = 10;
    public int projectiles = 1;        // bullets per shot
    public float spreadAngle = 10f;    // total fan half-angle when projectiles > 1

    public System.Action OnFire;

    float nextFireTime;

    void Update()
    {
        var mouse = Mouse.current;
        if (mouse == null) return;

        if (mouse.leftButton.isPressed && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + 1f / fireRate;
            Fire();
        }
    }

    void Fire()
    {
        for (int i = 0; i < projectiles; i++)
        {
            float angle = projectiles == 1
                ? 0f
                : Mathf.Lerp(-spreadAngle, spreadAngle, i / (float)(projectiles - 1));

            Quaternion rot = muzzle.rotation * Quaternion.Euler(0f, angle, 0f);
            Bullet b = Instantiate(bulletPrefab, muzzle.position, rot);
            b.Init(bulletSpeed, damage, true);
        }
        OnFire?.Invoke();
    }
}
