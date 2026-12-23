using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace TowerDefense.Tests
{
    internal static class CityTestScene
    {
        internal static Scene Open()
        {
            var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/Tower-Defense/Levels/Level1.asset");
            var scene = EditorSceneManager.OpenPreviewScene("Assets/Tower-Defense/Scenes/Level.unity");
            try
            {
                PrefabUtility.InstantiatePrefab(level.campaignAssets.city.gameObject, scene);
                return scene;
            }
            catch
            {
                EditorSceneManager.ClosePreviewScene(scene);
                throw;
            }
        }
    }
}
