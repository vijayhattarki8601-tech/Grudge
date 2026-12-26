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
    float blinkTimer;
    const float BlinkPeriod = 0.16f;   // on/off cycle while blinking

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

    // Blinks white on and off for a while (used after a revive, while untouchable).
    public void Blink(float seconds)
    {
        blinkTimer = seconds;
    }

    void Update()
    {
        if (blinkTimer > 0f)
        {
            blinkTimer -= Time.deltaTime;
            bool on = blinkTimer > 0f && Mathf.Repeat(blinkTimer, BlinkPeriod) > BlinkPeriod * 0.5f;
            if (rends == null) FindRenderers();
            if (on) { mpb.SetColor(BaseColorId, flashColor); mpb.SetColor(EmissionId, flashColor); }
            foreach (var r in rends) if (r) r.SetPropertyBlock(on ? mpb : null);
            if (timer > 0f) timer -= Time.deltaTime;
            return;
        }
        if (timer <= 0f) return;
        timer -= Time.deltaTime;
        if (timer <= 0f)
            foreach (var r in rends) if (r) r.SetPropertyBlock(null);   // back to the material colour
    }
}
