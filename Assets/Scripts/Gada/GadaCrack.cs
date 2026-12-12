using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Duryodhana's gada slam: a crack that splits the floor along a straight line.
// 1. Telegraph: a thin magenta line shows where it will run (same warning colour as danger zones).
// 2. Release (the slam): the crack races out from the gada, throwing up rock chunks with
//    golden lightning flickering in the split. Touching the moving front hurts once.
// Dash i-frames work against it as usual. Materials live in Resources/Gada.
public class GadaCrack : MonoBehaviour
{
    public static System.Action OnSlam;   // one call per slam (sound, effects)

    [Header("Look")]
    public float segment = 0.45f;          // one rock + lightning piece per segment
    public float rockLife = 0.75f;
    public float glowLife = 0.55f;

    Vector3 origin, dir;
    float length, speed, halfWidth, front, nextSeg, life;
    int damage;
    bool released, hitDone, fork, forked;
    MonoBehaviour owner;
    Transform telegraph, player;
    Health playerHealth;
    readonly List<Piece> pieces = new List<Piece>();

    static Material glowMat, rockMat, teleMat;
    static Mesh cubeMesh;

    class Piece { public Transform t; public float born; public bool rock; public Vector3 baseScale; public float baseY; }

    public static GadaCrack Create(Vector3 origin, Vector3 dir, float length, float speed, int damage, float halfWidth,
                                   MonoBehaviour owner, bool telegraph, bool forkAtEnd)
    {
        var go = new GameObject("GadaCrack");
        var c = go.AddComponent<GadaCrack>();
        c.Setup(origin, dir, length, speed, damage, halfWidth, owner, telegraph, forkAtEnd);
        return c;
    }

    void Setup(Vector3 o, Vector3 d, float len, float spd, int dmg, float hw, MonoBehaviour own, bool showTelegraph, bool forkAtEnd)
    {
        LoadAssets();
        d.y = 0f;
        dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
        origin = new Vector3(o.x, 0f, o.z);
        length = Mathf.Min(len, DistanceToWall(origin, dir));
        speed = spd;
        damage = dmg;
        halfWidth = hw;
        owner = own;
        fork = forkAtEnd;
        transform.position = origin;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) { player = p.transform; playerHealth = p.GetComponent<Health>(); }

        if (showTelegraph && length > 0.1f)
        {
            telegraph = MakeCube(teleMat, false).transform;
            telegraph.position = origin + dir * (length * 0.5f) + Vector3.up * 0.03f;
            telegraph.rotation = Quaternion.LookRotation(dir);
            telegraph.localScale = new Vector3(0.25f, 0.02f, length);
        }
    }

    // Distance from p along d to the arena edge (so cracks stop at the walls)
    static float DistanceToWall(Vector3 p, Vector3 d)
    {
        const float bx = 14.6f, bz = 9.6f;
        float t = 99f;
        if (d.x > 0.001f) t = Mathf.Min(t, (bx - p.x) / d.x);
        if (d.x < -0.001f) t = Mathf.Min(t, (-bx - p.x) / d.x);
        if (d.z > 0.001f) t = Mathf.Min(t, (bz - p.z) / d.z);
        if (d.z < -0.001f) t = Mathf.Min(t, (-bz - p.z) / d.z);
        return Mathf.Max(0f, t);
    }

    // The slam: start the crack.
    public void Release()
    {
        if (released) return;
        released = true;
        if (telegraph) Destroy(telegraph.gameObject);
    }

    public void Cancel() { Destroy(gameObject); }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!released)
        {
            if (owner == null) { Destroy(gameObject); return; }   // the Nemesis died mid wind-up
            if (telegraph)
            {
                float pulse = 0.2f + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
                telegraph.localScale = new Vector3(pulse, 0.02f, length);
            }
            return;
        }

        life += dt;
        float prev = front;
        front = Mathf.Min(length, front + speed * dt);
        while (nextSeg <= front && length > 0f)
        {
            SpawnSegment(nextSeg);
            nextSeg += segment;
        }

        // Damage: the moving front only, once
        if (!hitDone && damage > 0 && player != null && playerHealth != null && !GameManager.IsOver && front > prev)
        {
            Vector3 rel = player.position - origin;
            rel.y = 0f;
            float along = Vector3.Dot(rel, dir);
            float lateral = (rel - dir * along).magnitude;
            if (along >= prev - 0.5f && along <= front + 0.3f && lateral <= halfWidth)
            {
                playerHealth.TakeDamage(damage);
                hitDone = true;
            }
        }

        // Enraged: the crack splits in two at the end
        if (fork && !forked && front >= length - 0.01f && length > 1f)
        {
            forked = true;
            foreach (float a in new[] { -35f, 35f })
            {
                var c = Create(origin + dir * length, Quaternion.Euler(0f, a, 0f) * dir, 3.5f, speed, damage, halfWidth, null, false, false);
                c.Release();
            }
        }

        AnimatePieces();

        if (front >= length && life > length / Mathf.Max(0.1f, speed) + rockLife + 0.3f) Destroy(gameObject);
    }

    void SpawnSegment(float at)
    {
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        Vector3 c = origin + dir * at;

        // Lightning in the split: a jagged golden strip
        Transform g = MakeCube(glowMat, false).transform;
        g.position = c + side * Random.Range(-0.12f, 0.12f) + Vector3.up * 0.04f;
        g.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * dir);
        g.localScale = new Vector3(Random.Range(0.12f, 0.22f), 0.05f, segment * 1.25f);
        pieces.Add(new Piece { t = g, born = life, rock = false, baseScale = g.localScale, baseY = g.position.y });

        // Rock chunks thrown up on both sides
        for (int i = 0; i < 2; i++)
        {
            Transform r = MakeCube(rockMat, false).transform;
            float s = Random.Range(0.18f, 0.4f);
            float off = (i == 0 ? -1f : 1f) * Random.Range(0.2f, 0.45f);
            r.position = c + side * off + Vector3.up * -0.25f;
            r.rotation = Random.rotation;
            r.localScale = Vector3.one * s;
            pieces.Add(new Piece { t = r, born = life, rock = true, baseScale = r.localScale, baseY = s * 0.3f });
        }
    }

    void AnimatePieces()
    {
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Piece p = pieces[i];
            if (p.t == null) { pieces.RemoveAt(i); continue; }
            float age = life - p.born;
            if (p.rock)
            {
                // pop up fast, hold, then sink back into the floor
                float up = Mathf.Clamp01(age / 0.07f);
                float down = Mathf.Clamp01((age - rockLife * 0.6f) / (rockLife * 0.4f));
                Vector3 pos = p.t.position;
                pos.y = Mathf.Lerp(-0.25f, p.baseY, up) - down * 0.45f;
                p.t.position = pos;
                if (age > rockLife) { Destroy(p.t.gameObject); pieces.RemoveAt(i); }
            }
            else
            {
                // lightning flicker, then fade out by shrinking
                float fade = 1f - Mathf.Clamp01((age - glowLife * 0.5f) / (glowLife * 0.5f));
                float flick = Random.Range(0.55f, 1.35f);
                p.t.localScale = new Vector3(p.baseScale.x * flick * fade, p.baseScale.y, p.baseScale.z * Mathf.Max(0.2f, fade));
                if (age > glowLife) { Destroy(p.t.gameObject); pieces.RemoveAt(i); }
            }
        }
    }

    GameObject MakeCube(Material m, bool shadows)
    {
        var go = new GameObject("piece");
        go.transform.SetParent(transform, true);
        go.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    static void LoadAssets()
    {
        if (cubeMesh == null)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
        }
        if (glowMat == null) glowMat = Resources.Load<Material>("Gada/M_CrackGlow");
        if (rockMat == null) rockMat = Resources.Load<Material>("Gada/M_CrackRock");
        if (teleMat == null) teleMat = Resources.Load<Material>("Gada/M_CrackTelegraph");
    }
}
