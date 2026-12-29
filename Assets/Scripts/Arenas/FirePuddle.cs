using UnityEngine;

// GRUDGE - The burning oil a Bomber's bomb leaves on the floor. Hurts once a second while the player stands in it.
// All puddles share one timer, so standing where two overlap doesn't hurt twice as much.
// Opaque and shrinking instead of fading, which is safe in the web build.
public class FirePuddle : MonoBehaviour
{
    const float ModelRadius = 1f;      // the model is 1 m in radius
    const float SplashTime = 0.15f, DryTime = 0.3f;
    const float GraceTime = 0.6f;      // after the blast, time to step out before it starts to hurt

    static float nextHurtTime;

    float life, radius, age;
    int damage;
    Transform player;
    Health playerHealth;

    // Time.time restarts when Unity enters Play mode, so the shared timer must too
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetTimer() { nextHurtTime = 0f; }

    public static void Create(Vector3 at, float seconds, float radius, int damagePerSecond)
    {
        var p = new GameObject("FirePuddle").AddComponent<FirePuddle>();
        p.life = Mathf.Max(SplashTime + DryTime, seconds);
        p.radius = radius;
        p.damage = damagePerSecond;
        p.transform.position = new Vector3(at.x, 0.01f, at.z);
        p.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        p.SetSize(0.2f);
        Transform model = VoxelModel.Build("FirePuddle", p.transform);
        if (model != null)
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;
        player = p.transform;
        playerHealth = p.GetComponent<Health>();
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        SetSize(Mathf.Min(Mathf.Clamp01(age / SplashTime), Mathf.Clamp01((life - age) / DryTime)));

        if (age < GraceTime || age > life - DryTime || Time.time < nextHurtTime) return;
        if (damage <= 0 || GameManager.IsOver || playerHealth == null || playerHealth.IsHitInvulnerable) return;
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        if (d.magnitude > radius) return;
        nextHurtTime = Time.time + 1f;
        playerHealth.TakeDamage(damage);
    }

    void SetSize(float k)
    {
        float s = Mathf.Max(0.05f, k) * radius / ModelRadius;
        transform.localScale = new Vector3(s, 0.4f, s);
    }
}
