using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Icy shatter when a regular enemy (Chaser, Gunner) dies. Replaces the blood splash for them.
// The enemy turns into a block of bright icy cubes for a moment, then bursts: blue-white chunks pop out,
// bounce, rest on the floor for about a second, then shrink away. Tiny glints fly out and vanish quickly.
// The Nemesis is left out on purpose: it keeps BloodSplat until the small-enemy version is approved.
// Sets itself up when the game starts (no scene setup needed).
// Tuning: Assets/Resources/Gada/IceShatter (IceShatterSettings). Material: Resources/Gada/M_Ice.
// Opaque material only, no alpha fades: chunks shrink instead, which is safe in WebGL builds.
public class IceShatter : MonoBehaviour
{
    const float FloorY = 0f;

    static IceShatterSettings settings;
    static Material mat;
    static Mesh cube;
    static MaterialPropertyBlock mpb;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    class Chunk
    {
        public Transform t;
        public Renderer r;
        public Vector3 vel;
        public Vector3 spinAxis;
        public float spinSpeed;
        public float size;
        public Color color;
        public bool grounded;
        public bool sparkle;
        public float life;      // sparkles only
    }

    IceShatterSettings s;
    readonly List<Chunk> chunks = new List<Chunk>();
    float age;
    float boundX = 15f, boundZ = 10f;
    bool coloursSettled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        Enemy.OnAnyEnemyDied -= OnDied;
        Enemy.OnAnyEnemyDied += OnDied;
    }

    static void OnDied(Enemy e)
    {
        if (e == null || e is Nemesis) return;   // Nemesis keeps its own death effect for now
        Spawn(e);
    }

    // Shatters the given enemy, using the size of its visible body.
    public static IceShatter Spawn(Enemy e)
    {
        Bounds b;
        if (!BodyBounds(e.gameObject, out b))
            b = new Bounds(e.transform.position + Vector3.up * 0.9f, new Vector3(0.7f, 1.8f, 0.7f));
        IceShatter fx = Spawn(b.center, b.size);
        if (fx != null)
        {
            fx.boundX = e.boundX + 0.6f;
            fx.boundZ = e.boundZ + 0.6f;
        }
        return fx;
    }

    // Shatters a body of the given centre and size (world space).
    public static IceShatter Spawn(Vector3 center, Vector3 size)
    {
        if (settings == null)
        {
            settings = Resources.Load<IceShatterSettings>("Gada/IceShatter");
            if (settings == null) settings = ScriptableObject.CreateInstance<IceShatterSettings>();   // defaults
        }
        if (mat == null) mat = Resources.Load<Material>("Gada/M_Ice");
        if (mat == null) return null;
        if (cube == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        if (mpb == null) mpb = new MaterialPropertyBlock();

        // Keep odd bounds (a huge trail or a missing model) to a sensible body size
        size = new Vector3(Mathf.Clamp(size.x, 0.3f, 1.6f), Mathf.Clamp(size.y, 0.6f, 3f), Mathf.Clamp(size.z, 0.3f, 1.6f));
        center.y = Mathf.Max(center.y, FloorY + size.y * 0.5f);

        var go = new GameObject("IceShatter");
        go.transform.position = center;
        var fx = go.AddComponent<IceShatter>();
        fx.Build(settings, size);
        return fx;
    }

    static bool BodyBounds(GameObject root, out Bounds b)
    {
        var rends = new List<Renderer>(root.GetComponentsInChildren<Renderer>());
        VoxelSkin skin = root.GetComponent<VoxelSkin>();
        if (skin != null && skin.enabled) rends.AddRange(skin.Renderers);

        b = default;
        bool any = false;
        foreach (Renderer r in rends)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;   // skip trails and particles
            if (any) b.Encapsulate(r.bounds);
            else { b = r.bounds; any = true; }
        }
        return any;
    }

    void Build(IceShatterSettings set, Vector3 body)
    {
        s = set;
        Vector3 center = transform.position;
        Vector3 half = body * 0.5f;

        int n = Mathf.Max(1, s.chunkCount);
        for (int i = 0; i < n; i++)
        {
            float size = Random.Range(s.chunkSize.x, s.chunkSize.y);
            // Packed through the body, so it reads as the enemy frozen solid
            Vector3 local = new Vector3(
                Random.Range(-1f, 1f) * Mathf.Max(0f, half.x - size * 0.5f),
                Random.Range(-1f, 1f) * Mathf.Max(0f, half.y - size * 0.5f),
                Random.Range(-1f, 1f) * Mathf.Max(0f, half.z - size * 0.5f));

            Vector3 flat = new Vector3(local.x, 0f, local.z);
            if (flat.sqrMagnitude < 0.0001f) flat = Random.insideUnitSphere;
            flat.y = 0f;
            Vector3 dir = (flat.normalized + Random.insideUnitSphere * 0.45f);
            dir.y = 0f;
            dir.Normalize();
            float lift = 0.55f + 0.45f * Mathf.InverseLerp(-half.y, half.y, local.y);   // the top pops higher

            Chunk c = MakeChunk(center + local, size, PickColour(), false);
            c.vel = dir * s.burstForce * Random.Range(0.45f, 1.1f) + Vector3.up * s.upForce * lift * Random.Range(0.6f, 1.1f);
            chunks.Add(c);
        }

        for (int i = 0; i < s.sparkleCount; i++)
        {
            Vector3 local = Vector3.Scale(Random.insideUnitSphere, half * 0.8f);
            Chunk c = MakeChunk(center + local, Random.Range(0.035f, 0.06f), s.flashColor, true);
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
            c.vel = dir.normalized * s.burstForce * Random.Range(1.1f, 1.7f);
            c.life = Random.Range(0.3f, 0.6f);
            chunks.Add(c);
        }

        ApplyColours(0f);
        UpdateScales();
    }

    Color PickColour()
    {
        if (s.chunkColors == null || s.chunkColors.Length == 0) return s.flashColor;
        return s.chunkColors[Random.Range(0, s.chunkColors.Length)];
    }

    Chunk MakeChunk(Vector3 pos, float size, Color colour, bool sparkle)
    {
        var g = new GameObject(sparkle ? "glint" : "ice");
        g.transform.SetParent(transform, false);
        g.transform.position = pos;
        g.transform.rotation = Random.rotation;
        g.AddComponent<MeshFilter>().sharedMesh = cube;
        var mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = (s.castShadows && !sparkle)
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        return new Chunk
        {
            t = g.transform,
            r = mr,
            size = size,
            color = colour,
            sparkle = sparkle,
            spinAxis = Random.onUnitSphere,
            spinSpeed = s.spin * Random.Range(0.5f, 1.2f),
        };
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        float burstAge = age - s.freezeTime;
        if (burstAge > 0f)
        {
            float moveDt = Mathf.Min(dt, burstAge);
            for (int i = 0; i < chunks.Count; i++) Move(chunks[i], moveDt);
        }

        if (!coloursSettled)
        {
            float t = burstAge <= 0f ? 0f : Mathf.Clamp01(burstAge / Mathf.Max(0.01f, s.colorSettleTime));
            ApplyColours(t);
            if (t >= 1f) coloursSettled = true;
        }

        UpdateScales();

        if (burstAge >= s.lingerTime + s.shrinkTime) Destroy(gameObject);
    }

    void Move(Chunk c, float dt)
    {
        if (c.t == null) return;
        Vector3 p = c.t.position;

        if (c.sparkle)
        {
            c.vel.y -= s.gravity * 0.5f * dt;
            c.t.position = p + c.vel * dt;
            return;
        }

        if (!c.grounded) c.vel.y -= s.gravity * dt;
        p += c.vel * dt;

        // Keep the ice inside the arena walls
        if (Mathf.Abs(p.x) > boundX) { p.x = Mathf.Sign(p.x) * boundX; c.vel.x = 0f; }
        if (Mathf.Abs(p.z) > boundZ) { p.z = Mathf.Sign(p.z) * boundZ; c.vel.z = 0f; }

        float rest = FloorY + c.size * 0.5f;
        if (p.y <= rest)
        {
            p.y = rest;
            if (!c.grounded && c.vel.y < -1.5f)
            {
                c.vel.y = -c.vel.y * s.bounce;                       // bounce
                c.vel.x *= 1f - s.floorFriction;
                c.vel.z *= 1f - s.floorFriction;
                c.spinSpeed *= 0.5f;
            }
            else
            {
                c.vel.y = 0f;
                c.grounded = true;
            }
        }

        if (c.grounded)
        {
            // Slide to a stop and settle flat on the floor
            Vector3 h = Vector3.MoveTowards(new Vector3(c.vel.x, 0f, c.vel.z), Vector3.zero, 10f * dt);
            c.vel = h;
            c.spinSpeed = 0f;
            Quaternion flat = Quaternion.Euler(0f, c.t.eulerAngles.y, 0f);
            c.t.rotation = Quaternion.Slerp(c.t.rotation, flat, 1f - Mathf.Exp(-14f * dt));
        }
        else
        {
            c.t.Rotate(c.spinAxis, c.spinSpeed * dt, Space.World);
        }

        c.t.position = p;
    }

    void UpdateScales()
    {
        float burstAge = age - s.freezeTime;
        float shrink = 1f - Mathf.Clamp01((burstAge - s.lingerTime) / Mathf.Max(0.01f, s.shrinkTime));
        float freezeSwell = burstAge < 0f ? 1.3f : 1f;   // packed tight while frozen so it reads as one solid block

        for (int i = 0; i < chunks.Count; i++)
        {
            Chunk c = chunks[i];
            if (c.t == null) continue;
            float k;
            if (c.sparkle) k = burstAge <= 0f ? 1f : 1f - Mathf.Clamp01(burstAge / c.life);
            else k = shrink * freezeSwell;
            float sz = c.size * k;
            c.t.localScale = new Vector3(sz, sz, sz);

            // Shrinking chunks stay sitting on the floor
            if (c.grounded) { Vector3 p = c.t.position; p.y = FloorY + sz * 0.5f; c.t.position = p; }
        }
    }

    // t = 0: bright icy flash. t = 1: each chunk's own ice colour.
    void ApplyColours(float t)
    {
        Color flashEmit = s.flashColor * s.flashGlow;
        for (int i = 0; i < chunks.Count; i++)
        {
            Chunk c = chunks[i];
            if (c.r == null) continue;
            float tt = c.sparkle ? 0f : t;                         // glints stay bright
            Color baseCol = Color.Lerp(s.flashColor, c.color, tt);
            Color emit = Color.Lerp(flashEmit, c.color * s.chunkGlow, tt);
            baseCol.a = 1f;
            emit.a = 1f;
            mpb.SetColor(BaseColorId, baseCol);
            mpb.SetColor(EmissionId, emit);
            c.r.SetPropertyBlock(mpb);
        }
    }
}
