using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private readonly Dictionary<Vector4, Mesh> blocks = new Dictionary<Vector4, Mesh>();
        private Mesh meshLibrary;
        private int meshCount;

        private static Transform Group(Transform parent, string name, Vector3 position = default)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            return obj.transform;
        }

        private Transform Block(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            float chamfer = .028f, bool solid = false)
        {
            Transform obj = Group(parent, name, position);
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh = BlockMesh(size, chamfer);
            obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (solid) obj.gameObject.AddComponent<BoxCollider>().size = size;
            return obj;
        }

        private Mesh BlockMesh(Vector3 size, float chamfer)
        {
            float radius = Mathf.Min(chamfer, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .22f);
            var key = new Vector4(size.x, size.y, size.z, radius);
            if (blocks.TryGetValue(key, out Mesh cached)) return cached;
            Vector3 half = size / 2;
            Vector3 inset = half - Vector3.one * radius;
            var vertices = new List<Vector3>(96);
            var triangles = new List<int>(132);
            var uv = new List<Vector2>(96);
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3;
                int c = (a + 2) % 3;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 center = axes[a] * (sign * half[a]);
                    Vector3 u = axes[b] * inset[b];
                    Vector3 v = axes[c] * inset[c];
                    Face(vertices, triangles, uv, center - u - v, center + u - v, center + u + v, center - u + v);
                }
            }
            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3;
                int c = (a + 2) % 3;
                for (int sb = -1; sb <= 1; sb += 2)
                for (int sc = -1; sc <= 1; sc += 2)
                {
                    Vector3 first = axes[b] * (sb * half[b]) + axes[c] * (sc * inset[c]);
                    Vector3 second = axes[b] * (sb * inset[b]) + axes[c] * (sc * half[c]);
                    Vector3 length = axes[a] * inset[a];
                    Face(vertices, triangles, uv, first - length, first + length, second + length, second - length);
                }
            }
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Face(vertices, triangles, uv, new Vector3(sx * half.x, sy * inset.y, sz * inset.z),
                    new Vector3(sx * inset.x, sy * half.y, sz * inset.z), new Vector3(sx * inset.x, sy * inset.y, sz * half.z));
            }
            var mesh = new Mesh { name = "Деталь " + ++meshCount };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            SaveMesh(mesh);
            blocks.Add(key, mesh);
            return mesh;
        }

        private void SaveMesh(Mesh mesh)
        {
            if (meshLibrary == null)
            {
                meshLibrary = mesh;
                AssetDatabase.CreateAsset(meshLibrary, GeneratedPath + "/Hall Geometry.asset");
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, meshLibrary);
            }
        }

        private static void Face(List<Vector3> vertices, List<int> triangles, List<Vector2> uv, params Vector3[] points)
        {
            Vector3 normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
            bool reverse = Vector3.Dot(normal, points[0]) < 0;
            int start = vertices.Count;
            Vector3 absolute = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            foreach (Vector3 point in points)
            {
                vertices.Add(point);
                if (absolute.y >= absolute.x && absolute.y >= absolute.z)
                    uv.Add(new Vector2(point.x * .48f, point.z * .91f));
                else if (absolute.z >= absolute.x)
                    uv.Add(new Vector2(point.x * .48f, point.y * .91f));
                else
                    uv.Add(new Vector2(point.z * .48f, point.y * .91f));
            }
            for (int i = 1; i < points.Length - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + (reverse ? i + 1 : i));
                triangles.Add(start + (reverse ? i : i + 1));
            }
        }

        private Transform Beam(Transform parent, string label, Vector3 start, Vector3 end, float width, float depth, Material material)
        {
            Vector3 delta = end - start;
            Transform beam = Block(parent, label, (start + end) / 2, new Vector3(width, delta.magnitude + .012f, depth), material, .018f);
            beam.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            return beam;
        }

        private static Transform Solid(Transform parent, string label, PrimitiveType shape, Vector3 position, Vector3 size, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(shape);
            obj.name = label;
            ObjectDestroyCollider(obj);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<MeshRenderer>().sharedMaterial = material;
            return obj.transform;
        }

        private static void ObjectDestroyCollider(GameObject obj)
        {
            Collider collider = obj.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
        }

        private MeshRenderer PanelShape(Transform parent, string label, float z, Material material, params Vector2[] points)
        {
            Transform obj = Group(parent, label, Vector3.forward * z);
            var vertices = new Vector3[points.Length];
            var triangles = new int[(points.Length - 2) * 3];
            for (int i = 0; i < points.Length; i++)
                vertices[i] = points[i];
            bool reverse = Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]).z > 0;
            for (int i = 1; i < points.Length - 1; i++)
            {
                int offset = (i - 1) * 3;
                triangles[offset] = 0;
                triangles[offset + 1] = reverse ? i + 1 : i;
                triangles[offset + 2] = reverse ? i : i + 1;
            }
            var mesh = new Mesh { name = label + " " + ++meshCount, vertices = vertices, triangles = triangles, uv = points };
            mesh.RecalculateNormals();
            SaveMesh(mesh);
            obj.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = obj.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static void ColliderBox(Transform parent, string label, Vector3 position, Vector3 size)
        {
            Group(parent, label, position).gameObject.AddComponent<BoxCollider>().size = size;
        }

        private void BuildFloor(Transform root)
        {
            Block(root, "Каменный цоколь", new Vector3(0, -.48f, .19f), new Vector3(15.50f, .66f, 11.10f), floorEdge, .11f);
            Block(root, "Дубовая рама пола", new Vector3(0, -.18f, .19f), new Vector3(15.57f, .16f, 11.14f), trimWood, .06f);
            Block(root, "Линия латунного канта", new Vector3(0, -.245f, .19f), new Vector3(15.51f, .031f, 11.16f), patina, .008f);
            Block(root, "Основание под досками", new Vector3(0, -.095f, .19f), new Vector3(15.23f, .12f, 10.88f), darkWood, .027f);
            ColliderBox(root, "Коллизия пола", new Vector3(0, -.16f, .19f), new Vector3(15.45f, .32f, 11.01f));

            const float left = -7.53f;
            const float right = 7.53f;
            for (int row = 0; row < 23; row++)
            {
                float x = left;
                float z = -5.05f + row * .468f;
                bool first = true;
                while (x < right - .07f)
                {
                    float length = Mathf.Min(first ? 1.2f + row % 4 * .57f : Range(2.33f, 3.96f), right - x);
                    if (right - x - length < .46f) length = right - x;
                    first = false;
                    Block(root, "Половица", new Vector3(x + length / 2, -.041f + Range(-.002f, .002f), z),
                        new Vector3(length - .014f, .081f, .456f), boards[random.Next(boards.Length)], .013f);
                    if (row % 2 == 0 && length > .8f)
                    {
                        for (int n = 0; n < 2; n++)
                            Block(root, "Гвоздь", new Vector3(x + .115f, .002f, z + (n == 0 ? -.15f : .15f)), new Vector3(.039f, .009f, .033f), iron, .003f);
                    }
                    x += length;
                }
            }
            foreach (float x in new[] { -7.63f, 7.63f })
                Block(root, "Продольная обвязка", new Vector3(x, -.033f, .13f), new Vector3(.18f, .105f, 10.73f), honeyWood, .024f);
            Block(root, "Порог", new Vector3(0, -.022f, -5.35f), new Vector3(15.34f, .14f, .24f), honeyWood, .034f);
        }

        private GuildDaylight LightHall(Transform root)
        {
            Light key = Group(root, "Солнце в высоком окне").gameObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = Shade(0xFFF0CE);
            key.intensity = 1.12f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .70f;
            key.shadowBias = .095f;
            key.shadowNormalBias = .32f;
            key.transform.rotation = Quaternion.Euler(33, 155, 0);
            Light fill = Group(root, "Отражённый свет").gameObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = Shade(0xB4C9EA);
            fill.intensity = .56f;
            fill.transform.rotation = Quaternion.Euler(28, 36, 0);
            roomLights.Add(Point(root, "Свет у стойки", new Vector3(-1.28f, 2.36f, 2.9f), 0xFFBD73, 1.65f, 5));
            roomLights.Add(Point(root, "Тёплый свет в центре", new Vector3(.60f, 2.92f, -.66f), 0xFFD6A0, 1.25f, 6.5f));
            Light[] daylightSources =
            {
                Point(root, "Свет из левого окна", new Vector3(-5.66f, 2.55f, -.85f), 0xDBE4C3, 1.6f, 5.4f),
                Point(root, "Дневной свет от входа", new Vector3(.16f, 2.3f, -4.70f), 0xE1E2BF, 1.10f, 4.5f)
            };
            GuildDaylight cycle = root.gameObject.AddComponent<GuildDaylight>();
            cycle.Configure(key, fill, daylightSources, roomLights.ToArray(), honeyWindowPanes.ToArray(),
                blueWindowPanes.ToArray(), courtyardSky, candle);
            return cycle;
        }

        private static Light Point(Transform parent, string label, Vector3 position, int tint, float power, float radius)
        {
            Light light = Group(parent, label, position).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Shade(tint);
            light.intensity = power;
            light.range = radius;
            return light;
        }
    }
}
