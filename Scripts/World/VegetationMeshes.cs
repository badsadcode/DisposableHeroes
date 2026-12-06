using System;
using System.Collections.Generic;
using Godot;

namespace DisposableHeroes.World;

/// <summary>
/// Handcrafted procedural low-poly mesh builders for tropical palms, broadleaf jungle trees,
/// ferns, bushes, grass tufts, and faceted boulders. Zero primitive smooth spheres.
/// </summary>
public static class VegetationMeshes
{
    private static ArrayMesh? _palmFrond;
    private static ArrayMesh? _fern;
    private static ArrayMesh? _grassTuft;
    private static ArrayMesh? _rock;
    private static readonly Dictionary<int, ArrayMesh> _canopyCache = new();

    /// <summary>
    /// Arched, V-folded, tapering low-poly palm frond extending along +Z from origin.
    /// UV.y goes 0 (stem) -> 1 (tip) to drive wind sway cleanly.
    /// </summary>
    public static ArrayMesh BuildPalmFrondMesh()
    {
        if (_palmFrond != null) return _palmFrond;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const int segs = 6;
        const float length = 2.45f;

        Vector3[] centerPts = new Vector3[segs + 1];
        Vector3[] leftPts = new Vector3[segs + 1];
        Vector3[] rightPts = new Vector3[segs + 1];

        for (int i = 0; i <= segs; i++)
        {
            float t = (float)i / segs;
            float z = t * length;
            // Graceful arch up then droop down at tip
            float y = MathF.Sin(t * MathF.PI * 0.85f) * 0.42f - t * t * 0.72f;
            // Taper width: narrow at stem, widest mid-frond, pointed tip
            float halfW = MathF.Sin(MathF.Pow(t, 0.65f) * MathF.PI) * 0.46f + (1f - t) * 0.05f;
            if (i == segs) halfW = 0.02f;
            // V-fold droop on leaf edges
            float droop = halfW * 0.42f;

            centerPts[i] = new Vector3(0f, y, z);
            leftPts[i] = new Vector3(-halfW, y - droop, z);
            rightPts[i] = new Vector3(halfW, y - droop, z);
        }

        for (int i = 0; i < segs; i++)
        {
            float v0 = (float)i / segs;
            float v1 = (float)(i + 1) / segs;

            // Left leaflet quad (2 triangles)
            AddQuad(st, leftPts[i], centerPts[i], centerPts[i + 1], leftPts[i + 1],
                new Vector2(0f, v0), new Vector2(0.5f, v0), new Vector2(0.5f, v1), new Vector2(0f, v1));
            // Right leaflet quad (2 triangles)
            AddQuad(st, centerPts[i], rightPts[i], rightPts[i + 1], centerPts[i + 1],
                new Vector2(0.5f, v0), new Vector2(1f, v0), new Vector2(1f, v1), new Vector2(0.5f, v1));
        }

        st.GenerateNormals();
        _palmFrond = st.Commit();
        return _palmFrond;
    }

    /// <summary>
    /// Tapered, subtly curved faceted bark trunk with clean UVs for tropical_bark_albedo.
    /// </summary>
    public static ArrayMesh BuildCurvedTrunkMesh(
        float height,
        float baseRadius,
        float topRadius,
        float leanX,
        float leanZ,
        int rings = 6,
        int sides = 7,
        bool flareBase = false)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var ringVerts = new Vector3[rings + 1, sides + 1];
        for (int r = 0; r <= rings; r++)
        {
            float t = (float)r / rings;
            float y = t * height;
            float curve = t * t;
            float cx = leanX * curve;
            float cz = leanZ * curve;
            float rad = Mathf.Lerp(baseRadius, topRadius, t);
            if (flareBase && r == 0) rad *= 1.55f;
            if (flareBase && r == 1) rad *= 1.15f;

            for (int s = 0; s <= sides; s++)
            {
                float ang = (float)s / sides * MathF.Tau;
                float rib = (flareBase && r == 0 && s % 2 == 0) ? 1.22f : 1.0f;
                ringVerts[r, s] = new Vector3(
                    cx + MathF.Cos(ang) * rad * rib,
                    y,
                    cz + MathF.Sin(ang) * rad * rib);
            }
        }

        for (int r = 0; r < rings; r++)
        {
            float v0 = (float)r / rings * (height / 2.2f);
            float v1 = (float)(r + 1) / rings * (height / 2.2f);
            for (int s = 0; s < sides; s++)
            {
                float u0 = (float)s / sides;
                float u1 = (float)(s + 1) / sides;
                AddQuad(st,
                    ringVerts[r, s], ringVerts[r, s + 1],
                    ringVerts[r + 1, s + 1], ringVerts[r + 1, s],
                    new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
            }
        }

        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>
    /// Irregular angular low-poly faceted foliage crown (displaced icosahedron with crisp low-poly planes).
    /// </summary>
    public static ArrayMesh BuildFacetedCanopyMesh(float radius, int seed)
    {
        int key = seed % 5;
        if (_canopyCache.TryGetValue(key, out var cached))
            return cached;

        var rng = new Random(700 + key * 89);
        // Start with subdivided octahedron / icosahedron vertices
        float phi = (1f + MathF.Sqrt(5f)) * 0.5f;
        var baseVerts = new List<Vector3>
        {
            new(-1, phi, 0), new(1, phi, 0), new(-1, -phi, 0), new(1, -phi, 0),
            new(0, -1, phi), new(0, 1, phi), new(0, -1, -phi), new(0, 1, -phi),
            new(phi, 0, -1), new(phi, 0, 1), new(-phi, 0, -1), new(-phi, 0, 1)
        };
        for (int i = 0; i < baseVerts.Count; i++)
            baseVerts[i] = baseVerts[i].Normalized();

        int[] faces =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        // 1 level of midpoint subdivision -> 80 crisp low-poly triangles
        var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>();
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 v0 = baseVerts[faces[i]];
            Vector3 v1 = baseVerts[faces[i + 1]];
            Vector3 v2 = baseVerts[faces[i + 2]];
            Vector3 m01 = (v0 + v1).Normalized();
            Vector3 m12 = (v1 + v2).Normalized();
            Vector3 m20 = (v2 + v0).Normalized();
            tris.Add((v0, m01, m20));
            tris.Add((v1, m12, m01));
            tris.Add((v2, m20, m12));
            tris.Add((m01, m12, m20));
        }

        // Deterministic organic perturbation per unique vertex direction
        Vector3 Perturb(Vector3 d)
        {
            float h = MathF.Sin(d.X * 4.3f + key) * MathF.Cos(d.Y * 3.7f - key) * MathF.Sin(d.Z * 5.1f + key * 2f);
            float r = radius * (0.84f + h * 0.24f);
            // Slightly broader horizontally than tall, like a real jungle canopy
            return new Vector3(d.X * r * 1.18f, d.Y * r * 0.78f, d.Z * r * 1.18f);
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        foreach (var (a, b, c) in tris)
        {
            Vector3 pa = Perturb(a);
            Vector3 pb = Perturb(b);
            Vector3 pc = Perturb(c);
            Vector3 n = (pb - pa).Cross(pc - pa).Normalized();
            if (n.Dot(pa) < 0f) n = -n;

            void Emit(Vector3 p)
            {
                st.SetNormal(n);
                // UV.y = 0 at underside -> 1 at sunlit upper canopy tips (drives both leaf gradient & gentle sway)
                float v = Mathf.Clamp((p.Y / (radius * 0.9f)) * 0.5f + 0.55f, 0.1f, 1.0f);
                float u = MathF.Atan2(p.X, p.Z) / MathF.Tau + 0.5f;
                st.SetUV(new Vector2(u, v));
                st.AddVertex(p);
            }
            Emit(pa); Emit(pb); Emit(pc);
        }

        var mesh = st.Commit();
        _canopyCache[key] = mesh;
        return mesh;
    }

    /// <summary>
    /// Radiating 6-frond tropical ground fern cluster.
    /// </summary>
    public static ArrayMesh BuildFernMesh()
    {
        if (_fern != null) return _fern;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const int fronds = 6;
        for (int f = 0; f < fronds; f++)
        {
            float ang = f * MathF.Tau / fronds + (f % 2 == 0 ? 0.14f : -0.11f);
            float len = 0.85f + (f % 3) * 0.14f;
            float lift = 0.28f + (f % 2) * 0.10f;
            var rot = Basis.FromEuler(new Vector3(0f, ang, 0f));

            Vector3 p0 = Vector3.Zero;
            Vector3 p1L = rot * new Vector3(-0.18f, lift * 0.85f, len * 0.42f);
            Vector3 p1R = rot * new Vector3(0.18f, lift * 0.85f, len * 0.42f);
            Vector3 p2L = rot * new Vector3(-0.12f, lift * 0.72f, len * 0.78f);
            Vector3 p2R = rot * new Vector3(0.12f, lift * 0.72f, len * 0.78f);
            Vector3 tip = rot * new Vector3(0f, lift * 0.25f, len);

            AddTri(st, p0, p1L, p1R, new Vector2(0.5f, 0f), new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.42f));
            AddQuad(st, p1L, p1R, p2R, p2L,
                new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.42f), new Vector2(0.8f, 0.78f), new Vector2(0.2f, 0.78f));
            AddTri(st, p2L, tip, p2R, new Vector2(0.2f, 0.78f), new Vector2(0.5f, 1.0f), new Vector2(0.8f, 0.78f));
        }

        st.GenerateNormals();
        _fern = st.Commit();
        return _fern;
    }

    /// <summary>
    /// 5-blade stylized tropical grass tuft with root-to-tip UV.y wind sway.
    /// </summary>
    public static ArrayMesh BuildGrassTuftMesh()
    {
        if (_grassTuft != null) return _grassTuft;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        const int blades = 5;
        for (int i = 0; i < blades; i++)
        {
            float ang = i * MathF.Tau / blades + 0.3f;
            float h = 0.42f + (i % 3) * 0.12f;
            float w = 0.085f;
            float bend = 0.16f + (i % 2) * 0.08f;
            var rot = Basis.FromEuler(new Vector3(0f, ang, 0f));

            Vector3 bL = rot * new Vector3(-w, 0f, 0.04f);
            Vector3 bR = rot * new Vector3(w, 0f, 0.04f);
            Vector3 mL = rot * new Vector3(-w * 0.55f, h * 0.55f, bend * 0.45f);
            Vector3 mR = rot * new Vector3(w * 0.55f, h * 0.55f, bend * 0.45f);
            Vector3 tip = rot * new Vector3(0f, h, bend);

            AddQuad(st, bL, bR, mR, mL,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.85f, 0.55f), new Vector2(0.15f, 0.55f));
            AddTri(st, mL, mR, tip, new Vector2(0.15f, 0.55f), new Vector2(0.85f, 0.55f), new Vector2(0.5f, 1f));
        }

        st.GenerateNormals();
        _grassTuft = st.Commit();
        return _grassTuft;
    }

    /// <summary>
    /// Faceted low-poly rock / pebble mesh.
    /// </summary>
    public static ArrayMesh BuildLowPolyRockMesh()
    {
        if (_rock != null) return _rock;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Chiseled 8-sided low-poly boulder
        var pts = new Vector3[]
        {
            new(0f, 0.48f, 0.04f),        // top
            new(0.52f, 0.20f, 0.18f),     // mid ring
            new(0.20f, 0.24f, 0.54f),
            new(-0.36f, 0.18f, 0.44f),
            new(-0.56f, 0.22f, -0.12f),
            new(-0.22f, 0.26f, -0.50f),
            new(0.38f, 0.19f, -0.42f),
            new(0.58f, -0.06f, 0.22f),    // base ring
            new(0.24f, -0.06f, 0.60f),
            new(-0.42f, -0.06f, 0.50f),
            new(-0.62f, -0.06f, -0.14f),
            new(-0.26f, -0.06f, -0.56f),
            new(0.44f, -0.06f, -0.48f)
        };

        for (int i = 0; i < 6; i++)
        {
            int next = (i + 1) % 6;
            // Outward-facing counter-clockwise winding so sunlit facets render cleanly
            AddFlatTri(st, pts[0], pts[1 + i], pts[1 + next]);
            AddFlatTri(st, pts[1 + i], pts[7 + i], pts[7 + next]);
            AddFlatTri(st, pts[1 + i], pts[7 + next], pts[1 + next]);
        }

        _rock = st.Commit();
        return _rock;
    }

    private static void AddTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        st.SetUV(ua); st.AddVertex(a);
        st.SetUV(ub); st.AddVertex(b);
        st.SetUV(uc); st.AddVertex(c);
    }

    private static void AddQuad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        AddTri(st, a, b, c, ua, ub, uc);
        AddTri(st, a, c, d, ua, uc, ud);
    }

    private static void AddFlatTri(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = (c - a).Cross(b - a).Normalized();
        if (n.Y < 0f) n = -n;
        st.SetNormal(n); st.SetUV(new Vector2(a.X + 0.5f, a.Z + 0.5f)); st.AddVertex(a);
        st.SetNormal(n); st.SetUV(new Vector2(b.X + 0.5f, b.Z + 0.5f)); st.AddVertex(b);
        st.SetNormal(n); st.SetUV(new Vector2(c.X + 0.5f, c.Z + 0.5f)); st.AddVertex(c);
    }
}
