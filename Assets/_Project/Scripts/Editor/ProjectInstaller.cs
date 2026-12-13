// 工程安装器：生成主场景并写入构建列表，避免手写场景 YAML
// @trace PLAT-001
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine;

namespace Pz.EditorTools
{
    public static class ProjectInstaller
    {
        private const string SceneDir = "Assets/_Project/Scenes";
        private const string ScenePath = SceneDir + "/Main.unity";

        [MenuItem("PZ/1. 生成主场景并加入构建列表", false, 1)]
        public static void BuildMainScene()
        {
            if (!Directory.Exists(SceneDir))
            {
                Directory.CreateDirectory(SceneDir);
                AssetDatabase.Refresh();
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("GameRoot");
            root.AddComponent<Pz.Game.GameBootstrap>();

            // 认证对象独立于 GameRoot：世界生成要等它把状态置为 Authenticated/Offline
            var auth = new GameObject("[Auth]");
            auth.AddComponent<Pz.Game.AuthClient>();
            auth.AddComponent<Pz.Game.LoginScreen>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();

            Debug.Log("[PZ] 主场景已生成并写入构建列表: " + ScenePath);
            Debug.Log("[PZ] 直接按 Play 即可，场景内容由 GameBootstrap 在运行时生成");
        }

        [MenuItem("PZ/2. 检查工程设置", false, 2)]
        public static void CheckProject()
        {
            Debug.Log("=== PZ 工程自检 ===");
            Debug.Log("Unity 版本: " + Application.unityVersion);
            Debug.Log("渲染管线: " + (GraphicsSettings.currentRenderPipeline == null ? "Built-in（符合 M1 方案）" : GraphicsSettings.currentRenderPipeline.GetType().Name));
            Debug.Log("色彩空间: " + PlayerSettings.colorSpace);
            Debug.Log("API 兼容级别: " + PlayerSettings.GetApiCompatibilityLevel(EditorUserBuildSettings.activeBuildTarget));

            if (GraphicsSettings.currentRenderPipeline != null)
                Debug.LogWarning("[PZ] 当前不是内置管线。M1 的 Standard 材质在 URP 下会变成洋红，请用 3D(Built-in) 模板新建工程，或把 MakeMat 改为 URP/Lit。");

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
                Debug.LogWarning("[PZ] 建议把 Color Space 设为 Linear，否则工业灰会发灰发脏。");

            var sceneOk = File.Exists(ScenePath);
            Debug.Log((sceneOk ? "[PZ] 主场景存在: " : "[PZ] 主场景缺失，请先执行菜单 PZ/1: ") + ScenePath);
            Debug.Log("=== 检查结束 ===");
        }

        [MenuItem("PZ/3. 一键安装（生成场景 + 自检）", false, 3)]
        public static void InstallAll()
        {
            BuildMainScene();
            CheckProject();
        }
    }
}
