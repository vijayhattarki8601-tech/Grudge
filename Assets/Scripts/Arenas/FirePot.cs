using UnityEngine;

// GRUDGE - The pot a Bombardier throws: looks only. It flies in an arc and is gone when it lands;
// the DangerZone under it does the damage. It is its own object, so it still lands if the thrower dies.
public class FirePot : MonoBehaviour
{
    Vector3 from, to;
    float duration, height, t;

    public static void Launch(Vector3 from, Vector3 to, float duration, float height)
    {
        var pot = new GameObject("FirePot").AddComponent<FirePot>();
        pot.from = from;
        pot.to = to;
        pot.duration = Mathf.Max(0.05f, duration);
        pot.height = height;
        pot.transform.position = from;
        VoxelModel.Build("FirePot", pot.transform);
    }

    void Update()
    {
        t += Time.deltaTime / duration;
        if (t >= 1f) { Destroy(gameObject); return; }
        transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
        transform.Rotate(420f * Time.deltaTime, 0f, 160f * Time.deltaTime);
    }
}
