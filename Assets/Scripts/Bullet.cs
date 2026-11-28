using UnityEngine;

// GRUDGE - Simple projectile used by both the player and enemies.
// Needs: a trigger collider and a kinematic Rigidbody on the prefab.
[RequireComponent(typeof(Rigidbody))]
public class Bullet : MonoBehaviour
{
    public float lifetime = 2f;

    float speed;
    int damage;
    bool fromPlayer;

    public void Init(float speed, int damage, bool fromPlayer)
    {
        this.speed = speed;
        this.damage = damage;
        this.fromPlayer = fromPlayer;
        Destroy(gameObject, lifetime);
    }

    void Update()
    {
        transform.position += transform.forward * speed * Time.deltaTime;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Wall"))
        {
            Destroy(gameObject);
            return;
        }

        Health h = other.GetComponentInParent<Health>();
        if (h == null) return;
        if (h.isPlayer == fromPlayer) return;   // no friendly fire

        h.TakeDamage(damage);
        Destroy(gameObject);
    }
}
