using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberLeaf.Editor
{
    public sealed partial class HallBuilder
    {
        public static void UpdatePaperColliders()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            BuildPaperColliders(GameObject.Find("Зал гильдии · 3D").transform);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildPaperColliders(Transform hall)
        {
            foreach (Transform section in hall)
            {
                if (section.name == "Дубовый пол")
                {
                    var floor = section.Find("Коллизия пола").GetComponent<BoxCollider>();
                    GuildPaperSurfaces.AddFloorCollider(floor);
                }
                else if (section.name != "Освещение" && section.name != SceneryMeshes)
                    GuildPaperSurfaces.AddMeshColliders(section, section.Find("Предметы на стойке · Blender/" + DeskBatches));
            }
        }
    }
}
