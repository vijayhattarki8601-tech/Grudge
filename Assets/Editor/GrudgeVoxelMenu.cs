using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// GRUDGE - One-click menu to try the voxel art, and to undo it.
// Grudge > Voxels > Apply character skins     (Player in the open scene + Chaser, Gunner, Nemesis prefabs)
// Grudge > Voxels > Remove character skins    (back to the primitives)
// Grudge > Voxels > Add arena dressing        (banners, torches, rubble, chariot; move them freely)
public static class GrudgeVoxelMenu
{
    static readonly (string path, string model, float height)[] Prefabs =
    {
        ("Assets/Prefab/Chaser.prefab", "KauravaSwordsman", 1.7f),
        ("Assets/Prefab/Gunner.prefab", "KauravaArcher", 1.7f),
        ("Assets/Prefab/Nemesis.prefab", "Duryodhana", 3.2f),
    };

    const string PlayerBullet = "Assets/Prefab/Bullet.prefab";
    const string EnemyBullet = "Assets/Prefab/EnemyBullet.prefab";

    static void SetArrow(string path, string model, float length, Color glow)
    {
        GameObject b = PrefabUtility.LoadPrefabContents(path);
        VoxelArrow a = b.GetComponent<VoxelArrow>();
        if (a == null) a = b.AddComponent<VoxelArrow>();
        a.model = model;
        a.length = length;
        a.glow = glow;
        PrefabUtility.SaveAsPrefabAsset(b, path);
        PrefabUtility.UnloadPrefabContents(b);
    }

    [MenuItem("Grudge/Voxels/Apply character skins")]
    static void Apply()
    {
        foreach (var p in Prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(p.path);
            VoxelSkin skin = root.GetComponent<VoxelSkin>();
            if (skin == null) skin = root.AddComponent<VoxelSkin>();
            skin.model = p.model;
            skin.height = p.height;
            PrefabUtility.SaveAsPrefabAsset(root, p.path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        // Arrows instead of balls: cyan for Arjuna, red for the Kaurava archers
        SetArrow(PlayerBullet, "ArrowPlayer", 0.72f, new Color32(0x8F, 0xE3, 0xFF, 0xFF));
        SetArrow(EnemyBullet, "ArrowRed", 0.65f, new Color32(0xFF, 0x3D, 0x5A, 0xFF));
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            VoxelSkin skin = player.GetComponent<VoxelSkin>();
            if (skin == null) skin = Undo.AddComponent<VoxelSkin>(player);
            skin.model = "Arjuna";
            skin.height = 1.8f;
            EditorSceneManager.MarkSceneDirty(player.scene);
        }
        Debug.Log("GRUDGE: voxel skins applied. Press Play to see them. Save the scene to keep the Player's skin.");
    }

    [MenuItem("Grudge/Voxels/Remove character skins")]
    static void Remove()
    {
        foreach (var p in Prefabs)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(p.path);
            VoxelSkin skin = root.GetComponent<VoxelSkin>();
            if (skin != null) Object.DestroyImmediate(skin);
            PrefabUtility.SaveAsPrefabAsset(root, p.path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        foreach (string path in new[] { PlayerBullet, EnemyBullet })
        {
            GameObject b = PrefabUtility.LoadPrefabContents(path);
            VoxelArrow a = b.GetComponent<VoxelArrow>();
            if (a != null) Object.DestroyImmediate(a);
            PrefabUtility.SaveAsPrefabAsset(b, path);
            PrefabUtility.UnloadPrefabContents(b);
        }
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && player.GetComponent<VoxelSkin>() != null)
        {
            Undo.DestroyObjectImmediate(player.GetComponent<VoxelSkin>());
            EditorSceneManager.MarkSceneDirty(player.scene);
        }
        Debug.Log("GRUDGE: voxel skins removed.");
    }

    [MenuItem("Grudge/Voxels/Add arena dressing")]
    static void AddDressing()
    {
        GameObject old = GameObject.Find("ArenaDressing");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("ArenaDressing");
        Undo.RegisterCreatedObjectUndo(root, "Add arena dressing");

        // Banners on the four corners of the walls
        Prop(root, "Banner", new Vector3(-15.5f, 2f, 10.5f), 0f);
        Prop(root, "Banner", new Vector3(15.5f, 2f, 10.5f), 180f);
        Prop(root, "Banner", new Vector3(-15.5f, 2f, -10.5f), 0f);
        Prop(root, "Banner", new Vector3(15.5f, 2f, -10.5f), 180f);
        // Torches along the far wall and the side walls
        Prop(root, "Torch", new Vector3(-8f, 2f, 10.5f), 0f);
        Prop(root, "Torch", new Vector3(0f, 2f, 10.5f), 0f);
        Prop(root, "Torch", new Vector3(8f, 2f, 10.5f), 0f);
        Prop(root, "Torch", new Vector3(-15.5f, 2f, 0f), 0f);
        Prop(root, "Torch", new Vector3(15.5f, 2f, 0f), 0f);
        // Battlefield leftovers: low and small, so they never hide bullets or enemies
        Prop(root, "Rubble", new Vector3(-9f, 0f, -5f), 20f);
        Prop(root, "Rubble", new Vector3(10f, 0f, 4f), 200f);
        Prop(root, "ArrowsInGround", new Vector3(5f, 0f, -7.5f), 0f);
        Prop(root, "ArrowsInGround", new Vector3(-12f, 0f, 7f), 90f);
        Prop(root, "ChariotWheel", new Vector3(12.5f, 0f, -8.2f), 70f, 0.8f);
        // Outside the walls
        Prop(root, "BrokenChariot", new Vector3(-19f, 0f, 6f), 30f);
        Prop(root, "BrokenChariot", new Vector3(19.5f, 0f, -3f), 200f);

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    static void Prop(GameObject root, string model, Vector3 pos, float yaw, float scale = 1f)
    {
        var go = new GameObject(model);
        go.transform.SetParent(root.transform, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (model == "ChariotWheel") go.transform.rotation = Quaternion.Euler(-90f, yaw, 0f);   // lying flat
        var p = go.AddComponent<VoxelProp>();
        p.model = model;
        p.scale = scale;
    }
}
