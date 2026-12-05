using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberLeaf
{
    internal sealed class GuildEvidenceModels : IDisposable
    {
        private readonly int layer;
        private Material specimenPaint;
        private readonly Shader shader;
        private readonly Mesh boxMesh;
        private readonly Mesh roundMesh;
        private readonly Dictionary<int, Material> palette = new Dictionary<int, Material>();
        private readonly List<UnityEngine.Object> resources = new List<UnityEngine.Object>();

        internal GuildEvidenceModels(int layer)
        {
            this.layer = layer;
            shader = Shader.Find("Standard") ?? Shader.Find("Diffuse");
            boxMesh = PrimitiveMesh(PrimitiveType.Cube);
            roundMesh = PrimitiveMesh(PrimitiveType.Cylinder);
        }

        internal void AddTabletop(Transform parent, Vector3 position, Vector2 dimensions)
        {
            Material wood = TexturedMaterial("Дерево для осмотра", false, false);
            for (int i = 0; i < 6; i++)
            {
                float depth = dimensions.y / 6;
                Vector3 at = position + new Vector3(0, 0, (i - 2.5f) * depth);
                Box(parent, "Доска", at, new Vector3(dimensions.x, .085f, depth - .015f), wood);
            }
        }

        internal void AddCloth(Transform parent, Vector3 position, Vector2 size, bool sample)
        {
            const int columns = 30, rows = 18;
            var vertices = new Vector3[(columns + 1) * (rows + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[columns * rows * 6];
            int write = 0;
            for (int row = 0; row <= rows; row++)
            for (int column = 0; column <= columns; column++)
            {
                float u = (float)column / columns;
                float v = (float)row / rows;
                int index = row * (columns + 1) + column;
                float x = (u - .5f) * size.x;
                float z = (v - .5f) * size.y;
                float edge = Mathf.Pow(Mathf.Max(Mathf.Abs(u - .5f), Mathf.Abs(v - .5f)) * 2, 5);
                float fold = Mathf.Sin(z * 10 + x * 2.3f) * (.006f + edge * .018f);
                vertices[index] = position + new Vector3(x + Mathf.Sin(v * 19) * .023f * edge,
                    .012f + fold, z + Mathf.Sin(u * 29) * .028f * edge);
                uv[index] = new Vector2(u, v);
                if (column == columns || row == rows) continue;
                int next = index + columns + 1;
                triangles[write++] = index;
                triangles[write++] = next;
                triangles[write++] = index + 1;
                triangles[write++] = index + 1;
                triangles[write++] = next;
                triangles[write++] = next + 1;
            }
            var mesh = MakeMesh("Ткань", vertices, triangles, uv);
            Piece(parent, sample ? "Сукно образцов" : "Платок для улик", mesh,
                TexturedMaterial(sample ? "Сукно" : "Платок", true, sample));
        }

        internal Transform Build(Transform parent, GuildProof proof, int slot, GuildProof.Variant variant)
        {
            Transform item = Group(parent, proof.name);
            switch (proof.kind)
            {
                case GuildProof.Kind.Trophy when proof.stamp is 508 or 522 or 533:
                    HuntSpecimen(item, proof.stamp, variant);
                    break;
                case GuildProof.Kind.Herbs:
                case GuildProof.Kind.Trophy: PaintedSpecimen(item, proof.kind, variant); break;
                case GuildProof.Kind.StoneSamples: StoneSample(item, variant); break;
                case GuildProof.Kind.FirBranches: FirBranch(item, variant); break;
                default: Receipt(item, proof.stamp, slot, variant); break;
            }
            return item;
        }

        private void HuntSpecimen(Transform parent, int stamp, GuildProof.Variant variant)
        {
            const int rings = 10, sides = 8;
            float bend = stamp == 508 ? .82f : stamp == 522 ? .58f : .18f;
            if (variant == GuildProof.Variant.WrongKind) bend = -bend;
            float length = variant == GuildProof.Variant.WrongCount ? .63f : 1;
            var vertices = new Vector3[(rings + 1) * sides + 2];
            var triangles = new int[(rings + 1) * sides * 6];
            int write = 0;
            for (int ring = 0; ring <= rings; ring++)
            {
                float t = length * ring / rings;
                float radius = Mathf.Lerp(stamp == 533 ? .27f : .18f, .008f, t);
                Vector3 center = new Vector3(bend * (t * t - .4f), .23f, -.56f + 1.12f * t);
                if (ring == 0 || ring == rings) vertices[vertices.Length - (ring == 0 ? 2 : 1)] = center;
                for (int s = 0; s < sides; s++)
                {
                    float angle = 2 * Mathf.PI * s / sides;
                    int i = ring * sides + s, next = ring * sides + (s + 1) % sides;
                    vertices[i] = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                    if (ring == rings) continue;
                    triangles[write++] = i; triangles[write++] = next; triangles[write++] = i + sides;
                    triangles[write++] = next; triangles[write++] = next + sides; triangles[write++] = i + sides;
                }
            }
            for (int s = 0; s < sides; s++)
            {
                int next = (s + 1) % sides;
                triangles[write++] = vertices.Length - 2; triangles[write++] = next; triangles[write++] = s;
                triangles[write++] = vertices.Length - 1; triangles[write++] = rings * sides + s; triangles[write++] = rings * sides + next;
            }
            int shade = stamp == 508 ? 0xDCC49B : stamp == 522 ? 0x60444D : 0x78766A;
            if (variant == GuildProof.Variant.WrongKind)
                shade = stamp == 508 ? 0x644834 : stamp == 522 ? 0xDAC9AD : 0xB5784A;
            Piece(parent, "Охотничий трофей", MakeMesh("Трофей", vertices, triangles), ColorMaterial(shade));
        }

        private void PaintedSpecimen(Transform parent, GuildProof.Kind kind, GuildProof.Variant variant)
        {
            if (specimenPaint == null)
            {
                specimenPaint = new Material(Resources.Load<Shader>("Guild/SpecimenInk"));
                specimenPaint.mainTexture = Resources.Load<Texture2D>("Guild/Specimens");
                resources.Add(specimenPaint);
            }
            bool herb = kind == GuildProof.Kind.Herbs;
            bool mirrored = !herb && variant == GuildProof.Variant.WrongCount;
            bool broken = herb && variant == GuildProof.Variant.WrongCount;
            float u0 = variant == GuildProof.Variant.WrongKind ? .5f : 0;
            float v0 = herb ? .5f : 0;
            const int divisions = 12;
            const int stride = divisions + 1;
            var vertices = new Vector3[stride * stride];
            var coords = new Vector2[vertices.Length];
            var faces = new int[divisions * divisions * 6];
            int write = 0;
            for (int j = 0; j <= divisions; j++)
            for (int i = 0; i <= divisions; i++)
            {
                float u = i / (float)divisions;
                float v = j / (float)divisions;
                if (broken) v *= .54f + .18f * u;
                int a = j * stride + i;
                vertices[a] = new Vector3((u - .5f) * 1.64f,
                    .035f + Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI) * (herb ? .08f : .17f), (v - .5f) * 1.64f);
                coords[a] = new Vector2(u0 + Mathf.Lerp(.003f, .497f, mirrored ? 1 - u : u),
                    v0 + Mathf.Lerp(.003f, .497f, v));
                if (j == divisions || i == divisions) continue;
                faces[write++] = a;
                faces[write++] = a + stride;
                faces[write++] = a + 1;
                faces[write++] = a + 1;
                faces[write++] = a + stride;
                faces[write++] = a + stride + 1;
            }
            Piece(parent, herb ? "Гербарный лист" : "Орочий трофей", MakeMesh("Рельеф", vertices, faces, coords), specimenPaint);
        }

        private void FirBranch(Transform parent, GuildProof.Variant variant)
        {
            bool pine = variant == GuildProof.Variant.WrongKind;
            bool snapped = variant == GuildProof.Variant.WrongCount;
            var wood = ColorMaterial(0x775337);
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            Vector3 basePoint = new Vector3(-.09f, .12f, -.72f);
            Vector3 crown = new Vector3(.09f, .18f, .68f);

            void Shoot(Vector3 start, Vector3 end, float bareBase, float radius)
            {
                Rod(parent, "Побег", start, end, radius, wood);
                Vector3 axis = (end - start).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
                int rows = Mathf.Max(3, Mathf.RoundToInt(Vector3.Distance(start, end) * (pine ? 8 : 21)));
                for (int row = 0; row < rows; row++)
                {
                    float t = Mathf.Lerp(bareBase, .96f, row / (float)(rows - 1));
                    Vector3 origin = Vector3.Lerp(start, end, t);
                    for (int j = 0; j < (pine ? 2 : 4); j++)
                    {
                        // Pine needles grow in long pairs. The spruce has short needles all around its shoot.
                        float angle = pine ? (row % 2) * Mathf.PI + (j == 0 ? -.26f : .26f) :
                            row * .68f + j * Mathf.PI * .5f;
                        Vector3 radial = side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle) * .55f;
                        float length = (pine ? .30f : .15f) * Mathf.Lerp(1, .66f, t);
                        Vector3 tip = origin + (radial + axis * .65f).normalized * length;
                        Vector3 direction = (tip - origin).normalized;
                        Vector3 width = Vector3.Cross(direction, Vector3.up).normalized * (pine ? .010f : .016f);
                        Vector3 ridge = Vector3.Cross(width.normalized, direction) * .012f;
                        int index = vertices.Count;
                        vertices.Add(origin - width);
                        vertices.Add(origin + width);
                        vertices.Add(origin + ridge);
                        vertices.Add(tip);
                        faces.Add(index); faces.Add(index + 2); faces.Add(index + 3);
                        faces.Add(index + 2); faces.Add(index + 1); faces.Add(index + 3);
                        faces.Add(index + 1); faces.Add(index); faces.Add(index + 3);
                    }
                }
            }

            Vector3 end = snapped ? Vector3.Lerp(basePoint, crown, .66f) : crown;
            Shoot(basePoint, end, .19f, .028f);
            for (int pair = 0; pair < (snapped ? 3 : 4); pair++)
            for (int side = -1; side <= 1; side += 2)
            {
                float t = .23f + pair * .16f + side * .015f;
                Vector3 joint = Vector3.Lerp(basePoint, crown, t);
                float span = .40f - pair * .077f;
                Shoot(joint, joint + new Vector3(side * span, .04f + pair * .008f, span * .82f), .04f, .015f);
            }
            if (snapped)
                Rod(parent, "Светлый надлом", end, end + new Vector3(-.014f, .014f, .035f), .027f, ColorMaterial(0xE5BA89));
            else
                Rod(parent, "Верхушечная почка", end, end + new Vector3(.006f, .008f, .057f), .021f, ColorMaterial(0xAB723D));
            Piece(parent, "Хвоя", MakeMesh("Хвоинки", vertices.ToArray(), faces.ToArray()),
                ColorMaterial(pine ? 0x829653 : 0x32705A));
        }

        private void StoneSample(Transform parent, GuildProof.Variant variant)
        {
            string asset = variant == GuildProof.Variant.WrongKind ? "MosaicPorousStone" :
                variant == GuildProof.Variant.WrongCount ? "MosaicChippedStone" : "MosaicStone";
            var model = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Guild/" + asset), parent, false);
            foreach (Transform piece in model.GetComponentsInChildren<Transform>()) piece.gameObject.layer = layer;
        }

        private void Receipt(Transform item, int stamp, int slot, GuildProof.Variant variant)
        {
            Material paper = ColorMaterial(0xEDCAA0);
            Material ink = ColorMaterial(0x947C62);
            Material wax = ColorMaterial(slot == 0 ? 0x822C31 : 0x456963);
            Material imprint = ColorMaterial(slot == 0 ? 0xE4A86D : 0xB7CFB1);
            Box(item, "Бумага", new Vector3(0,.015f,0), new Vector3(1.13f,.026f,1.37f), paper);
            for (int i = 0; i < 4; i++)
            {
                float length = i == 3 ? .48f : .79f - (stamp + i) % 4 * .045f;
                Box(item, "Чернила", new Vector3(-.43f + length * .5f, .036f, .41f - i * .105f),
                    new Vector3(length,.007f,.018f), ink);
            }
            Vector3 at = new Vector3(.115f,.064f,-.34f);
            Part(item, "Воск", roundMesh, at, new Vector3(.51f,.030f,.49f), wax);
            int symbol = (stamp + 2 * slot + (variant == GuildProof.Variant.Genuine ? 0 : 1)) % 4;
            switch (symbol)
            {
                case 0:
                    Mark(item, at, imprint, new Vector2(-.15f,0), new Vector2(0,.14f), new Vector2(.15f,0),
                        new Vector2(0,-.14f), new Vector2(-.15f,0));
                    break;
                case 1:
                    Mark(item, at, imprint, new Vector2(-.13f,-.085f), new Vector2(0,.14f), new Vector2(.13f,-.085f),
                        new Vector2(-.13f,-.085f));
                    break;
                case 2:
                    Mark(item, at, imprint, new Vector2(-.12f,.1f), new Vector2(.12f,-.1f));
                    Mark(item, at, imprint, new Vector2(-.12f,-.1f), new Vector2(.12f,.1f));
                    break;
                default:
                    Mark(item, at, imprint, new Vector2(-.135f,-.1f), new Vector2(-.135f,.1f), new Vector2(.135f,.1f),
                        new Vector2(.135f,-.1f), new Vector2(-.135f,-.1f));
                    break;
            }
        }

        private void Mark(Transform item, Vector3 origin, Material ink, params Vector2[] design)
        {
            for (int i = 1; i < design.Length; i++)
                Rod(item, "Оттиск", origin + new Vector3(design[i-1].x,.035f,design[i-1].y),
                    origin + new Vector3(design[i].x,.035f,design[i].y), .017f, ink);
        }

        private Mesh MakeMesh(string name, Vector3[] vertices, int[] triangles, Vector2[] uv = null)
        {
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            if (uv != null) mesh.uv = uv;
            mesh.RecalculateNormals();
            resources.Add(mesh);
            return mesh;
        }

        private void Rod(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material material)
        {
            Vector3 delta = b - a;
            Transform rod = Part(parent, name, roundMesh, (a + b) * .5f, new Vector3(radius * 2, delta.magnitude * .5f, radius * 2), material);
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
        }

        private void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
            => Part(parent, name, boxMesh, position, size, material);

        private Transform Part(Transform parent, string name, Mesh mesh, Vector3 position, Vector3 size, Material material)
        {
            Transform part = Piece(parent, name, mesh, material);
            part.localPosition = position;
            part.localScale = size;
            return part;
        }

        private Transform Piece(Transform parent, string name, Mesh mesh, Material material)
        {
            Transform part = Group(parent, name);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private Transform Group(Transform parent, string name)
        {
            var obj = new GameObject(name) { layer = layer };
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            Mesh mesh = obj.GetComponent<MeshFilter>().sharedMesh;
            obj.SetActive(false);
            UnityEngine.Object.Destroy(obj);
            return mesh;
        }

        private Material ColorMaterial(int rgb)
        {
            if (palette.TryGetValue(rgb, out Material found)) return found;
            var mat = new Material(shader) { color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255) };
            mat.SetFloat("_Glossiness", .17f);
            resources.Add(mat);
            palette.Add(rgb, mat);
            return mat;
        }

        private Material TexturedMaterial(string name, bool cloth, bool reference)
        {
            const int size = 192;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = name, wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x,y), Mathf.Min(size - 1 - x,size - 1 - y));
                Color color;
                if (cloth)
                {
                    Color clothColor = reference ? new Color32(91, 65, 51, 255) : new Color32(220, 184, 140, 255);
                    Color stitch = reference ? new Color32(182, 125, 68, 255) : new Color32(137, 87, 68, 255);
                    bool border = edge == 6 || edge == 11 || (edge > 6 && edge < 11 && (x + y) % 4 < 2);
                    color = border ? stitch : clothColor;
                    color *= .96f + (x % 3 == 0 ? .022f : 0) + (y % 3 == 0 ? .025f : 0);
                }
                else
                {
                    float grain = Mathf.PerlinNoise(x * .018f, y * .23f) * .28f + Mathf.PerlinNoise(x * .038f, y * .51f) * .10f;
                    color = (Color)new Color32(107, 67, 43, 255) * (.85f + grain);
                }
                pixels[y * size + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            var material = new Material(shader) { name = name, mainTexture = texture };
            material.SetFloat("_Glossiness", .12f);
            resources.Add(texture);
            resources.Add(material);
            return material;
        }

        public void Dispose()
        {
            foreach (UnityEngine.Object item in resources) UnityEngine.Object.Destroy(item);
        }
    }
}
