using System.Collections.Generic;
using UnityEngine;

public static class HeartMesh
{
    static Mesh cached;

    public static Mesh Get()
    {
        if (cached != null)
            return cached;

        cached = Build();
        cached.name = "HeartMesh";
        cached.hideFlags = HideFlags.DontSave;
        return cached;
    }

    static Vector2 HeartPoint(float t)
    {
        float s = Mathf.Sin(t);
        float c = Mathf.Cos(t);
        float x = 16f * s * s * s;
        float y = 13f * c - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
        return new Vector2(x, y);
    }

    static Mesh Build()
    {
        const int ring = 64;
        const int slices = 7;
        const float depth = 0.42f;

        var raw = new Vector2[ring];
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < ring; i++)
        {
            float t = (i / (float)ring) * Mathf.PI * 2f;
            raw[i] = HeartPoint(t);
            minX = Mathf.Min(minX, raw[i].x);
            maxX = Mathf.Max(maxX, raw[i].x);
            minY = Mathf.Min(minY, raw[i].y);
            maxY = Mathf.Max(maxY, raw[i].y);
        }

        float cx = (minX + maxX) * 0.5f;
        float cy = (minY + maxY) * 0.5f;
        float scale = 1f / Mathf.Max(maxX - minX, maxY - minY);

        for (int i = 0; i < ring; i++)
            raw[i] = new Vector2((raw[i].x - cx) * scale, (raw[i].y - cy) * scale);

        var verts = new List<Vector3>(ring * slices);
        var uvs = new List<Vector2>(ring * slices);
        var tris = new List<int>();

        for (int s = 0; s < slices; s++)
        {
            float u = s / (slices - 1f);
            float z = Mathf.Lerp(-depth, depth, u);
            float n = (z / depth);
            float plump = Mathf.Sqrt(Mathf.Max(0.08f, 1f - n * n));

            for (int i = 0; i < ring; i++)
            {
                Vector2 p = raw[i] * plump;
                verts.Add(new Vector3(p.x, p.y, z));
                uvs.Add(new Vector2(i / (float)ring, u));
            }
        }

        for (int s = 0; s < slices - 1; s++)
        {
            int a = s * ring;
            int b = (s + 1) * ring;
            for (int i = 0; i < ring; i++)
            {
                int n = (i + 1) % ring;
                tris.Add(a + i);
                tris.Add(b + i);
                tris.Add(a + n);
                tris.Add(a + n);
                tris.Add(b + i);
                tris.Add(b + n);
            }
        }

        int frontCenter = verts.Count;
        verts.Add(new Vector3(0f, 0.02f, depth));
        uvs.Add(new Vector2(0.5f, 1f));
        int front = (slices - 1) * ring;
        for (int i = 0; i < ring; i++)
        {
            int n = (i + 1) % ring;
            tris.Add(frontCenter);
            tris.Add(front + i);
            tris.Add(front + n);
        }

        int backCenter = verts.Count;
        verts.Add(new Vector3(0f, 0.02f, -depth));
        uvs.Add(new Vector2(0.5f, 0f));
        for (int i = 0; i < ring; i++)
        {
            int n = (i + 1) % ring;
            tris.Add(backCenter);
            tris.Add(i);
            tris.Add(n);
        }

        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }
}
