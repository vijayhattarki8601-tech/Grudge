using UnityEngine;

// GRUDGE - The bomb a Bomber spits. It flies in an arc and leaves a puddle where it lands. The blast itself
// is the DangerZone under it. It is its own object, so it still lands if the Bomber dies first.
public class SporeBomb : MonoBehaviour
{
    Vector3 from, to;
    float duration, height, t;
    float puddleTime, puddleRadius;
    int puddleDamage;

    public static void Launch(Vector3 from, Vector3 to, float duration, float height,
                              float puddleTime, float puddleRadius, int puddleDamage)
    {
        var b = new GameObject("SporeBomb").AddComponent<SporeBomb>();
        b.from = from;
        b.to = to;
        b.duration = Mathf.Max(0.05f, duration);
        b.height = height;
        b.puddleTime = puddleTime;
        b.puddleRadius = puddleRadius;
        b.puddleDamage = puddleDamage;
        b.transform.position = from;
        VoxelModel.Build("SporeBomb", b.transform);
    }

    void Update()
    {
        t += Time.deltaTime / duration;
        if (t >= 1f)
        {
            if (puddleTime > 0f) SporePuddle.Create(to, puddleTime, puddleRadius, puddleDamage);
            Destroy(gameObject);
            return;
        }
        transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
        transform.Rotate(420f * Time.deltaTime, 0f, 160f * Time.deltaTime);
    }
}
