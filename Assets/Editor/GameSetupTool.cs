using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

[InitializeOnLoad]
public class GameSetupTool
{
    static GameSetupTool()
    {
        EditorApplication.delayCall += SetupFast;
    }

    static void SetupFast()
    {
        if (SessionState.GetBool("GameSetupFastDone", false)) return;
        SessionState.SetBool("GameSetupFastDone", true);

        string scenesDir = "Assets/Scenes";
        if (!Directory.Exists(scenesDir)) Directory.CreateDirectory(scenesDir);

        string gameScenePath = "Assets/Scenes/GameScene.unity";
        string sampleScenePath = "Assets/Scenes/SampleScene.unity";

        // 1. Create GameScene if it doesn't exist
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(gameScenePath) == null)
        {
            // Create a new basic scene with light and camera
            UnityEngine.SceneManagement.Scene newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            
            // Add a ground plane so it's not totally empty
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Ground";
            plane.transform.position = Vector3.zero;

            EditorSceneManager.SaveScene(newScene, gameScenePath);
            Debug.Log("[AutoSetup] Created new GameScene!");
        }

        // 2. Add both scenes to build settings
        EditorBuildSettingsScene[] original = EditorBuildSettings.scenes;
        bool hasSample = false, hasGame = false;
        foreach (var s in original) {
            if (s.path == sampleScenePath) hasSample = true;
            if (s.path == gameScenePath) hasGame = true;
        }

        if (!hasSample || !hasGame)
        {
            var newScenes = new EditorBuildSettingsScene[2];
            newScenes[0] = new EditorBuildSettingsScene(sampleScenePath, true);
            newScenes[1] = new EditorBuildSettingsScene(gameScenePath, true);
            EditorBuildSettings.scenes = newScenes;
            Debug.Log("[AutoSetup] Added SampleScene and GameScene to Build Settings!");
        }
        
        // 3. Keep user in SampleScene so they don't get lost
        if (EditorSceneManager.GetActiveScene().path != sampleScenePath && AssetDatabase.LoadAssetAtPath<SceneAsset>(sampleScenePath) != null)
        {
             EditorSceneManager.OpenScene(sampleScenePath);
        }
    }
}
