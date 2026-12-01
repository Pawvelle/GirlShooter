using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StageChan
{
    public static void Place()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UnityChan/Prefabs/unitychan.prefab");
        if (prefab == null)
        {
            Debug.LogError("UnityChan prefab missing");
            EditorApplication.Exit(1);
            return;
        }

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var existing = GameObject.Find("UnityChan");
        if (existing == null)
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            actor.name = "UnityChan";
            actor.transform.position = new Vector3(0f, 0.02f, 0f);
        }

        var cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = false;
            cam.fieldOfView = 55f;
            cam.transform.position = new Vector3(0f, 1.6f, -4.4f);
            cam.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("UnityChan placed");
    }
}
