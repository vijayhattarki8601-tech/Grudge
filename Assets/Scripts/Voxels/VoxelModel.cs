using System;
using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Loads a voxel model (Assets/Resources/Voxels/<name>.json, made by Tools/VoxelGen/voxelgen.py)
// and builds it as a small hierarchy: one child per part (legs, torso, head, arms...), each with its
// pivot at the joint so VoxelSkin can swing it. All models share ONE material and ONE palette texture,
// so they cost very little in a WebGL build.
public static class VoxelModel
{
    [Serializable] public class Part { public string name; public string parent; public float[] pivot; public int[] voxels; }
    [Serializable] public class Data { public string name; public float voxelSize; public string[] palette; public Part[] parts; }

    static readonly Dictionary<string, Data> dataCache = new Dictionary<string, Data>();
    static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
    static Material sharedMat;
    static Texture2D paletteTex;
    static int paletteCount;      // how many colours are in the texture so far
    const int PaletteSize = 64;   // room to grow; the generators use 63

    public static Data Load(string name)
    {
        if (dataCache.TryGetValue(name, out Data d)) return d;
        TextAsset ta = Resources.Load<TextAsset>("Voxels/" + name);
        if (ta == null) { Debug.LogWarning("VoxelModel: no Resources/Voxels/" + name + ".json"); return null; }
        d = JsonUtility.FromJson<Data>(ta.text);
        dataCache[name] = d;
        return d;
    }

    // Height of the model in its own units (voxels * voxelSize), from the ground up.
    public static float Height(Data d)
    {
        int maxY = 0;
        foreach (Part p in d.parts)
            for (int i = 1; i < p.voxels.Length; i += 4) maxY = Mathf.Max(maxY, p.voxels[i] + 1);
        return maxY * d.voxelSize;
    }

    public static Material SharedMaterial(Data d)
    {
        if (sharedMat != null)
        {
            // Newer models can carry extra colours at the end of the palette: add them to the texture.
            if (d.palette != null && d.palette.Length > paletteCount && paletteTex != null) FillPalette(d);
            return sharedMat;
        }

        paletteTex = new Texture2D(PaletteSize, 1, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "VoxelPalette"
        };
        FillPalette(d);

        // Prefer the material asset (keeps the shader in WebGL builds); fall back to URP Lit.
        Material template = Resources.Load<Material>("Voxels/M_Voxel");
        sharedMat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        sharedMat.name = "M_Voxel (runtime)";
        sharedMat.SetTexture("_BaseMap", paletteTex);
        sharedMat.SetColor("_BaseColor", Color.white);
        sharedMat.SetFloat("_Smoothness", 0.1f);
        sharedMat.EnableKeyword("_EMISSION");
        sharedMat.SetColor("_EmissionColor", Color.black);
        return sharedMat;
    }

    // Loads models and builds their meshes ahead of time, so the first spawn doesn't stall a frame.
    public static void Prewarm(params string[] names)
    {
        foreach (string name in names)
        {
            Data d = Load(name);
            if (d == null) continue;
            SharedMaterial(d);
            foreach (Part p in d.parts) GetMesh(d, p);
        }
    }

    static void FillPalette(Data d)
    {
        var cols = new Color[PaletteSize];
        for (int i = 0; i < PaletteSize; i++)
        {
            cols[i] = Color.magenta;
            if (d.palette != null && i < d.palette.Length) ColorUtility.TryParseHtmlString(d.palette[i], out cols[i]);
        }
        paletteTex.SetPixels(cols);
        paletteTex.Apply();
        paletteCount = d.palette != null ? d.palette.Length : 0;
    }

    // Builds the model under 'parent'. Returns the root and a lookup of parts by name.
    public static Transform Build(string name, Transform parent, Dictionary<string, Transform> partsOut = null)
    {
        Data d = Load(name);
        if (d == null) return null;
        Material mat = SharedMaterial(d);

        var root = new GameObject("Voxel_" + name).transform;
        root.SetParent(parent, false);

        var made = new Dictionary<string, Transform>();
        var pivots = new Dictionary<string, Vector3>();
        foreach (Part p in d.parts) pivots[p.name] = PivotOf(p);

        foreach (Part p in d.parts)
        {
            var go = new GameObject(p.name);
            Transform t = go.transform;
            Transform parentT = !string.IsNullOrEmpty(p.parent) && made.ContainsKey(p.parent) ? made[p.parent] : root;
            Vector3 parentPivot = parentT == root ? Vector3.zero : pivots[p.parent];
            t.SetParent(parentT, false);
            t.localPosition = (pivots[p.name] - parentPivot) * d.voxelSize;

            go.AddComponent<MeshFilter>().sharedMesh = GetMesh(d, p);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            made[p.name] = t;
        }
        if (partsOut != null) foreach (var kv in made) partsOut[kv.Key] = kv.Value;
        return root;
    }

    static Vector3 PivotOf(Part p) =>
        p.pivot != null && p.pivot.Length == 3 ? new Vector3(p.pivot[0], p.pivot[1], p.pivot[2]) : Vector3.zero;

    static readonly Vector3Int[] Dirs =
    {
        new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
        new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
    };

    // One quad per visible face (faces between two voxels of the same part are skipped).
    static Mesh GetMesh(Data d, Part p)
    {
        string key = d.name + "/" + p.name;
        if (meshCache.TryGetValue(key, out Mesh cached)) return cached;

        var occ = new Dictionary<Vector3Int, int>();
        for (int i = 0; i + 3 < p.voxels.Length; i += 4)
            occ[new Vector3Int(p.voxels[i], p.voxels[i + 1], p.voxels[i + 2])] = p.voxels[i + 3];

        Vector3 pivot = PivotOf(p);
        float s = d.voxelSize;
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        foreach (var kv in occ)
        {
            Vector3Int v = kv.Key;
            Vector2 uv = new Vector2((kv.Value + 0.5f) / PaletteSize, 0.5f);
            foreach (Vector3Int dir in Dirs)
            {
                if (occ.ContainsKey(v + dir)) continue;
                Vector3 n = dir;
                // Two axes spanning the face
                Vector3 a = dir.x != 0 ? Vector3.up : Vector3.right;
                Vector3 b = Vector3.Cross(n, a);
                Vector3 c = (Vector3)v + new Vector3(0.5f, 0.5f, 0.5f) + n * 0.5f;
                int start = verts.Count;
                Vector3[] corners = { c - a * 0.5f - b * 0.5f, c + a * 0.5f - b * 0.5f, c + a * 0.5f + b * 0.5f, c - a * 0.5f + b * 0.5f };
                foreach (Vector3 corner in corners)
                {
                    verts.Add((corner - pivot) * s);
                    norms.Add(n);
                    uvs.Add(uv);
                }
                // Winding so the face points along n (Unity's front face normal = Cross(b - a, c - a))
                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
            }
        }

        var mesh = new Mesh { name = key };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        meshCache[key] = mesh;
        return mesh;
    }
}
