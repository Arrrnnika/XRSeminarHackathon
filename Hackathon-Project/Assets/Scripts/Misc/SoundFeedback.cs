using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sounds for mode switch (A), tool switch (X) and a finished scan or epoxy step.
/// Clips come from Resources/FeedbackSounds (or assign another FeedbackSounds asset).
/// Added automatically to every scene with a RobotModeController; place one yourself to change it.
/// </summary>
public class SoundFeedback : MonoBehaviour
{
    [SerializeField] private FeedbackSounds sounds; //empty = Resources/FeedbackSounds
    [SerializeField] private float ignoreFirstSeconds = 0.5f; //skip the mode/tool set at scene start

    private AudioSource _source;
    private readonly List<WorkSpot> _spots = new List<WorkSpot>();

    private void OnEnable()
    {
        if (sounds == null) sounds = Resources.Load<FeedbackSounds>("FeedbackSounds");
        if (sounds != null)
        {
            //load now, so the first play has no delay
            if (sounds.modeSwitch != null) sounds.modeSwitch.LoadAudioData();
            if (sounds.toolSwitch != null) sounds.toolSwitch.LoadAudioData();
            if (sounds.stepComplete != null) sounds.stepComplete.LoadAudioData();
        }

        _source = GetComponent<AudioSource>();
        if (_source == null) _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f; //UI-like sound, same in both ears

        var mode = FindFirstObjectByType<RobotModeController>();
        if (mode != null) mode.ModeChanged += OnModeChanged;

        var tools = FindFirstObjectByType<ToolSelector>();
        if (tools != null) tools.ToolChanged += OnToolChanged;

        _spots.Clear();
        _spots.AddRange(FindObjectsByType<WorkSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        foreach (var spot in _spots)
            spot.StepCompleted += OnStepCompleted;
    }

    private void OnDisable()
    {
        var mode = FindFirstObjectByType<RobotModeController>();
        if (mode != null) mode.ModeChanged -= OnModeChanged;

        var tools = FindFirstObjectByType<ToolSelector>();
        if (tools != null) tools.ToolChanged -= OnToolChanged;

        foreach (var spot in _spots)
            if (spot != null) spot.StepCompleted -= OnStepCompleted;
        _spots.Clear();
    }

    private bool TooEarly => Time.timeSinceLevelLoad < ignoreFirstSeconds;

    private void OnModeChanged(RobotModeController.RobotMode mode)
    {
        if (!TooEarly && sounds != null) Play(sounds.modeSwitch, sounds.modeSwitchVolume);
    }

    private void OnToolChanged(ToolSelector.ToolType tool)
    {
        if (!TooEarly && sounds != null) Play(sounds.toolSwitch, sounds.toolSwitchVolume);
    }

    private void OnStepCompleted(WorkSpot spot, WorkSpot.SpotState newState)
    {
        if (sounds != null) Play(sounds.stepComplete, sounds.stepCompleteVolume); //same after scanning and after filling
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null) _source.PlayOneShot(clip, volume);
    }

    // Adds the component to every loaded scene that has a RobotModeController and none of these yet
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        AddIfNeeded();
        SceneManager.sceneLoaded += (_, _) => AddIfNeeded();
    }

    private static void AddIfNeeded()
    {
        if (FindFirstObjectByType<SoundFeedback>() != null || FindFirstObjectByType<RobotModeController>() == null)
            return;
        new GameObject("SoundFeedback (auto)").AddComponent<SoundFeedback>();
    }
}
