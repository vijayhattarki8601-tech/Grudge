using System.Collections.Generic;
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
    Material floorMat, outerMat, groundMat, waterMat;
    Mesh groundMesh, waterMesh;
    float waterSpeed;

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
        Clean();

        bool scene = arena.look == ArenaDef.Look.SceneCourtyard;
        if (courtyard != null) courtyard.SetActive(scene);
        if (snow != null) snow.SetActive(scene);
        if (floor != null) floor.sharedMaterial = sceneFloor;
        if (sun != null)
        {
            sun.color = scene ? sceneSunColor : arena.sunColor;
            sun.intensity = scene ? sceneSunIntensity : arena.sunIntensity;
        }
        if (!scene) BuildJungle(arena);
        VoxelModel.Prewarm(arena.prewarmModels);
    }

    // The river flows by sliding its texture. Unscaled time, so it also moves behind the menu and the end screen.
    void Update()
    {
        if (waterMat == null) return;
        waterMat.SetTextureOffset("_BaseMap", new Vector2(0f, Mathf.Repeat(Time.unscaledTime * waterSpeed / WaterTile, 1f)));
    }

    void OnDestroy()
    {
        Clean();
        if (current == this) current = null;
    }

    void Clean()
    {
        foreach (Object o in new Object[] { floorMat, outerMat, groundMat, waterMat, groundMesh, waterMesh })
            if (o != null) Destroy(o);
        floorMat = outerMat = groundMat = waterMat = null;
        groundMesh = waterMesh = null;
    }

    // ================= Jungle (Arena 2) =================
    // A mossy stone square: the river runs along the left and far sides, rows of trees along the right and near sides.

    // The river's path. The banks are painted into the surroundings picture on the same path, so keep these the
    // same as in Tools/VoxelGen/arena2gen.py.
    const float RiverX = -20.9f, RiverZ = 15.8f, RiverBend = 4f;
    const float WaterWidth = 4f, WaterTile = 16f;              // metres covered by one water tile
    static readonly Rect Surroundings = new Rect(-48f, -16f, 96f, 48f);

    void BuildJungle(ArenaDef arena)
    {
        built = new GameObject("Jungle");

        if (floor != null && sceneFloor != null)
        {
            // Copies of the scene's floor material, so the shader is sure to be in the web build
            floorMat = Textured(arena.floor, Vector2.one, TextureWrapMode.Clamp);
            floor.sharedMaterial = floorMat;

            outerMat = Textured(arena.outerGround, new Vector2(15f, 15f), TextureWrapMode.Repeat);
            GameObject outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(outer.GetComponent<Collider>());
            outer.name = "OuterGround";
            outer.transform.SetParent(built.transform, false);
            outer.transform.position = new Vector3(0f, -0.09f, 0f);
            outer.transform.localScale = new Vector3(12f, 1f, 12f);
            outer.GetComponent<MeshRenderer>().sharedMaterial = outerMat;

            groundMat = Textured(arena.surroundings, Vector2.one, TextureWrapMode.Clamp);
            groundMesh = GroundMesh();
            Flat("Surroundings", groundMesh, groundMat, -0.05f);

            waterMat = Textured(arena.water, Vector2.one, TextureWrapMode.Repeat);
            waterSpeed = arena.waterSpeed;
            waterMesh = WaterMesh();
            Flat("Water", waterMesh, waterMat, -0.02f);
        }

        // Four straight walls and a tower on each corner. The near wall is low so it never hides the fight.
        int n = 0;
        for (float x = -14f; x <= 14f; x += 4f)
        {
            Prop(Wall(n++), x, 10.5f, 180f);
            Prop("RuinWallLow", x, -10.5f, 0f);
        }
        for (float z = -10f; z <= 10f; z += 4f)
        {
            Prop(Wall(n), -15.5f, z, 90f);
            Prop(Wall(++n), 15.5f, z, -90f);
        }
        foreach (float x in new[] { -16f, 16f })
        {
            Prop("RuinTower", x, 11f, 180f);
            Prop("RuinTower", x, -11f, 0f);
        }

        // Everything below is outside the walls, so nothing blocks the fight.
        // Trees in straight rows, every second row shifted: right side, then near side
        n = 0;
        for (float z = 9.6f; z > -16f; z -= 3.4f)
        {
            Tree(n++, 19.4f, z);
            Tree(n++, 22.9f, z - 1.6f);
            if (z > -4f) Tree(n++, 26.4f, z);
        }
        for (float x = -14.4f; x < 17f; x += 3.4f) Tree(n++, x, -13.1f);

        River("RiverRock", -12.5f, 15.1f, 0f);
        River("RiverRock", 2.6f, 16.7f, 180f);
        River("RiverRock", 13.5f, 14.9f, 0f);
        River("RiverRock", -21.7f, 6.2f, 90f);
        River("RiverRock", -20.1f, 0.4f, 270f);
        River("RiverRock", -21.5f, -5.6f, 90f);
        River("LilyPads", -5.4f, 17.6f, 0f);
        River("LilyPads", 8.2f, 13.9f, 200f);
        River("LilyPads", 20.5f, 17.4f, 90f);
        River("LilyPads", -22.6f, 3f, 60f);
        River("LilyPads", -19.2f, -3f, 150f);
        n = 0;
        foreach (float x in new[] { -9.4f, -3.2f, 5.3f, 6.6f, 11.6f, 16.8f, 18.1f, 24.4f }) Prop("Reeds", x, 12.75f, 70f * n++);
        foreach (float x in new[] { -14.2f, -7.6f, 0.4f, 10.4f, 15.3f, 22f }) Prop("Reeds", x, 18.8f, 70f * n++);
        foreach (float z in new[] { 8.1f, 2.4f, -1.2f, -6.8f }) Prop("Reeds", -17.9f, z, 70f * n++);
    }

    void Tree(int i, float x, float z) => Prop(i % 2 == 0 ? "JungleTree" : "JungleTreeB", x, z, i * 77f);

    // Things that sit in the water, a little lower than the ground
    void River(string model, float x, float z, float yaw) => Prop(model, x, z, yaw, -0.03f);

    void Flat(string objectName, Mesh mesh, Material mat, float y)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(built.transform, false);
        go.transform.localPosition = new Vector3(0f, y, 0f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Mesh GroundMesh()
    {
        Rect r = Surroundings;
        var m = new Mesh { name = "Surroundings" };
        m.vertices = new[]
        {
            new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMin, 0f, r.yMax),
            new Vector3(r.xMax, 0f, r.yMax), new Vector3(r.xMax, 0f, r.yMin)
        };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateBounds();
        return m;
    }

    // A ribbon along the river's path: up the left side, round the bend, then along the far side.
    static Mesh WaterMesh()
    {
        const int BendSteps = 16;
        float cx = RiverX + RiverBend, cz = RiverZ - RiverBend;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var norms = new List<Vector3>();
        var tris = new List<int>();

        // 'left' points to the left bank when looking along the path; 'along' is metres from the start of the bend
        void Cut(Vector3 middle, Vector3 left, float along)
        {
            int i = verts.Count;
            verts.Add(middle + left * (WaterWidth * 0.5f));
            verts.Add(middle - left * (WaterWidth * 0.5f));
            uvs.Add(new Vector2(0f, along / WaterTile));
            uvs.Add(new Vector2(1f, along / WaterTile));
            norms.Add(Vector3.up);
            norms.Add(Vector3.up);
            if (i > 0) tris.AddRange(new[] { i - 2, i, i + 1, i - 2, i + 1, i - 1 });
        }

        Cut(new Vector3(RiverX, 0f, Surroundings.yMin), Vector3.left, Surroundings.yMin - cz);
        for (int i = 0; i <= BendSteps; i++)
        {
            float a = i * Mathf.PI * 0.5f / BendSteps;
            var left = new Vector3(-Mathf.Cos(a), 0f, Mathf.Sin(a));
            Cut(new Vector3(cx, 0f, cz) + left * RiverBend, left, a * RiverBend);
        }
        Cut(new Vector3(Surroundings.xMax, 0f, RiverZ), Vector3.forward, RiverBend * Mathf.PI * 0.5f + Surroundings.xMax - cx);

        var m = new Mesh { name = "Water" };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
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

    void Prop(string model, float x, float z, float yaw, float y = 0f)
    {
        Transform t = VoxelModel.Build(model, built.transform);
        if (t == null) return;
        t.localPosition = new Vector3(x, y, z);
        t.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }
}
