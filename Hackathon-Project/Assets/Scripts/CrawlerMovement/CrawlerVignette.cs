using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

/// <summary>
/// Dynamic vignette against motion sickness: narrows the field of view while the robot view drives or turns
/// and opens it again when the robot stops. Measures the motion of the camera rig (which follows the robot),
/// so the user's own head movement never triggers it.
/// </summary>
public class CrawlerVignette : MonoBehaviour, ITunnelingVignetteProvider
{
    [SerializeField] private TunnelingVignetteController vignette; //XRI TunnelingVignette under the main camera
    [SerializeField] private Transform rig; //object with RobotCameraFollow

    [Header("When")]
    [SerializeField] private float fullEffectSpeed = 1f; //m/s at which the vignette is strongest
    [SerializeField] private float fullEffectTurnRate = 45f; //degrees/s at which the vignette is strongest
    [SerializeField, Range(0f, 0.5f)] private float threshold = 0.05f; //below this strength the vignette switches off
    [SerializeField] private float responsiveness = 6f; //how quickly the strength follows the motion

    [Header("Look")]
    [SerializeField, Range(0f, 1f)] private float strongestAperture = 0.6f; //smaller = narrower view at full effect
    [SerializeField, Range(0f, 1f)] private float feathering = 0.25f; //softness of the edge
    [SerializeField, Range(-0.2f, 0.2f)] private float verticalPosition = -0.08f; //negative keeps more of the blade below visible
    [SerializeField] private float easeOutTime = 0.4f; //how long it takes to open up after stopping

    [Header("Ignore jumps")]
    [SerializeField] private float maxMovePerFrame = 1f; //m, e.g. snapping to the surface at start
    [SerializeField] private float maxTurnPerFrame = 30f; //degrees, e.g. recentering

    private const float NoEffectAperture = 1f; //aperture size 1 = fully open, no vignette

    private readonly VignetteParameters _parameters = new VignetteParameters();
    private Vector3 _lastPosition;
    private Quaternion _lastRotation;
    private bool _hasLast;
    private float _strength;
    private bool _active;

    public VignetteParameters vignetteParameters => _parameters;

    private void Awake()
    {
        _parameters.apertureSize = NoEffectAperture;
        _parameters.easeInTime = 0f; //strength is already smoothed below
        _parameters.easeInTimeLock = false;
        _parameters.easeOutDelayTime = 0f;
        _parameters.vignetteColor = Color.black;
        _parameters.vignetteColorBlend = Color.black;
        ApplyLook();
    }

    private void OnValidate()
    {
        ApplyLook();
    }

    private void ApplyLook()
    {
        _parameters.featheringEffect = feathering;
        _parameters.apertureVerticalPosition = verticalPosition;
        _parameters.easeOutTime = easeOutTime;
    }

    private void OnDisable()
    {
        if (_active && vignette != null)
            vignette.EndTunnelingVignette(this);
        _active = false;
        _hasLast = false;
        _strength = 0f;
    }

    private void LateUpdate()
    {
        if (vignette == null || rig == null)
            return;

        float dt = Time.deltaTime;
        if (!_hasLast || dt <= 0f)
        {
            StoreLast();
            _hasLast = true;
            return;
        }

        float moved = Vector3.Distance(rig.position, _lastPosition);
        float turned = Quaternion.Angle(_lastRotation, rig.rotation);
        StoreLast();

        float speed = moved > maxMovePerFrame ? 0f : moved / dt;
        float turnRate = turned > maxTurnPerFrame ? 0f : turned / dt;

        float target = Mathf.Clamp01(Mathf.Max(speed / fullEffectSpeed, turnRate / fullEffectTurnRate));
        _strength = Mathf.Lerp(_strength, target, 1f - Mathf.Exp(-responsiveness * dt));
        _parameters.apertureSize = Mathf.Lerp(NoEffectAperture, strongestAperture, _strength);

        bool shouldBeActive = _strength > threshold;
        if (shouldBeActive && !_active)
            vignette.BeginTunnelingVignette(this);
        else if (!shouldBeActive && _active)
            vignette.EndTunnelingVignette(this);
        _active = shouldBeActive;
    }

    private void StoreLast()
    {
        _lastPosition = rig.position;
        _lastRotation = rig.rotation;
    }
}
