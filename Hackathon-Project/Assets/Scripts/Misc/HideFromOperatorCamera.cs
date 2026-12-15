using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Hides this object and its children from the operator's (main/XR) camera only.
/// It still exists, keeps its colliders and its shadow, and stays visible in the Scene view and other cameras.
/// Added automatically to "Camera_WideStereo" (the robot's camera head); add it to other parts the same way.
/// </summary>
public class HideFromOperatorCamera : MonoBehaviour
{
    [SerializeField] private Camera operatorCamera; //empty = main camera
    [SerializeField] private bool keepShadow = true;

    private const string AutoTarget = "Camera_WideStereo";

    private Renderer[] _renderers;
    private readonly List<ShadowCastingMode> _originalModes = new List<ShadowCastingMode>();
    private bool _hidden;

    private void OnEnable()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        RenderPipelineManager.endCameraRendering += OnEndCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        RenderPipelineManager.endCameraRendering -= OnEndCamera;
        Restore();
    }

    private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
    {
        if (operatorCamera == null) operatorCamera = FindOperatorCamera();
        if (cam != operatorCamera || _hidden)
            return;

        _originalModes.Clear();
        foreach (var r in _renderers)
        {
            if (r == null) { _originalModes.Add(ShadowCastingMode.Off); continue; }
            _originalModes.Add(r.shadowCastingMode);
            if (keepShadow && r.shadowCastingMode != ShadowCastingMode.Off)
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; //invisible, but still casts its shadow
            else
                r.forceRenderingOff = true;
        }
        _hidden = true;
    }

    private static Camera FindOperatorCamera()
    {
        if (Camera.main != null)
            return Camera.main;
        var rig = FindFirstObjectByType<RobotCameraFollow>(); //the XR rig that follows the robot
        return rig != null ? rig.GetComponentInChildren<Camera>() : null;
    }

    private void OnEndCamera(ScriptableRenderContext context, Camera cam)
    {
        if (cam == operatorCamera)
            Restore();
    }

    private void Restore()
    {
        if (!_hidden)
            return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            var r = _renderers[i];
            if (r == null) continue;
            r.shadowCastingMode = _originalModes[i];
            r.forceRenderingOff = false;
        }
        _hidden = false;
    }

    // Adds the component to the robot's camera head in every loaded scene, if it isn't there yet
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        AddIfNeeded();
        SceneManager.sceneLoaded += (_, _) => AddIfNeeded();
    }

    private static void AddIfNeeded()
    {
        var target = GameObject.Find(AutoTarget);
        if (target != null && target.GetComponent<HideFromOperatorCamera>() == null)
            target.AddComponent<HideFromOperatorCamera>();
    }
}
