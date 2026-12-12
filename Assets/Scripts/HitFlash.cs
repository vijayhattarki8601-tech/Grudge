using UnityEngine;

// GRUDGE - Flashes the object white for a split second when its Health takes damage.
// Works on the player and on enemies. Add it next to a Health component.
[RequireComponent(typeof(Health))]
public class HitFlash : MonoBehaviour
{
    public Color flashColor = Color.white;
    public float flashTime = 0.06f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");   // voxel models use a texture, so flash emission too

    Renderer[] rends;
    MaterialPropertyBlock mpb;
    float timer;

    void Awake()
    {
        mpb = new MaterialPropertyBlock();
        GetComponent<Health>().OnDamaged += _ => Flash();
    }

    // Found on the first flash, so a VoxelSkin (built in its own object) is included.
    void FindRenderers()
    {
        var list = new System.Collections.Generic.List<Renderer>(GetComponentsInChildren<Renderer>());
        VoxelSkin skin = GetComponent<VoxelSkin>();
        if (skin != null && skin.enabled) list.AddRange(skin.Renderers);
        rends = list.ToArray();
    }

    public void Flash()
    {
        if (rends == null) FindRenderers();
        timer = flashTime;
        mpb.SetColor(BaseColorId, flashColor);
        mpb.SetColor(EmissionId, flashColor);
        foreach (var r in rends) if (r) r.SetPropertyBlock(mpb);
    }

    void Update()
    {
        if (timer <= 0f) return;
        timer -= Time.deltaTime;
        if (timer <= 0f)
            foreach (var r in rends) if (r) r.SetPropertyBlock(null);   // back to the material colour
    }
}
