using UnityEngine;

// GRUDGE - Flashes the object white for a split second when its Health takes damage.
// Works on the player and on enemies. Add it next to a Health component.
[RequireComponent(typeof(Health))]
public class HitFlash : MonoBehaviour
{
    public Color flashColor = Color.white;
    public float flashTime = 0.06f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Renderer[] rends;
    MaterialPropertyBlock mpb;
    float timer;

    void Awake()
    {
        rends = GetComponentsInChildren<Renderer>();
        mpb = new MaterialPropertyBlock();
        GetComponent<Health>().OnDamaged += _ => Flash();
    }

    public void Flash()
    {
        timer = flashTime;
        mpb.SetColor(BaseColorId, flashColor);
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
