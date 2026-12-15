using System.Collections;
using System.Collections.Generic;
using ShoreBot;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Controller vibrations for the main interactions:
/// - mode switch (A): one strong thump on the right hand
/// - tool switch (X): two light ticks on the left hand
/// - tool near the scan/epoxy markers: light continuous hum on the hand that moves the arm
/// - scan or epoxy step finished: two strong pulses on that hand
/// Added automatically to every scene with a RobotModeController; place one yourself to tweak the values.
/// </summary>
public class HapticFeedback : MonoBehaviour
{
    [System.Serializable]
    public struct Pulse
    {
        [Range(0f, 1f)] public float amplitude;
        public float duration;
        public Pulse(float amplitude, float duration) { this.amplitude = amplitude; this.duration = duration; }
    }

    [Header("Mode switch (right hand)")]
    [SerializeField] private Pulse[] modeSwitch = { new Pulse(0.9f, 0.14f) };

    [Header("Tool switch (left hand)")]
    [SerializeField] private Pulse[] toolSwitch = { new Pulse(0.3f, 0.035f), new Pulse(0.3f, 0.035f) };

    [Header("Tool near markers (arm hand, continuous)")]
    [SerializeField, Range(0f, 1f)] private float hoverAmplitude = 0.12f;
    [Tooltip("Zone around each marker, as a multiple of the radius that counts it as reached")]
    [SerializeField] private float hoverRadiusScale = 1.5f;

    [Header("Scan or epoxy step finished (arm hand)")]
    [SerializeField] private Pulse[] stepComplete = { new Pulse(0.9f, 0.1f), new Pulse(0.9f, 0.1f) };

    [SerializeField] private float gap = 0.07f; //pause between pulses of a pattern
    [SerializeField] private float ignoreFirstSeconds = 0.5f; //skip the mode/tool set at scene start

    private const float HoverRefresh = 0.05f; //how often the hum is renewed
    private const float HoverPulseLength = 0.1f; //each renewal lasts a bit longer than the refresh, so it never gaps

    private ToolarmController _toolArm;
    private readonly List<WorkSpot> _spots = new List<WorkSpot>();
    private bool _armHandRight = true; //last hand that moved the arm
    private bool _patternPlaying;
    private float _nextHover;

    private void OnEnable()
    {
        _toolArm = FindFirstObjectByType<ToolarmController>();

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
        _patternPlaying = false;
    }

    private void Update()
    {
        if (_toolArm == null || _toolArm.ActiveHand == null)
            return; //hum only while a hand is actually moving the arm

        _armHandRight = _toolArm.RightHandActive;
        if (_patternPlaying || Time.time < _nextHover)
            return;

        foreach (var spot in _spots)
        {
            if (spot != null && spot.isActiveAndEnabled && spot.IsToolInWorkZone(hoverRadiusScale))
            {
                Haptics.Pulse(_armHandRight, hoverAmplitude, HoverPulseLength);
                _nextHover = Time.time + HoverRefresh;
                return;
            }
        }
    }

    private bool TooEarly => Time.timeSinceLevelLoad < ignoreFirstSeconds;

    private void OnModeChanged(RobotModeController.RobotMode mode)
    {
        if (!TooEarly) Play(true, modeSwitch);
    }

    private void OnToolChanged(ToolSelector.ToolType tool)
    {
        if (!TooEarly) Play(false, toolSwitch);
    }

    private void OnStepCompleted(WorkSpot spot, WorkSpot.SpotState newState)
    {
        // Same cue after scanning and after filling; no extra cue for the finished crack
        Play(_armHandRight, stepComplete);
    }

    private void Play(bool rightHand, Pulse[] pattern)
    {
        StopAllCoroutines(); //a new cue replaces the one still playing
        StartCoroutine(PlayRoutine(rightHand, pattern));
    }

    private IEnumerator PlayRoutine(bool rightHand, Pulse[] pattern)
    {
        _patternPlaying = true;
        foreach (var p in pattern)
        {
            Haptics.Pulse(rightHand, p.amplitude, p.duration);
            yield return new WaitForSecondsRealtime(p.duration + gap);
        }
        _patternPlaying = false;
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
        if (FindFirstObjectByType<HapticFeedback>() != null || FindFirstObjectByType<RobotModeController>() == null)
            return;
        new GameObject("HapticFeedback (auto)").AddComponent<HapticFeedback>();
    }
}
