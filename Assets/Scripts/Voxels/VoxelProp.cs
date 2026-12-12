using UnityEngine;

// GRUDGE - Shows a static voxel prop (banner, torch, chariot, wall...). Works in the Editor too,
// so you can place and move props in the scene. The built mesh is never saved into the scene.
[ExecuteAlways]
public class VoxelProp : MonoBehaviour
{
    public string model = "Banner";
    [Tooltip("1 = the size the generator made it.")]
    public float scale = 1f;

    Transform built;
    string builtModel;
    float builtScale;

    void OnEnable() { Rebuild(); }

    void OnDisable()
    {
        if (built != null)
        {
            if (Application.isPlaying) Destroy(built.gameObject);
            else DestroyImmediate(built.gameObject);
        }
        built = null;
    }

    void Update()
    {
        if (!Application.isPlaying && (builtModel != model || !Mathf.Approximately(builtScale, scale))) Rebuild();
    }

    void Rebuild()
    {
        OnDisable();
        // Clean up any leftover child from a domain reload
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform c = transform.GetChild(i);
            if (c.name.StartsWith("Voxel_"))
            {
                if (Application.isPlaying) Destroy(c.gameObject);
                else DestroyImmediate(c.gameObject);
            }
        }
        built = VoxelModel.Build(model, transform);
        builtModel = model;
        builtScale = scale;
        if (built == null) return;
        built.localScale = Vector3.one * scale;
        if (!Application.isPlaying)
            foreach (Transform t in built.GetComponentsInChildren<Transform>(true))
                t.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
    }
}
