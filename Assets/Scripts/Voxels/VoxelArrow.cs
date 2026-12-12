using UnityEngine;

// GRUDGE - Turns a ball projectile into a voxel arrow. Add it to the Bullet prefab.
// The arrow points along the bullet's forward (the way Bullet.cs moves it) and glows
// softly so it still reads well on the dark floor. Gameplay (collider, speed, damage) is unchanged.
[DefaultExecutionOrder(-200)]
public class VoxelArrow : MonoBehaviour
{
    public string model = "ArrowPlayer";
    [Tooltip("World length of the arrow in metres.")]
    public float length = 0.72f;
    public Color glow = new Color32(0x8F, 0xE3, 0xFF, 0xFF);
    public float glowIntensity = 1.2f;

    void Awake()
    {
        VoxelModel.Data d = VoxelModel.Load(model);
        if (d == null) return;

        foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
        Transform arrow = VoxelModel.Build(model, transform);
        if (arrow == null)
        {
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>()) r.enabled = true;
            return;
        }

        // Model length along Z, in its own units
        int minZ = int.MaxValue, maxZ = int.MinValue;
        foreach (VoxelModel.Part p in d.parts)
            for (int i = 2; i < p.voxels.Length; i += 4) { minZ = Mathf.Min(minZ, p.voxels[i]); maxZ = Mathf.Max(maxZ, p.voxels[i]); }
        float modelLen = (maxZ - minZ + 1) * d.voxelSize;
        float s = length / Mathf.Max(0.01f, modelLen) / Mathf.Max(0.0001f, transform.lossyScale.x);
        arrow.localScale = Vector3.one * s;
        arrow.localPosition = Vector3.zero;
        arrow.localRotation = Quaternion.identity;

        var mpb = new MaterialPropertyBlock();
        mpb.SetColor("_EmissionColor", glow * glowIntensity);
        foreach (Renderer r in arrow.GetComponentsInChildren<Renderer>())
        {
            r.SetPropertyBlock(mpb);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
