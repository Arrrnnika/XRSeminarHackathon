using UnityEngine;

/// <summary>
/// The sound clips for interaction feedback. The asset Resources/FeedbackSounds is loaded automatically by SoundFeedback.
/// </summary>
[CreateAssetMenu(fileName = "FeedbackSounds", menuName = "Reality Hackers/Feedback Sounds")]
public class FeedbackSounds : ScriptableObject
{
    public AudioClip modeSwitch;
    [Range(0f, 1f)] public float modeSwitchVolume = 0.8f;
    public AudioClip toolSwitch;
    [Range(0f, 1f)] public float toolSwitchVolume = 0.7f;
    public AudioClip stepComplete;
    [Range(0f, 1f)] public float stepCompleteVolume = 0.8f;
}
