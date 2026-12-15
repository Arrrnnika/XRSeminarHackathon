using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

/// <summary>
/// One-click setup: puts the XRI TunnelingVignette under the main camera and adds CrawlerVignette
/// to the camera rig (RobotCameraFollow) in the open scene. Save the scene afterwards.
/// </summary>
public static class CrawlerVignetteSetup
{
    [MenuItem("Tools/Reality Hackers/Add Motion Vignette")]
    private static void AddMotionVignette()
    {
        var follow = Object.FindFirstObjectByType<RobotCameraFollow>();
        if (follow == null)
        {
            EditorUtility.DisplayDialog("Motion Vignette", "No RobotCameraFollow found in the open scene.", "OK");
            return;
        }

        var head = new SerializedObject(follow).FindProperty("head").objectReferenceValue as Transform;
        if (head == null && Camera.main != null)
            head = Camera.main.transform;
        if (head == null)
        {
            EditorUtility.DisplayDialog("Motion Vignette", "No head/main camera found. Assign 'Head' on RobotCameraFollow first.", "OK");
            return;
        }

        var controller = head.GetComponentInChildren<TunnelingVignetteController>(true);
        if (controller == null)
        {
            GameObject prefab = null;
            foreach (var guid in AssetDatabase.FindAssets("TunnelingVignette t:Prefab"))
            {
                var candidate = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (candidate != null && candidate.GetComponent<TunnelingVignetteController>() != null)
                {
                    prefab = candidate;
                    break;
                }
            }
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("Motion Vignette", "TunnelingVignette prefab not found. Import the XRI Starter Assets sample.", "OK");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, head);
            Undo.RegisterCreatedObjectUndo(instance, "Add Motion Vignette");
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            controller = instance.GetComponent<TunnelingVignetteController>();
        }

        var provider = follow.GetComponent<CrawlerVignette>();
        if (provider == null)
            provider = Undo.AddComponent<CrawlerVignette>(follow.gameObject);

        var so = new SerializedObject(provider);
        so.FindProperty("vignette").objectReferenceValue = controller;
        so.FindProperty("rig").objectReferenceValue = follow.transform;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(follow.gameObject.scene);
        Selection.activeGameObject = provider.gameObject;
        Debug.Log("Motion vignette added. Save the scene to keep it.");
    }
}
