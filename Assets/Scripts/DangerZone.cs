using UnityEngine;

// GRUDGE - A pink warning circle on the floor that grows, then explodes.
// Used by the Nemesis's Corner Flusher trait. Prefab: flat cylinder, no collider,
// transparent pink material (M_DangerZone).
public class DangerZone : MonoBehaviour
{
    public float delay = 1.1f;     // warning time before it explodes
    public float radius = 2.2f;
    public int damage = 20;

    public static System.Action OnExploded;   // used for sound

    float t;
    bool exploded;
    Transform player;
    Health playerHealth;

    public void Init(float radius) { this.radius = radius; }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            playerHealth = p.GetComponent<Health>();
        }
        SetSize(0.3f);
    }

    void Update()
    {
        t += Time.deltaTime;
        if (!exploded)
        {
            SetSize(Mathf.Lerp(0.3f, 1f, t / delay));
            if (t >= delay) Explode();
        }
        else if (t >= 0.12f)
        {
            Destroy(gameObject);
        }
    }

    void Explode()
    {
        exploded = true;
        t = 0f;
        SetSize(1.15f);
        OnExploded?.Invoke();
        if (GameManager.IsOver || player == null || playerHealth == null) return;

        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude <= radius) playerHealth.TakeDamage(damage);
    }

    void SetSize(float k)
    {
        transform.localScale = new Vector3(radius * 2f * k, 0.02f, radius * 2f * k);
    }
}
