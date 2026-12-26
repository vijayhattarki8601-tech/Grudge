using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Duryodhana's gada slam: a crack that splits the floor along a straight line.
// 1. Telegraph: a thin cherry red laser shows where it will run: a pale hot core with a red glow
//    around it, flickering just before the slam. Look is set on the Nemesis (Slam Warning Laser).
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

    static Material glowMat, rockMat;
    static Material laserOuterMat, laserGlowMat, laserCoreMat;
    static Mesh cubeMesh;

    // How the warning laser looks. Edit it on the Nemesis object, under "Slam Warning Laser".
    [System.Serializable]
    public class LaserStyle
    {
        [Tooltip("Width of the bright centre line, in metres. 0.03 reads as a ~2 px laser.")]
        public float coreWidth = 0.03f;
        [Tooltip("Width of the red glow around the centre line.")]
        public float glowWidth = 0.08f;
        [Tooltip("Width of the faint deep-red edge, the outermost layer. Set to 0 to hide it.")]
        public float outerWidth = 0.14f;
        [Tooltip("Colour of the bright centre line (pale red, almost white).")]
        public Color coreColor = new Color32(0xFF, 0xD6, 0xDA, 0xFF);   // #FFD6DA
        [Tooltip("Colour of the glow around the centre (cherry red).")]
        public Color glowColor = new Color32(0xD2, 0x04, 0x2D, 0xFF);   // #D2042D
        [Tooltip("Colour of the outer edge (deep red).")]
        public Color outerColor = new Color32(0x9B, 0x11, 0x1E, 0xFF);  // #9B111E
        [Tooltip("How strongly the core and glow shine. Higher = brighter (and more bloom, if bloom is on).")]
        public float brightness = 2f;
        [Tooltip("The laser flickers for this many seconds right before the slam. 0 = no flicker.")]
        public float flickerTime = 0.15f;
        [Tooltip("Flickers per second during the flicker.")]
        public float flickerSpeed = 30f;
        [Tooltip("Gentle shimmer of the width while the laser is up (0 = steady).")]
        public float shimmer = 0.15f;
    }

    public static LaserStyle Style = new LaserStyle();
    LaserStyle style;
    Transform laserCore, laserGlow, laserOuter;
    float slamAt = -1f;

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
            style = Style ?? new LaserStyle();
            ApplyLaserColours(style);
            // Three flat strips stacked a hair apart (no transparency, so it is safe in WebGL):
            // deep red edge at the bottom, cherry glow on it, the pale hot core on top.
            telegraph = new GameObject("SlamLaser").transform;
            telegraph.SetParent(transform, false);
            telegraph.position = origin + dir * (length * 0.5f);
            telegraph.rotation = Quaternion.LookRotation(dir);
            laserOuter = MakeStrip(laserOuterMat, 0.022f);
            laserGlow = MakeStrip(laserGlowMat, 0.030f);
            laserCore = MakeStrip(laserCoreMat, 0.038f);
            SetLaserWidths(1f, 1f, true);
        }
    }

    // Tell the line when the slam lands, so it can flicker just before it.
    public void SetSlamIn(float seconds) { slamAt = Time.time + Mathf.Max(0f, seconds); }

    Transform MakeStrip(Material m, float y)
    {
        Transform t = MakeCube(m, false).transform;
        t.SetParent(telegraph, false);
        t.localPosition = new Vector3(0f, y, 0f);
        t.localRotation = Quaternion.identity;
        return t;
    }

    void SetLaserWidths(float coreK, float glowK, bool coreOn)
    {
        if (laserOuter) { laserOuter.localScale = new Vector3(style.outerWidth * glowK, 0.004f, length); laserOuter.gameObject.SetActive(style.outerWidth > 0.001f); }
        if (laserGlow) laserGlow.localScale = new Vector3(style.glowWidth * glowK, 0.004f, length);
        if (laserCore) { laserCore.localScale = new Vector3(style.coreWidth * coreK, 0.004f, length); laserCore.gameObject.SetActive(coreOn); }
    }

    static void ApplyLaserColours(LaserStyle s)
    {
        SetGlowColour(laserOuterMat, s.outerColor, s.brightness * 0.5f);
        SetGlowColour(laserGlowMat, s.glowColor, s.brightness);
        SetGlowColour(laserCoreMat, s.coreColor, s.brightness * 1.5f);
    }

    static void SetGlowColour(Material m, Color c, float shine)
    {
        if (m == null) return;
        m.SetColor("_BaseColor", c);
        m.SetColor("_EmissionColor", c * shine);
        m.EnableKeyword("_EMISSION");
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
                float left = slamAt < 0f ? 99f : slamAt - Time.time;
                if (style.flickerTime > 0f && left <= style.flickerTime)
                {
                    // Flicker: the core blinks and the glow jitters, like a laser about to fire
                    bool on = Mathf.FloorToInt(Time.time * style.flickerSpeed) % 2 == 0;
                    SetLaserWidths(on ? 1.4f : 0.6f, Random.Range(0.7f, 1.5f), on);
                }
                else
                {
                    float sh = 1f + style.shimmer * Mathf.Sin(Time.time * 26f);
                    SetLaserWidths(sh, 1f + style.shimmer * 0.5f * Mathf.Sin(Time.time * 13f), true);
                }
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
        // Laser materials: copies of the opaque, glowing crack material, recoloured.
        if (laserCoreMat == null && glowMat != null)
        {
            laserOuterMat = new Material(glowMat) { name = "M_SlamLaserOuter" };
            laserGlowMat = new Material(glowMat) { name = "M_SlamLaserGlow" };
            laserCoreMat = new Material(glowMat) { name = "M_SlamLaserCore" };
        }
    }
}
