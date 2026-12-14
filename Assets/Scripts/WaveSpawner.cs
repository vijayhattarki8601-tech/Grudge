using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Spawns waves of enemies. A red marker appears on the floor
// just before each enemy arrives, so spawns are never unfair.
public class WaveSpawner : MonoBehaviour
{
    [System.Serializable]
    public class Wave
    {
        public int chasers;
        public int gunners;
        public Wave(int c, int g) { chasers = c; gunners = g; }
    }

    public EnemyChaser chaserPrefab;
    public EnemyGunner gunnerPrefab;

    [Tooltip("About 4 waves = about 2 minutes, then the Nemesis arrives (Milestone 3).")]
    public List<Wave> waves = new List<Wave>
    {
        new Wave(4, 0),
        new Wave(6, 1),
        new Wave(6, 3),
        new Wave(8, 4),
    };

    public float firstWaveDelay = 1.5f;
    public float timeBetweenWaves = 2.5f;
    public float spawnTelegraph = 0.8f;
    public float minDistanceFromPlayer = 6f;
    public float boundX = 13.5f;
    public float boundZ = 8.5f;

    public int CurrentWave { get; private set; }      // 1-based
    public int TotalWaves => waves.Count;

    public System.Action<int> OnWaveStarted;
    public System.Action<int> OnWaveCleared;
    public System.Action OnAllWavesCleared;

    Transform player;

    IEnumerator Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;

        yield return new WaitForSeconds(firstWaveDelay);

        for (int w = 0; w < waves.Count; w++)
        {
            CurrentWave = w + 1;
            OnWaveStarted?.Invoke(CurrentWave);

            yield return SpawnWave(waves[w]);
            yield return new WaitUntil(() => Enemy.All.Count == 0 || GameManager.IsOver);
            if (GameManager.IsOver) yield break;

            OnWaveCleared?.Invoke(CurrentWave);
            if (w < waves.Count - 1) yield return new WaitForSeconds(timeBetweenWaves);
        }

        OnAllWavesCleared?.Invoke();
    }

    IEnumerator SpawnWave(Wave wave)
    {
        var toSpawn = new List<Enemy>();
        for (int i = 0; i < wave.chasers; i++) toSpawn.Add(chaserPrefab);
        for (int i = 0; i < wave.gunners; i++) toSpawn.Add(gunnerPrefab);

        // 1. Show markers
        var positions = new List<Vector3>();
        var markers = new List<GameObject>();
        foreach (Enemy e in toSpawn)
        {
            Vector3 pos = RandomSpawnPoint();
            positions.Add(pos);
            markers.Add(CreateMarker(pos));
        }

        yield return new WaitForSeconds(spawnTelegraph);

        // 2. Spawn enemies where the markers were
        for (int i = 0; i < toSpawn.Count; i++)
        {
            if (markers[i] != null) Destroy(markers[i]);
            if (GameManager.IsOver) continue;
            if (toSpawn[i] != null)
            {
                Vector3 pos = positions[i];
                pos.y = toSpawn[i].transform.position.y;   // keep the prefab's height
                Instantiate(toSpawn[i], pos, Quaternion.identity);
            }
            yield return new WaitForSeconds(0.08f);
        }
    }

    Vector3 RandomSpawnPoint()
    {
        for (int tries = 0; tries < 30; tries++)
        {
            Vector3 p = new Vector3(Random.Range(-boundX, boundX), 0f, Random.Range(-boundZ, boundZ));
            if (player == null || Vector3.Distance(p, new Vector3(player.position.x, 0f, player.position.z)) >= minDistanceFromPlayer)
                return p;
        }
        return new Vector3(boundX, 0f, boundZ);
    }

    // ---- Spawn marker: a cherry red ring with a see-through middle ----
    [Header("Spawn marker ring")]
    [Tooltip("Outer edge of the ring, in metres. 0.6 matches the old circle size.")]
    public float markerOuterRadius = 0.6f;
    [Tooltip("Inner edge of the ring (the hole). Smaller = thicker ring. Must be less than the outer radius.")]
    public float markerInnerRadius = 0.414f;
    [Tooltip("Width of the brighter thin line on both edges. 0 = no edge line.")]
    public float markerEdgeWidth = 0.03f;
    [Tooltip("Main ring colour (cherry red #9B111E).")]
    public Color markerColor = new Color(0.608f, 0.067f, 0.118f);
    [Tooltip("Thin edge line colour (#D2042D).")]
    public Color markerEdgeColor = new Color(0.824f, 0.016f, 0.176f);

    Mesh ringMesh;
    float ringMeshKey = -1f;

    GameObject CreateMarker(Vector3 pos)
    {
        // Borrow a primitive so we get the project's default URP material, then swap in a ring mesh.
        GameObject m = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(m.GetComponent<Collider>());
        m.name = "SpawnMarker";
        m.transform.position = pos + Vector3.up * 0.02f;
        m.transform.rotation = Quaternion.identity;
        m.transform.localScale = Vector3.one;

        m.GetComponent<MeshFilter>().sharedMesh = GetRingMesh();

        Renderer r = m.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        Material band = r.material;
        band.color = markerColor;
        Material edge = new Material(band);
        edge.color = markerEdgeColor;
        r.materials = new[] { band, edge };   // submesh 0 = band, submesh 1 = edge lines
        return m;
    }

    // Flat ring (annulus) lying on the floor. Submesh 0 is the red band,
    // submesh 1 is the two thin brighter edge lines. The middle has no triangles,
    // so the floor shows through it.
    Mesh GetRingMesh()
    {
        float outer = Mathf.Max(0.01f, markerOuterRadius);
        float inner = Mathf.Clamp(markerInnerRadius, 0f, outer - 0.01f);
        float e = Mathf.Clamp(markerEdgeWidth, 0f, (outer - inner) * 0.4f);
        float key = outer * 1000f + inner * 10f + e;
        if (ringMesh != null && Mathf.Approximately(key, ringMeshKey)) return ringMesh;

        const int segs = 64;
        // Four circles: inner, inner+edge, outer-edge, outer
        float[] radii = { inner, inner + e, outer - e, outer };
        var verts = new List<Vector3>();
        for (int c = 0; c < radii.Length; c++)
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                verts.Add(new Vector3(Mathf.Cos(a) * radii[c], 0f, Mathf.Sin(a) * radii[c]));
            }

        var bandTris = new List<int>();
        var edgeTris = new List<int>();
        AddStrip(bandTris, 1, 2, segs);
        AddStrip(edgeTris, 0, 1, segs);
        AddStrip(edgeTris, 2, 3, segs);

        if (ringMesh == null) ringMesh = new Mesh { name = "SpawnMarkerRing" };
        ringMesh.Clear();
        ringMesh.SetVertices(verts);
        ringMesh.subMeshCount = 2;
        ringMesh.SetTriangles(bandTris, 0);
        ringMesh.SetTriangles(edgeTris, 1);
        var normals = new Vector3[verts.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        ringMesh.normals = normals;
        ringMesh.RecalculateBounds();
        ringMeshKey = key;
        return ringMesh;
    }

    // Triangles joining circle "a" to circle "b", facing up.
    static void AddStrip(List<int> tris, int a, int b, int segs)
    {
        for (int i = 0; i < segs; i++)
        {
            int n = (i + 1) % segs;
            int a0 = a * segs + i, a1 = a * segs + n;
            int b0 = b * segs + i, b1 = b * segs + n;
            tris.Add(a0); tris.Add(b1); tris.Add(b0);
            tris.Add(a0); tris.Add(a1); tris.Add(b1);
        }
    }
}
