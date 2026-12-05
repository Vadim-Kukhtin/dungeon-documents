using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        public static void UpdateMissionOffice()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Transform hall = GameObject.Find("Зал гильдии · 3D").transform;
            Transform retiredDrawer = hall.Find("Ящик для заявок");
            if (retiredDrawer) Object.DestroyImmediate(retiredDrawer.gameObject);
            BuildMissionOffice(hall);
            BuildPaperColliders(hall);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildMissionOffice(Transform hall)
        {
            AddOfficeProp(hall, "Доска заявок", "MissionBoard", new Vector3(6.35f, 0, .90f), 90);
            AddOfficeProp(hall, "Корзина для бумаг", "MissionBasket", new Vector3(7.00f, .012f, 2.56f), 12);
        }

        private static void AddOfficeProp(Transform hall, string name, string asset, Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Guild/Resources/Guild/" + asset + ".fbx");
            if (!prefab) throw new System.IO.FileNotFoundException("Import the Blender model for " + name);
            Transform root = hall.Find(name);
            if (!root) root = Group(hall, name, position);
            else
            {
                // Replace the generated furniture children without rebuilding the hall.
                for (int i = root.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(root.GetChild(i).gameObject);
            }
            root.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            PrefabUtility.InstantiatePrefab(prefab, root);
        }
    }
}
