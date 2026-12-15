using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class CrawlerController : MonoBehaviour
{
    [Header("Input")] 
    [SerializeField] private InputActionProperty driveinput; //left stick: forward/back (VR convention: left = move)
    [SerializeField] private InputActionProperty turnInput = new InputActionProperty(
        new InputAction("Turninput", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}", expectedControlType: "Vector2")); //right stick: left/right (VR convention: right = turn)
    [SerializeField, Range(0f, 0.5f)] private float deadzone = 0.15f; //how much does the joystick have to be pushed to move the robot
    [Tooltip("While one stick is clearly pushed (over 0.5), the other needs this much to count. Stops accidental curves.")]
    [SerializeField, Range(0f, 0.8f)] private float secondaryDeadzone = 0.4f;

    [Header("Movement")] 
    [SerializeField] private float maxSpeed = 3f;
    [SerializeField] private float turnSpeed = 60f; //in degrees per second
    [SerializeField] private float acceleration = 2f; //how fast it speeds up but also the value for the speed of slowing down 
    [SerializeField] private float deceleration = 12f;
    
    [Header("Surface")] 
    [SerializeField] private LayerMask surfaceMask = 10;

    [SerializeField] private float rideHeight = 0.01f; //distance from crawler (parent obj) pivot to surface
    [SerializeField] private float probeHeight = 0.5f; //from what height the raycast/probe starts (used for bumps and concave curves)
    [SerializeField] private float probeDepth = 0.3f; // how far the the probe reaches beneath the current surface height (forconvex curves)
    [SerializeField] private float alignSpeed = 12f; //how fast the crawler aligsn/tilts to match the surface angle/slope
    [SerializeField] private Transform cameraMount;
    
    public bool DriveMode { get; set; } = true;
    public bool IsOnSurface { get; private set; }
    public float CurrentSpeed => _currentSpeed;
    public Vector3 SurfaceNormal => _surfaceNormal;
    public float DriveInput { get; private set; } //joystick forward/back after deadzone, -1..1 (for edge warning)
    //how far ahead of the pivot the edge check looks (= where the hard stop happens)
    public float NoseDistance => cameraMount != null
        ? Vector3.ProjectOnPlane(cameraMount.position - transform.position, transform.up).magnitude
        : 0.3f;
    public bool HasSurfaceAt(Vector3 position) => Probe(position, out _);
    
    private float _currentSpeed;
    private Vector3 _surfaceNormal = Vector3.up;

    private void OnEnable()
    {
        driveinput.action?.Enable();
        turnInput.action?.Enable();
    }
    
    private void OnDisable()
    {
        if (driveinput.reference == null)
        {
            driveinput.action?.Disable();
        }
        if (turnInput.reference == null)
        {
            turnInput.action?.Disable();
        }
    }

    private void Start()
    {
        //At the start of the scene we snap to the surface immediately
        if(Probe(transform.position, out RaycastHit hit))
            ApplySurface(hit, true);
    }

    private void Update()
    {
        //Split controls: left stick drives (forward/back only), right stick turns (left/right only)
        float drive = 0f;
        float turn = 0f;
        if (DriveMode)
        {
            if (driveinput.action != null) drive = driveinput.action.ReadValue<Vector2>().y;
            if (turnInput.action != null) turn = turnInput.action.ReadValue<Vector2>().x;
        }

        //While one stick clearly leads, small pushes on the other are ignored (no accidental curves)
        float driveDeadzone = Mathf.Abs(turn) > 0.5f ? secondaryDeadzone : deadzone;
        float turnDeadzone = Mathf.Abs(drive) > 0.5f ? secondaryDeadzone : deadzone;
        if (Mathf.Abs(drive) < driveDeadzone) drive = 0f;
        if (Mathf.Abs(turn) < turnDeadzone) turn = 0f;

        Vector2 input = new Vector2(turn, drive);
        DriveInput = input.y;
        
        // rotate around surface normal (=crawler axis up is the same)
        float yaw = input.x * turnSpeed * Time.deltaTime;
        transform.rotation = Quaternion.AngleAxis(yaw, transform.up) * transform.rotation;
        
        // Accerelation
        float targetSpeed = input.y * maxSpeed;
        bool braking = Mathf.Abs(targetSpeed) < Mathf.Abs(_currentSpeed) || targetSpeed * _currentSpeed < 0f;
        float rate = braking ? deceleration : acceleration;
        _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, rate * Time.deltaTime);
        Vector3 step = transform.forward * (_currentSpeed * Time.deltaTime);

        Vector3 next = transform.position + step;

        
        Vector3 frontOffset = Vector3.ProjectOnPlane(cameraMount.position - transform.position, transform.up);
        Vector3 edgeOffset = _currentSpeed >= 0f ? frontOffset : -frontOffset;

        bool moving = !Mathf.Approximately(_currentSpeed, 0f);
        bool edgeOk = !moving || Probe(next + edgeOffset, out _);

        if (edgeOk && Probe(next, out RaycastHit hit))
        {
            ApplySurface(hit, false);
        }
        else //edge reached or no surface: stop, but stay aligned to the surface we're standing on
        {
            _currentSpeed = 0f;
            if (Probe(transform.position, out hit))
                ApplySurface(hit, false);
            else
                IsOnSurface = false;
        }
    }


    //Helper functions

    //Raycasts from above position along the crawlers down axis to find the surface 
    private bool Probe(Vector3 position, out RaycastHit hit)
    {
        Vector3 up = transform.up;
        Vector3 origin = position + up * probeHeight;
        float distance = probeHeight + rideHeight + probeDepth;
        return Physics.Raycast(origin, -up, out hit, distance, surfaceMask, QueryTriggerInteraction.Ignore);
    }

    private void ApplySurface(RaycastHit hit, bool instant)
    {
        Vector3 normal = hit.normal;

        Quaternion targetRot = Quaternion.FromToRotation(transform.up, normal) * transform.rotation;
        float velocity = instant? 1f : 1f - Mathf.Exp(-alignSpeed * Time.deltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, velocity);
        transform.position = hit.point + normal * rideHeight;

        _surfaceNormal = normal;
        IsOnSurface = true;
    }

    
    //Debug Help
    
    private void OnDrawGizmosSelected()
    {
        Vector3 up = transform.up;
        Vector3 origin = transform.position + up * probeHeight;
        Gizmos.color = IsOnSurface ? Color.green : Color.red;
        Gizmos.DrawLine(origin, origin - up * (probeHeight + rideHeight + probeDepth));
    }
}
