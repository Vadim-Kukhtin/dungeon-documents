using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        private const string SceneryMeshes = "Группы отрисовки зала";
        private const string SceneryAsset = GeneratedPath + "/Hall Scenery.asset";
        private const float SceneryCell = 3f;
        private const string DeskBatches = "Собранные детали журнала и звонка";
        private const string DeskMeshAsset = GeneratedPath + "/Desk Details.asset";

        public static void UpdateDeskBatching()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var hall = GameObject.Find("Зал гильдии · 3D").transform;
            BakeDeskDetails(hall);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
        }

        private static void BakeDeskDetails(Transform hall)
        {
            Transform props = hall.Find("Стойка администратора/Предметы на стойке · Blender");
            if (props.Find(DeskBatches)) return;
            var groups = new Dictionary<(string, Material), List<MeshFilter>>();
            foreach (var filter in props.GetComponentsInChildren<MeshFilter>())
            {
                string family = filter.name.Split('.')[0];
                if (family is not ("Brown ink script" or "Column amount" or "Ledger ruling" or "Margin ruling"
                    or "Layered paper fore-edge" or "Layered paper outer edge" or "Bell rim engraving")) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!renderer || !renderer.enabled || !filter.sharedMesh || filter.sharedMesh.subMeshCount != 1
                    || renderer.sharedMaterials.Length != 1) continue;
                var key = (family, renderer.sharedMaterial);
                if (!groups.TryGetValue(key, out var parts)) groups.Add(key, parts = new());
                parts.Add(filter);
            }

            // Keep the new renderers under the original prop so the gaze outline can select the book and bell separately.
            Transform grouped = Group(props, DeskBatches);
            int count = 0, batchCount = 0;
            foreach (var entry in groups)
            {
                var parts = entry.Value;
                if (parts.Count < 2) continue;
                Transform batch = Group(grouped, entry.Key.Item1);
                var sources = new CombineInstance[parts.Count];
                int vertices = 0;
                for (int i = 0; i < parts.Count; i++)
                {
                    sources[i] = new CombineInstance { mesh = parts[i].sharedMesh,
                        transform = batch.worldToLocalMatrix * parts[i].transform.localToWorldMatrix };
                    vertices += parts[i].sharedMesh.vertexCount;
                }
                var mesh = new Mesh { name = batch.name,
                    indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.CombineMeshes(sources);
                if (mesh.vertexCount != vertices)
                    throw new System.InvalidOperationException("Incomplete reception mesh batch: " + batch.name);
                if (batchCount++ == 0) AssetDatabase.CreateAsset(mesh, DeskMeshAsset);
                else AssetDatabase.AddObjectToAsset(mesh, DeskMeshAsset);
                batch.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = batch.gameObject.AddComponent<MeshRenderer>();
                var original = parts[0].GetComponent<MeshRenderer>();
                renderer.sharedMaterial = original.sharedMaterial;
                renderer.shadowCastingMode = original.shadowCastingMode;
                renderer.receiveShadows = original.receiveShadows;
                foreach (var part in parts)
                {
                    var source = part.GetComponent<MeshRenderer>();
                    source.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(source);
                }
                count += parts.Count;
            }
            if (batchCount == 0) throw new System.InvalidOperationException("Reception detail meshes were not found.");
            Debug.Log($"Reception desk: combined {count} detail renderers into {batchCount} meshes.");
        }

        public static void UpdateSceneryBatching()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Transform hall = GameObject.Find("Зал гильдии · 3D").transform;
            if (hall.Find(SceneryMeshes)) return;
            BakeSceneryMeshes(hall);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
        }

        private static void BakeSceneryMeshes(Transform hall)
        {
            string[] scenery = { "Дубовый пол", "Стены и окна", "Вход в гильдию", "Восточная стена", "Деревянный потолок",
                "Ковры и мозаика", "Архив", "Камин", "Скамья и сундуки", "Стол посетителей", "Чайный столик", "Растения" };
            Transform entrance = hall.Find("Вход в гильдию");
            Transform leftDoor = entrance.Find("Левая створка"), rightDoor = entrance.Find("Правая створка");
            Transform fire = hall.Find("Камин/Огонь");
            Transform combined = Group(hall, SceneryMeshes);
            bool firstAsset = true;
            foreach (string name in scenery)
            {
                var batches = new Dictionary<(Material, Vector3Int, int, ShadowCastingMode, bool), List<MeshRenderer>>();
                foreach (var part in hall.Find(name).GetComponentsInChildren<MeshRenderer>())
                {
                    Transform item = part.transform;
                    Material material = part.sharedMaterial;
                    if (!material || material.shader.name != "Standard" || material.renderQueue > 2500 ||
                        item.IsChildOf(leftDoor) || item.IsChildOf(rightDoor) || item.IsChildOf(fire)) continue;

                    // These renderers stay in the authored scene so their transforms and colliders remain addressable.
                    var flags = GameObjectUtility.GetStaticEditorFlags(item.gameObject);
                    GameObjectUtility.SetStaticEditorFlags(item.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                    if (!part.enabled || part.sharedMaterials.Length != 1 || !part.TryGetComponent(out MeshFilter filter) ||
                        !filter.sharedMesh || !filter.sharedMesh.isReadable || filter.sharedMesh.subMeshCount != 1 ||
                        item.localToWorldMatrix.determinant <= 0 || part.bounds.size.sqrMagnitude > 18f) continue;

                    Vector3Int cell = Vector3Int.FloorToInt(part.bounds.center / SceneryCell);
                    var key = (material, cell, item.gameObject.layer, part.shadowCastingMode, part.receiveShadows);
                    if (!batches.TryGetValue(key, out var group)) batches.Add(key, group = new());
                    group.Add(part);
                }

                Transform section = Group(combined, name);
                foreach (var entry in batches)
                {
                    List<MeshRenderer> group = entry.Value;
                    if (group.Count < 2) continue;
                    var (material, cell, layer, casts, receives) = entry.Key;
                    Transform batch = Group(section, material.name + " · " + cell);
                    batch.position = (Vector3)cell * SceneryCell + Vector3.one * (SceneryCell * .5f);
                    batch.gameObject.layer = layer;

                    var sources = new CombineInstance[group.Count];
                    int vertices = 0;
                    for (int i = 0; i < group.Count; i++)
                    {
                        Mesh mesh = group[i].GetComponent<MeshFilter>().sharedMesh;
                        sources[i] = new CombineInstance { mesh = mesh,
                            transform = batch.worldToLocalMatrix * group[i].localToWorldMatrix };
                        vertices += mesh.vertexCount;
                    }
                    var output = new Mesh { name = name + " / " + batch.name,
                        indexFormat = vertices > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    output.CombineMeshes(sources);
                    if (firstAsset)
                    {
                        AssetDatabase.CreateAsset(output, SceneryAsset);
                        firstAsset = false;
                    }
                    else AssetDatabase.AddObjectToAsset(output, SceneryAsset);
                    batch.gameObject.AddComponent<MeshFilter>().sharedMesh = output;
                    MeshRenderer renderer = batch.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = casts;
                    renderer.receiveShadows = receives;
                    foreach (MeshRenderer part in group) part.enabled = false;
                }
            }
        }
    }
}
