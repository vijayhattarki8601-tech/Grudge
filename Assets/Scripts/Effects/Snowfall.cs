using UnityEngine;

// GRUDGE - Light Christmas snowfall over the arena. Each flake vanishes the moment it reaches the ground,
// so snow never piles up. Kept small and sparse so it never hides enemies, arrows or the Nemesis's warnings.
// Added by Grudge > Christmas > Add snow and Christmas trees. All tuning is on this component in the Inspector,
// and changes show straight away, even while playing.
// WebGL-safe: one CPU particle system, opaque unlit material (no transparency), no shadows, no collision.
[RequireComponent(typeof(ParticleSystem))]
public class Snowfall : MonoBehaviour
{
    [Header("Snow")]
    [Tooltip("Flakes per second over the whole arena. 40-80 is a light drizzle, 200+ is a heavy fall.")]
    [Range(0f, 400f)] public float amount = 60f;
    [Tooltip("How fast flakes fall, in metres per second.")]
    [Range(0.2f, 10f)] public float fallSpeed = 1.6f;
    [Tooltip("Flake size in metres. Keep it small so flakes never cover a bullet.")]
    [Range(0.01f, 0.4f)] public float flakeSize = 0.07f;
    [Tooltip("Each flake gets a random size between flakeSize * (1 - this) and flakeSize.")]
    [Range(0f, 0.9f)] public float sizeVariation = 0.4f;
    [Tooltip("Side-to-side wobble while falling, in metres per second.")]
    [Range(0f, 2f)] public float drift = 0.35f;
    [Tooltip("A gentle steady wind (x = sideways, z = toward the far wall).")]
    public Vector2 wind = new Vector2(0.25f, 0f);
    public Color colour = new Color(0.9f, 0.94f, 0.98f, 1f);

    [Header("Area")]
    [Tooltip("Width (x) and depth (z) of the area the snow falls over, centred on this object.")]
    public Vector2 areaSize = new Vector2(46f, 34f);
    [Tooltip("Height the flakes start at, above the ground. Keep it well below the camera (the camera is at 24).")]
    public float startHeight = 9f;
    [Tooltip("Ground height. Flakes disappear when they reach it.")]
    public float groundY = 0f;

    [Header("Look")]
    [Tooltip("Opaque unlit material (Assets/Art/Christmas/M_Snow). Set by the menu.")]
    public Material material;

    ParticleSystem ps;

    void Awake() { Apply(); }

    void OnEnable()
    {
        Apply();
        if (ps != null && !ps.isPlaying) ps.Play();
    }

    void OnValidate() { Apply(); }

    public void Apply()
    {
        if (ps == null) ps = GetComponent<ParticleSystem>();
        if (ps == null) return;

        float speed = Mathf.Max(0.05f, fallSpeed);
        float life = Mathf.Max(0.1f, startHeight) / speed;

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(flakeSize * (1f - sizeVariation), flakeSize);
        main.startColor = colour;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = Mathf.Clamp(Mathf.CeilToInt(amount * life * 1.2f) + 10, 10, 4000);

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = amount;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(areaSize.x, 0.1f, areaSize.y);
        shape.position = new Vector3(0f, groundY + startHeight - transform.position.y, 0f);
        shape.rotation = Vector3.zero;
        shape.randomDirectionAmount = 0f;

        // Constant fall plus wind; drift adds a slow random wobble on top.
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(wind.x - drift * 0.3f, wind.x + drift * 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(-speed, -speed);
        vel.z = new ParticleSystem.MinMaxCurve(wind.y - drift * 0.3f, wind.y + drift * 0.3f);

        var noise = ps.noise;
        noise.enabled = drift > 0.001f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.2f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        noise.separateAxes = true;
        noise.strengthX = drift;
        noise.strengthY = 0f;
        noise.strengthZ = drift;
        noise.octaveCount = 1;

        // Vanish on touching the ground: every flake falls at exactly fallSpeed (the wobble is sideways only),
        // so its life is set to end the moment it reaches groundY. No collision checks needed.
        var col = ps.collision;
        col.enabled = false;

        var r = GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.minParticleSize = 0f;
        r.maxParticleSize = 0.05f;   // fraction of the screen: stops a flake near the camera from getting big
        if (material != null) r.sharedMaterial = material;
    }
}
