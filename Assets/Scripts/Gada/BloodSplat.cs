using UnityEngine;

// GRUDGE - A splash of blood on the floor where the Nemesis dies, made of small flat voxel squares.
// Regular enemies (Chaser, Gunner) no longer bleed: they break into ice instead (IceShatter).
// It splashes out quickly, then shrinks away; gone within about 2.5 seconds.
// Sets itself up when the game starts (no scene setup needed). Material: Resources/Gada/M_Blood.
public class BloodSplat : MonoBehaviour
{
    public static float lifetime = 2.5f;

    static Material mat;
    static Mesh cube;

    Transform[] drops;
    Vector3[] sizes;
    float age;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        Enemy.OnAnyEnemyDied -= OnDied;
        Enemy.OnAnyEnemyDied += OnDied;
    }

    static void OnDied(Enemy e)
    {
        if (e == null || !(e is Nemesis)) return;   // regular enemies use IceShatter now
        Spawn(e.transform.position, 2.2f);
    }

    public static void Spawn(Vector3 at, float size = 1f)
    {
        if (mat == null) mat = Resources.Load<Material>("Gada/M_Blood");
        if (cube == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        if (mat == null) return;

        var go = new GameObject("BloodSplat");
        go.transform.position = new Vector3(at.x, 0f, at.z);
        go.AddComponent<BloodSplat>().Build(size);
    }

    void Build(float size)
    {
        int n = Mathf.RoundToInt(Random.Range(10, 16) * Mathf.Sqrt(size));
        drops = new Transform[n];
        sizes = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            var d = new GameObject("drop");
            d.transform.SetParent(transform, false);
            d.AddComponent<MeshFilter>().sharedMesh = cube;
            var mr = d.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // A big pool in the middle, smaller drops flung further out
            bool pool = i < 4;
            float r = pool ? Random.Range(0f, 0.25f) : Random.Range(0.3f, 0.95f);
            float a = Random.Range(0f, Mathf.PI * 2f);
            float s = pool ? Random.Range(0.25f, 0.42f) : Random.Range(0.07f, 0.17f);
            d.transform.localPosition = new Vector3(Mathf.Cos(a) * r, 0.012f + i * 0.0008f, Mathf.Sin(a) * r) * 1f;
            d.transform.localPosition = Vector3.Scale(d.transform.localPosition, new Vector3(size, 1f, size));
            d.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 90f), 0f);
            sizes[i] = new Vector3(s * size, 0.01f, s * size * Random.Range(0.7f, 1.3f));
            d.transform.localScale = Vector3.zero;
            drops[i] = d.transform;
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        float grow = Mathf.Clamp01(age / 0.12f);                                // quick splash
        float shrink = 1f - Mathf.Clamp01((age - lifetime * 0.45f) / (lifetime * 0.55f));   // dries away
        float k = grow * shrink;
        for (int i = 0; i < drops.Length; i++)
            if (drops[i]) drops[i].localScale = new Vector3(sizes[i].x * k, sizes[i].y, sizes[i].z * k);
        if (age >= lifetime) Destroy(gameObject);
    }
}
