using System.Collections.Generic;
using UnityEngine;

// GRUDGE - Builds the flat ring that marks where something is about to spawn.
// The middle is a real hole (no triangles), so the floor shows through it.
// Submesh 0 = the main band, submesh 1 = the thin brighter lines on both edges.
// Used by WaveSpawner (enemy spawns) and NemesisDirector (Nemesis spawn).
public static class SpawnRing
{
    static readonly Dictionary<Vector3, Mesh> meshes = new Dictionary<Vector3, Mesh>();

    public static GameObject Create(string name, Vector3 floorPos, float outerRadius, float innerRadius,
                                    float edgeWidth, Color bandColor, Color edgeColor)
    {
        // Borrow a primitive so we get the project's default URP material, then swap in the ring mesh.
        GameObject m = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(m.GetComponent<Collider>());
        m.name = name;
        m.transform.position = floorPos;
        m.transform.rotation = Quaternion.identity;
        m.transform.localScale = Vector3.one;

        m.GetComponent<MeshFilter>().sharedMesh = GetMesh(outerRadius, innerRadius, edgeWidth);

        Renderer r = m.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        Material band = r.material;
        band.color = bandColor;
        Material edge = new Material(band);
        edge.color = edgeColor;
        r.materials = new[] { band, edge };
        return m;
    }

    static Mesh GetMesh(float outerRadius, float innerRadius, float edgeWidth)
    {
        float outer = Mathf.Max(0.01f, outerRadius);
        float inner = Mathf.Clamp(innerRadius, 0f, outer - 0.01f);
        float e = Mathf.Clamp(edgeWidth, 0f, (outer - inner) * 0.4f);
        var key = new Vector3(outer, inner, e);
        if (meshes.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        const int segs = 64;
        float[] radii = { inner, inner + e, outer - e, outer };
        var verts = new List<Vector3>();
        for (int c = 0; c < radii.Length; c++)
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                verts.Add(new Vector3(Mathf.Cos(a) * radii[c], 0f, Mathf.Sin(a) * radii[c]));
            }

        var bandTris = new List<int>();
        var edgeTris = new List<int>();
        AddStrip(bandTris, 1, 2, segs);
        AddStrip(edgeTris, 0, 1, segs);
        AddStrip(edgeTris, 2, 3, segs);

        var mesh = new Mesh { name = "SpawnRing" };
        mesh.SetVertices(verts);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(bandTris, 0);
        mesh.SetTriangles(edgeTris, 1);
        var normals = new Vector3[verts.Count];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        meshes[key] = mesh;
        return mesh;
    }

    // Triangles joining circle "a" to circle "b", facing up.
    static void AddStrip(List<int> tris, int a, int b, int segs)
    {
        for (int i = 0; i < segs; i++)
        {
            int n = (i + 1) % segs;
            int a0 = a * segs + i, a1 = a * segs + n;
            int b0 = b * segs + i, b1 = b * segs + n;
            tris.Add(a0); tris.Add(b1); tris.Add(b0);
            tris.Add(a0); tris.Add(a1); tris.Add(b1);
        }
    }
}
