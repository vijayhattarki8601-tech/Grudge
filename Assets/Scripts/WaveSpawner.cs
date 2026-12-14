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

    GameObject CreateMarker(Vector3 pos)
    {
        return SpawnRing.Create("SpawnMarker", pos + Vector3.up * 0.02f,
            markerOuterRadius, markerInnerRadius, markerEdgeWidth, markerColor, markerEdgeColor);
    }
}
