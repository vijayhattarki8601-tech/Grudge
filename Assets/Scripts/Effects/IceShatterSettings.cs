using UnityEngine;

// GRUDGE - Tuning for the icy shatter when a Chaser or Gunner dies.
// Edit it in the Inspector: Project window > Assets/Resources/Gada/IceShatter.
// Changes made during Play mode take effect on the next kill and are kept afterwards.
[CreateAssetMenu(menuName = "Grudge/Ice Shatter Settings", fileName = "IceShatter")]
public class IceShatterSettings : ScriptableObject
{
    [Header("Chunks")]
    [Tooltip("How many ice cubes the enemy breaks into.")]
    [Range(4, 80)] public int chunkCount = 28;
    [Tooltip("Smallest (x) and largest (y) cube size, in metres.")]
    public Vector2 chunkSize = new Vector2(0.09f, 0.2f);
    [Tooltip("Tiny glinting bits that fly out fast and vanish in about half a second. 0 = none.")]
    [Range(0, 60)] public int sparkleCount = 14;

    [Header("Colours")]
    [Tooltip("The bright icy colour the enemy flashes just before it breaks.")]
    public Color flashColor = new Color(0.86f, 0.95f, 1f, 1f);
    [Tooltip("How strongly the flash glows. 0 = no glow.")]
    public float flashGlow = 1.6f;
    [Tooltip("Each chunk picks one of these colours at random.")]
    public Color[] chunkColors =
    {
        new Color(0.82f, 0.94f, 1f, 1f),    // frost white
        new Color(0.56f, 0.81f, 1f, 1f),    // pale ice blue
        new Color(0.32f, 0.62f, 0.96f, 1f), // deeper ice blue
    };
    [Tooltip("How much the chunks keep glowing once they have cooled from the flash. 0 = no glow.")]
    public float chunkGlow = 0.35f;
    [Tooltip("Seconds for the chunks to fade from the flash colour to their own colour.")]
    public float colorSettleTime = 0.25f;

    [Header("Burst")]
    [Tooltip("Seconds the enemy holds as a frozen, flashing block before it bursts.")]
    public float freezeTime = 0.08f;
    [Tooltip("How hard the chunks fly outwards, in metres per second.")]
    public float burstForce = 4.5f;
    [Tooltip("How hard the chunks pop upwards, in metres per second.")]
    public float upForce = 3.5f;
    [Tooltip("How fast the chunks fall back down.")]
    public float gravity = 18f;
    [Tooltip("How fast the chunks tumble in the air, in degrees per second.")]
    public float spin = 540f;
    [Tooltip("How much of their speed the chunks keep when they bounce off the floor.")]
    [Range(0f, 1f)] public float bounce = 0.3f;
    [Tooltip("How much sideways speed the chunks lose on each bounce.")]
    [Range(0f, 1f)] public float floorFriction = 0.5f;

    [Header("Timing")]
    [Tooltip("Seconds from the burst until the chunks start to shrink away (includes their time in the air).")]
    public float lingerTime = 1.6f;
    [Tooltip("Seconds the chunks take to shrink to nothing.")]
    public float shrinkTime = 0.5f;

    [Header("Look")]
    [Tooltip("Chunks cast shadows. Looks nicer but costs a little in the web build.")]
    public bool castShadows = false;
}
