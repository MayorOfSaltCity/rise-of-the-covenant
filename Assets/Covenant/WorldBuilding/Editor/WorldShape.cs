using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Covenant.WorldBuilding
{
    /// <summary>Accumulates flat-shaded geometry, one submesh per material, with UVs in metres.</summary>
    public sealed class WorldShape
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly Dictionary<string, List<int>> parts = new Dictionary<string, List<int>>();
        Matrix4x4 matrix = Matrix4x4.identity;
        internal WorldInteriorDesign Interior { get; set; }

        public void At(Vector3 position, float yaw, Action build)
        {
            var previous = matrix;
            matrix = previous * Matrix4x4.TRS(position, Quaternion.Euler(0, yaw, 0), Vector3.one);
            build();
            matrix = previous;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Winding is corrected so the face points along 'outward'.
        public void Face(string material, Vector3 outward, params Vector3[] points)
        {
            var p = points.Select(q => matrix.MultiplyPoint3x4(q)).ToArray();
            var normal = Vector3.zero;
            for (int i = 0; i < p.Length; i++) normal += Vector3.Cross(p[i], p[(i + 1) % p.Length]);
            if (normal.sqrMagnitude < 1e-8f) return;
            if (Vector3.Dot(normal, matrix.MultiplyVector(outward)) < 0) { Array.Reverse(p); normal = -normal; }
            normal.Normalize();
            var tangent = Vector3.Cross(normal, Vector3.up);
            tangent = tangent.sqrMagnitude < .01f ? Vector3.right : tangent.normalized;
            var bitangent = Vector3.Cross(tangent, normal);
            Add(material, p, p.Select(q => new Vector2(Vector3.Dot(q, tangent), Vector3.Dot(q, bitangent))).ToArray());
        }

        void Add(string material, Vector3[] p, Vector2[] uv)
        {
            if (!parts.TryGetValue(material, out var triangles)) parts[material] = triangles = new List<int>();
            int start = vertices.Count;
            vertices.AddRange(p);
            uvs.AddRange(uv);
            for (int i = 1; i + 1 < p.Length; i++) { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
        }

        /// <summary>Eight corners: bottom ring 0-3 then matching top ring 4-7.</summary>
        public void Hexa(string material, params Vector3[] c)
        {
            var centre = c.Aggregate(Vector3.zero, (a, b) => a + b) / 8;
            void Side(int a, int b, int d, int e) => Face(material, (c[a] + c[b] + c[d] + c[e]) / 4 - centre, c[a], c[b], c[d], c[e]);
            Side(0, 1, 2, 3); Side(4, 5, 6, 7);
            Side(0, 1, 5, 4); Side(1, 2, 6, 5); Side(2, 3, 7, 6); Side(3, 0, 4, 7);
        }

        /// <summary>Box given by the centre of its base.</summary>
        public void Box(string material, float x, float y, float z, float w, float h, float d) =>
            Taper(material, x, y, z, w, d, w, d, h);

        public void Taper(string material, float x, float y, float z, float w, float d, float topW, float topD, float h)
        {
            float a = w / 2, b = d / 2, c = topW / 2, e = topD / 2;
            Hexa(material,
                V(x - a, y, z - b), V(x + a, y, z - b), V(x + a, y, z + b), V(x - a, y, z + b),
                V(x - c, y + h, z - e), V(x + c, y + h, z - e), V(x + c, y + h, z + e), V(x - c, y + h, z + e));
        }

        /// <summary>A square beam between two points.</summary>
        public void Beam(string material, Vector3 from, Vector3 to, float thickness)
        {
            var axis = (to - from).normalized;
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized * (thickness / 2);
            var up = Vector3.Cross(side, axis).normalized * (thickness / 2);
            Hexa(material, from - side - up, from + side - up, from + side + up, from - side + up,
                to - side - up, to + side - up, to + side + up, to - side + up);
        }

        public void Prism(string material, float x, float y, float z, float radius, float topRadius, float height, int sides)
        {
            var centre = V(x, y + height / 2, z);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + .5f) * Mathf.PI * 2 / sides;
                var dir = V(Mathf.Sin(a), 0, Mathf.Cos(a));
                bottom[i] = V(x, y, z) + dir * radius;
                top[i] = V(x, y + height, z) + dir * topRadius;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                var mid = (bottom[i] + bottom[j] + top[i] + top[j]) / 4;
                Face(material, mid - centre, bottom[i], bottom[j], top[j], top[i]);
            }
            Face(material, Vector3.down, bottom);
            if (topRadius > 0) Face(material, Vector3.up, top);
        }

        public void Dome(string material, float x, float y, float z, float radius, float height, int sides = 20, int rings = 6)
        {
            var centre = V(x, y, z);
            Vector3 Point(int i, int r)
            {
                float a = i * Mathf.PI * 2 / sides, e = r * Mathf.PI / 2 / rings;
                return centre + V(Mathf.Sin(a) * Mathf.Cos(e) * radius, Mathf.Sin(e) * height, Mathf.Cos(a) * Mathf.Cos(e) * radius);
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < sides; i++)
                {
                    Vector3 a = Point(i, r), b = Point(i + 1, r), c = Point(i + 1, r + 1), d = Point(i, r + 1);
                    var outward = (a + b + c + d) / 4 - centre;
                    if (r == rings - 1) Face(material, outward, a, b, c);
                    else Face(material, outward, a, b, c, d);
                }
        }

        /// <summary>Pitched roof with its ridge along Z and triangular gable walls.</summary>
        public void Gable(string roof, string wall, float x, float y, float z, float w, float d, float rise, float eave = .5f)
        {
            float half = w / 2, over = half + eave, length = d / 2 + eave, drop = rise * eave / half, t = .18f;
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 low = V(x + side * over, y - drop, z), high = V(x, y + rise, z), back = V(0, 0, length), lift = V(0, t, 0);
                Hexa(roof, low - back, high - back, high + back, low + back,
                    low - back + lift, high - back + lift, high + back + lift, low + back + lift);
            }
            foreach (int end in new[] { -1, 1 })
                Face(wall, V(0, 0, end), V(x - half, y, z + end * d / 2), V(x + half, y, z + end * d / 2), V(x, y + rise, z + end * d / 2));
            Box("darktimber", x, y + rise + .05f, z, .25f, .22f, length * 2);
        }

        public void Hip(string roof, float x, float y, float z, float w, float d, float rise, float eave = .7f)
        {
            float a = w / 2 + eave, b = d / 2 + eave, ridge = Mathf.Max(0, b - a), ridgeX = Mathf.Max(0, a - b);
            Hexa(roof, V(x - a, y, z - b), V(x + a, y, z - b), V(x + a, y, z + b), V(x - a, y, z + b),
                V(x - ridgeX, y + rise, z - ridge), V(x + ridgeX, y + rise, z - ridge),
                V(x + ridgeX, y + rise, z + ridge), V(x - ridgeX, y + rise, z + ridge));
        }

        /// <summary>Walk-through arch spanning X, with a flat top.</summary>
        public void Arch(string material, float x, float y, float z, float span, float spring, float pier, float depth, float crown = 1.2f)
        {
            float r = span / 2, top = y + spring + r + crown, d = depth / 2;
            foreach (int side in new[] { -1, 1 })
                Box(material, x + side * (r + pier / 2), y, z, pier, spring + r + crown, depth);
            const int steps = 12;
            for (int i = 0; i < steps; i++)
            {
                float a0 = Mathf.PI * i / steps, a1 = Mathf.PI * (i + 1) / steps;
                float x0 = x - Mathf.Cos(a0) * r, x1 = x - Mathf.Cos(a1) * r;
                float y0 = y + spring + Mathf.Sin(a0) * r, y1 = y + spring + Mathf.Sin(a1) * r;
                Hexa(material, V(x0, y0, z - d), V(x1, y1, z - d), V(x1, y1, z + d), V(x0, y0, z + d),
                    V(x0, top, z - d), V(x1, top, z - d), V(x1, top, z + d), V(x0, top, z + d));
            }
        }

        /// <summary>Double-sided hanging cloth with 0-1 UVs, facing +Z.</summary>
        public void Banner(string material, float x, float y, float z, float w, float h)
        {
            Vector3 P(float px, float py, float pz) => matrix.MultiplyPoint3x4(V(px, py, pz));
            var uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            float l = x - w / 2, r = x + w / 2;
            Add(material, new[] { P(r, y - h, z + .02f), P(r, y, z + .02f), P(l, y, z + .02f), P(l, y - h, z + .02f) }, uv);
            Add(material, new[] { P(l, y - h, z - .02f), P(l, y, z - .02f), P(r, y, z - .02f), P(r, y - h, z - .02f) }, uv);
            Box("darktimber", x, y, z, w + .4f, .12f, .12f);
        }

        public Mesh ToMesh(string name, out string[] materials)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            materials = parts.Keys.ToArray();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = materials.Length;
            for (int i = 0; i < materials.Length; i++) mesh.SetTriangles(parts[materials[i]], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
