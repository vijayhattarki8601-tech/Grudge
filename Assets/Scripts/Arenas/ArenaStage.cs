using UnityEngine;

// GRUDGE - Swaps what the arena looks like: floor, walls, props and light.
// Arena 1 is the courtyard placed in the scene; it is switched off (not deleted) while another arena is shown.
// The size and the wall colliders never change, so movement, spawns and the Nemesis's aim work the same everywhere.
// GameManager calls Show when the scene loads, and ArenaManager when the player taps an arrow on the main screen.
public class ArenaStage : MonoBehaviour
{
    static ArenaStage current;

    // What the scene looked like before anything was swapped
    GameObject courtyard, snow, built;
    MeshRenderer floor;
    Material sceneFloor;
    Light sun;
    Color sceneSunColor;
    float sceneSunIntensity;
    Material floorMat, outerMat;

    public static void Show(ArenaDef arena)
    {
        if (current == null)
        {
            current = new GameObject("ArenaStage").AddComponent<ArenaStage>();
            current.RememberScene();
        }
        current.Apply(arena);
    }

    void RememberScene()
    {
        courtyard = GameObject.Find("Courtyard");
        snow = GameObject.Find("ChristmasSnow");
        GameObject plane = GameObject.Find("Plane");
        if (plane != null) floor = plane.GetComponent<MeshRenderer>();
        if (floor != null) sceneFloor = floor.sharedMaterial;
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) { sceneSunColor = sun.color; sceneSunIntensity = sun.intensity; }
    }

    void Apply(ArenaDef arena)
    {
        if (built != null) Destroy(built);
        built = null;
        DestroyMaterials();

        bool scene = arena.look == ArenaDef.Look.SceneCourtyard;
        if (courtyard != null) courtyard.SetActive(scene);
        if (snow != null) snow.SetActive(scene);
        if (floor != null) floor.sharedMaterial = sceneFloor;
        if (sun != null)
        {
            sun.color = scene ? sceneSunColor : arena.sunColor;
            sun.intensity = scene ? sceneSunIntensity : arena.sunIntensity;
        }
        if (!scene) BuildRuins(arena);
        VoxelModel.Prewarm(arena.prewarmModels);
    }

    void OnDestroy()
    {
        DestroyMaterials();
        if (current == this) current = null;
    }

    void DestroyMaterials()
    {
        if (floorMat != null) Destroy(floorMat);
        if (outerMat != null) Destroy(outerMat);
        floorMat = outerMat = null;
    }

    // ================= Mossy ruins (Arena 2) =================
    void BuildRuins(ArenaDef arena)
    {
        built = new GameObject("MossyRuins");
        Transform root = built.transform;

        if (floor != null && sceneFloor != null)
        {
            // Copies of the scene's floor material, so the shader is sure to be in the web build
            floorMat = Textured(arena.floor, Vector2.one, TextureWrapMode.Clamp);
            floor.sharedMaterial = floorMat;

            outerMat = Textured(arena.outerGround, new Vector2(30f, 30f), TextureWrapMode.Repeat);
            GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(outer.GetComponent<Collider>());
            outer.name = "OuterGround";
            outer.transform.SetParent(root, false);
            outer.transform.position = new Vector3(0f, -0.03f, 0f);
            outer.transform.localScale = new Vector3(12f, 1f, 12f);
            outer.GetComponent<MeshRenderer>().sharedMaterial = outerMat;
        }

        // Far wall with the gate, a low near wall so it never hides the fight, and the side walls
        Prop("RuinGate", 0f, 10.5f, 180f);
        int n = 0;
        foreach (float x in new[] { -14f, -10f, -6f, 6f, 10f, 14f }) Prop(Wall(n++), x, 10.5f, 180f);
        for (float x = -14f; x <= 14f; x += 4f) Prop("RuinWallLow", x, -10.5f, 0f);
        for (float z = -10f; z <= 10f; z += 4f)
        {
            Prop(Wall(n), -15.5f, z, 90f);
            Prop(Wall(++n), 15.5f, z, -90f);
        }
        Prop("RuinTower", -16f, 11f, 180f);
        Prop("RuinTower", 16f, 11f, 90f);

        // Outside the walls only, so nothing blocks the fight
        Prop("RuinBrazier", -5.2f, 12.6f, 0f);
        Prop("RuinBrazier", 5.2f, 12.6f, 0f);
        Prop("RuinPillar", -9f, 13.5f, 0f);
        Prop("RuinPillar", 9.5f, 14f, 30f);
        Prop("RuinPillar", 18.5f, -3f, 0f);
        Prop("RuinPillar", -18.5f, -7f, 60f);
        Prop("JungleTree", -20f, 13f, 20f);
        Prop("JungleTree", -13f, 17f, 200f);
        Prop("JungleTree", 1f, 18f, 80f);
        Prop("JungleTree", 13f, 17f, 140f);
        Prop("JungleTree", 21f, 12f, 250f);
        Prop("JungleTree", -21f, 3f, 310f);
        Prop("JungleTree", 21.5f, 3f, 90f);
        Prop("JungleTree", -20.5f, -11f, 40f);
        Prop("JungleTree", 20.5f, -11f, 170f);
    }

    static string Wall(int i) => i % 2 == 0 ? "RuinWall" : "RuinWallB";

    Material Textured(Texture2D tex, Vector2 tiling, TextureWrapMode wrap)
    {
        var m = new Material(sceneFloor);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = wrap;
            m.SetTexture("_BaseMap", tex);
        }
        m.SetTextureScale("_BaseMap", tiling);
        return m;
    }

    void Prop(string model, float x, float z, float yaw)
    {
        Transform t = VoxelModel.Build(model, built.transform);
        if (t == null) return;
        t.localPosition = new Vector3(x, 0f, z);
        t.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }
}
