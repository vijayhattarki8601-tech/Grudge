using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// GRUDGE - Turns the arena into a desert courtyard, and back.
// Grudge > Courtyard > Build desert courtyard   (sandstone floor, voxel walls, towers, gateway, palms, warm light)
// Grudge > Courtyard > Remove desert courtyard  (back to the plain arena)
// Gameplay is untouched: the old wall cubes keep their colliders, only their renderers are hidden.
public static class GrudgeCourtyardMenu
{
    const string Dir = "Assets/Art/Courtyard/";
    const string FloorTex = Dir + "T_CourtyardFloor.png";
    const string SandTex = Dir + "T_SandOuter.png";
    const string FloorMat = Dir + "M_CourtyardFloor.mat";
    const string SandMat = Dir + "M_SandOuter.mat";
    const string OldGroundMat = "Assets/Materials/M_ground.mat";
    const string LightPrefKey = "Grudge.Courtyard.OldLightColor";
    static readonly string[] WallNames = { "Wall_N", "Wall_S", "Wall_E", "Wall_W" };

    [MenuItem("Grudge/Courtyard/Build desert courtyard")]
    static void Build()
    {
        Material floor = MakeMaterial(FloorMat, FloorTex, Vector2.one, TextureWrapMode.Clamp);
        Material sand = MakeMaterial(SandMat, SandTex, new Vector2(30f, 30f), TextureWrapMode.Repeat);
        if (floor == null || sand == null) return;

        // Floor
        GameObject plane = GameObject.Find("Plane");
        if (plane != null && plane.TryGetComponent(out MeshRenderer pr))
        {
            Undo.RecordObject(pr, "Courtyard floor");
            pr.sharedMaterial = floor;
        }

        // Hide the old wall cubes (colliders stay)
        foreach (string n in WallNames)
        {
            GameObject w = GameObject.Find(n);
            if (w != null && w.TryGetComponent(out MeshRenderer wr)) { Undo.RecordObject(wr, "Hide wall"); wr.enabled = false; }
        }

        // Warm desert light
        Light sun = Object.FindFirstObjectByType<Light>();
        if (sun != null && sun.type == LightType.Directional)
        {
            if (!EditorPrefs.HasKey(LightPrefKey)) EditorPrefs.SetString(LightPrefKey, ColorUtility.ToHtmlStringRGBA(sun.color));
            Undo.RecordObject(sun, "Desert light");
            sun.color = new Color(1f, 0.92f, 0.8f);
        }

        GameObject old = GameObject.Find("Courtyard");
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject oldDressing = GameObject.Find("ArenaDressing");
        if (oldDressing != null) Undo.DestroyObjectImmediate(oldDressing);

        var root = new GameObject("Courtyard");
        Undo.RegisterCreatedObjectUndo(root, "Build courtyard");

        // Sand outside the walls
        GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
        Object.DestroyImmediate(outer.GetComponent<Collider>());
        outer.name = "OuterSand";
        outer.transform.SetParent(root.transform, false);
        outer.transform.position = new Vector3(0f, -0.03f, 0f);
        outer.transform.localScale = new Vector3(12f, 1f, 12f);
        outer.GetComponent<MeshRenderer>().sharedMaterial = sand;

        // North wall (far side): gateway in the middle
        Prop(root, "Gateway", new Vector3(0f, 0f, 10.5f), 180f);
        foreach (float x in new[] { -14f, -10f, -6f, 6f, 10f, 14f }) Prop(root, "CourtyardWall", new Vector3(x, 0f, 10.5f), 180f);
        // South wall (near the camera): low, so it never hides the fight
        for (float x = -14f; x <= 14f; x += 4f) Prop(root, "CourtyardWallLow", new Vector3(x, 0f, -10.5f), 0f);
        // Side walls
        for (float z = -10f; z <= 10f; z += 4f)
        {
            Prop(root, "CourtyardWall", new Vector3(-15.5f, 0f, z), 90f);
            Prop(root, "CourtyardWall", new Vector3(15.5f, 0f, z), -90f);
        }
        // Corner towers
        foreach (float x in new[] { -15.5f, 15.5f })
            foreach (float z in new[] { -10.5f, 10.5f })
                Prop(root, "CornerTower", new Vector3(x, 0f, z), 0f);

        // Torches on the wall tops, banners beside the gate
        foreach (float x in new[] { -12f, -8f, 8f, 12f }) Prop(root, "Torch", new Vector3(x, 2f, 10.5f), 0f);
        foreach (float z in new[] { -4f, 4f })
        {
            Prop(root, "Torch", new Vector3(-15.5f, 2f, z), 0f);
            Prop(root, "Torch", new Vector3(15.5f, 2f, z), 0f);
        }
        Prop(root, "Banner", new Vector3(-5.6f, 2f, 10.5f), 180f);
        Prop(root, "Banner", new Vector3(5.6f, 2f, 10.5f), 0f);

        // Outside: palms and the wreck of a chariot
        Prop(root, "Palm", new Vector3(-19f, 0f, 13f), 20f);
        Prop(root, "Palm", new Vector3(-21.5f, 0f, 4f), 140f);
        Prop(root, "Palm", new Vector3(20f, 0f, 12.5f), 250f);
        Prop(root, "Palm", new Vector3(22f, 0f, -2f), 80f);
        Prop(root, "Palm", new Vector3(-20f, 0f, -12f), 300f);
        Prop(root, "CourtyardPillar", new Vector3(-4f, 0f, 13.5f), 0f);
        Prop(root, "CourtyardPillar", new Vector3(4f, 0f, 13.5f), 0f);
        Prop(root, "BrokenChariot", new Vector3(19.5f, 0f, -12f), 200f);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("GRUDGE: desert courtyard built. Save the scene to keep it.");
    }

    [MenuItem("Grudge/Courtyard/Remove desert courtyard")]
    static void Remove()
    {
        GameObject root = GameObject.Find("Courtyard");
        if (root != null) Undo.DestroyObjectImmediate(root);

        GameObject plane = GameObject.Find("Plane");
        Material oldGround = AssetDatabase.LoadAssetAtPath<Material>(OldGroundMat);
        if (plane != null && oldGround != null && plane.TryGetComponent(out MeshRenderer pr))
        {
            Undo.RecordObject(pr, "Restore floor");
            pr.sharedMaterial = oldGround;
        }
        foreach (string n in WallNames)
        {
            GameObject w = GameObject.Find(n);
            if (w != null && w.TryGetComponent(out MeshRenderer wr)) { Undo.RecordObject(wr, "Show wall"); wr.enabled = true; }
        }
        Light sun = Object.FindFirstObjectByType<Light>();
        if (sun != null && EditorPrefs.HasKey(LightPrefKey) && ColorUtility.TryParseHtmlString("#" + EditorPrefs.GetString(LightPrefKey), out Color c))
        {
            Undo.RecordObject(sun, "Restore light");
            sun.color = c;
            EditorPrefs.DeleteKey(LightPrefKey);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    static Material MakeMaterial(string matPath, string texPath, Vector2 tiling, TextureWrapMode wrap)
    {
        // Crisp pixel art: point filter, no compression
        var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (ti == null) { Debug.LogError("GRUDGE: missing " + texPath + ". Run Tools/VoxelGen/texgen.py first."); return null; }
        ti.filterMode = FilterMode.Point;
        ti.wrapMode = wrap;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = wrap == TextureWrapMode.Repeat;
        ti.maxTextureSize = 512;
        ti.SaveAndReimport();
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", tiling);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0f);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    static void Prop(GameObject root, string model, Vector3 pos, float yaw)
    {
        var go = new GameObject(model);
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.AddComponent<VoxelProp>().model = model;
    }
}
