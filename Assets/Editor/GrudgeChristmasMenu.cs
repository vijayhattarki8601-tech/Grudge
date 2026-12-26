using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// GRUDGE - Christmas theme for the arena, and back.
// Grudge > Christmas > Add snow and Christmas trees   (light snowfall + the palms outside the walls become voxel firs)
// Grudge > Christmas > Remove snow and Christmas trees (snow gone, firs back to palms)
// Gameplay is untouched. Save the scene afterwards to keep the change.
public static class GrudgeChristmasMenu
{
    const string Dir = "Assets/Art/Christmas";
    const string SnowMatPath = Dir + "/M_Snow.mat";
    const string SnowName = "ChristmasSnow";
    const string TreeModel = "ChristmasTree";
    const string PalmModel = "Palm";

    [MenuItem("Grudge/Christmas/Add snow and Christmas trees")]
    static void Add()
    {
        int trees = SwapProps(PalmModel, TreeModel);

        GameObject snow = GameObject.Find(SnowName);
        if (snow == null)
        {
            snow = new GameObject(SnowName);
            Undo.RegisterCreatedObjectUndo(snow, "Add snow");
            snow.transform.position = new Vector3(0f, 0f, 2f);   // centred on what the camera sees
            snow.AddComponent<ParticleSystem>();
            snow.AddComponent<Snowfall>();
        }
        var sf = snow.GetComponent<Snowfall>();
        Undo.RecordObject(sf, "Snow material");
        sf.material = SnowMaterial();
        sf.Apply();
        EditorUtility.SetDirty(sf);

        Selection.activeGameObject = snow;
        EditorSceneManager.MarkSceneDirty(snow.scene);
        Debug.Log("GRUDGE: Christmas theme added (" + trees + " trees swapped, snow on " + SnowName + "). Save the scene to keep it.");
    }

    [MenuItem("Grudge/Christmas/Remove snow and Christmas trees")]
    static void Remove()
    {
        int trees = SwapProps(TreeModel, PalmModel);
        GameObject snow = GameObject.Find(SnowName);
        if (snow != null) Undo.DestroyObjectImmediate(snow);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("GRUDGE: Christmas theme removed (" + trees + " trees back to palms). Save the scene to keep it.");
    }

    // Changes every VoxelProp showing 'from' into 'to'. Position, rotation and scale stay as they are.
    static int SwapProps(string from, string to)
    {
        int n = 0;
        foreach (VoxelProp p in Object.FindObjectsByType<VoxelProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p.model != from) continue;
            Undo.RecordObject(p, "Swap trees");
            Undo.RecordObject(p.gameObject, "Swap trees");
            p.model = to;
            if (p.gameObject.name == from) p.gameObject.name = to;
            EditorUtility.SetDirty(p);
            n++;
        }
        return n;
    }

    // Opaque unlit particle material. Saved as an asset and used by the scene, so the shader ships in WebGL builds.
    static Material SnowMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(SnowMatPath);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Art", "Christmas");

        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        m = new Material(sh) { name = "M_Snow" };
        // Opaque: no blending, writes depth. Plain white so the Snowfall colour field decides the tint.
        m.SetFloat("_Surface", 0f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_ZWrite", 1f);
        m.SetFloat("_SrcBlend", 1f);
        m.SetFloat("_DstBlend", 0f);
        m.SetOverrideTag("RenderType", "Opaque");
        m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
        m.SetColor("_BaseColor", Color.white);
        AssetDatabase.CreateAsset(m, SnowMatPath);
        AssetDatabase.SaveAssets();
        return m;
    }
}
