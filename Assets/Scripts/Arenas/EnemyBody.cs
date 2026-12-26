using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Puts a voxel model on an enemy that isn't a person (VoxelSkin does the people).
// The model is a child of the enemy, so HitFlash and IceShatter find it on their own.
// The enemy script moves the parts itself.
public static class EnemyBody
{
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    static MaterialPropertyBlock mpb;

    // 'height' = world height in metres. The model stands on the floor (y = 0) whatever height the enemy is at.
    // Returns an empty object standing on the floor, with the model inside it.
    public static Transform Build(Transform enemy, string model, float height, Dictionary<string, Transform> parts = null)
    {
        foreach (MeshRenderer r in enemy.GetComponents<MeshRenderer>()) r.enabled = false;   // the old capsule

        var holder = new GameObject("Body_" + model).transform;
        holder.SetParent(enemy, false);
        holder.localScale = Vector3.one / Mathf.Max(0.01f, enemy.lossyScale.x);
        holder.position = new Vector3(enemy.position.x, 0f, enemy.position.z);

        Transform t = VoxelModel.Build(model, holder, parts);
        if (t != null) t.localScale = Vector3.one * (height / Mathf.Max(0.01f, VoxelModel.Height(VoxelModel.Load(model))));
        return holder;
    }

    public static void Glow(IEnumerable<Renderer> renderers, Color color)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        mpb.SetColor(EmissionId, color);
        foreach (Renderer r in renderers) if (r != null) r.SetPropertyBlock(mpb);
    }

    public static void ClearGlow(IEnumerable<Renderer> renderers)
    {
        foreach (Renderer r in renderers) if (r != null) r.SetPropertyBlock(null);
    }
}
