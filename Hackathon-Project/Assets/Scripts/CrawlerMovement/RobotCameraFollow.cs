using System;
using ShoreBot;
using UnityEngine;
using UnityEngine.InputSystem;

public class RobotCameraFollow : MonoBehaviour
{
   public enum FollowMode
   {
      Stabilized,
      Locked
   }

   [SerializeField] private Transform cameraMount;
   [SerializeField] private Transform head; //XR main camera
   [SerializeField] private FollowMode mode = FollowMode.Stabilized; //Stabilized: horizon stays level, only the robot's heading turns the view
   [SerializeField] private float turnSmoothing = 8f;
   [SerializeField] private InputActionProperty recenterInput; //hold down B?
   [SerializeField] private float holdDuration = 3f;
   [SerializeField] private InputActionProperty switchModeInput = new InputActionProperty(
      new InputAction("Switch Camera Mode", InputActionType.Button, "<XRController>{LeftHand}/{SecondaryButton}")); //Y: Stabilized <-> Locked

   public FollowMode Mode => mode;
   public event Action<FollowMode> ModeChanged;

   private bool _initialized;
   private float _yawOffset; //how far the head was turned to the left/right inside the XR origin at the last recenter
   private float _heldtime;
   
   
   private void OnEnable()
   {
      recenterInput.action?.Enable();
      switchModeInput.action?.Enable();
   }

   private void OnDisable()
   {
      if (recenterInput.reference == null)
      {
         recenterInput.action?.Disable();
      }
      if (switchModeInput.reference == null)
      {
         switchModeInput.action?.Disable();
      }
   }

   private void Start()
   {
      //Recenter instantly 
      Invoke(nameof(Recenter), 0.5f);
      UpdateControlLabel();
   }

   private void Update()
   {
      bool held = recenterInput.action != null && recenterInput.action.IsPressed();
      _heldtime = held ? _heldtime + Time.deltaTime : 0f;

      if (_heldtime >= holdDuration)
      {
         Recenter();
      }

      if (switchModeInput.action != null && switchModeInput.action.WasPressedThisFrame())
      {
         SetMode(mode == FollowMode.Stabilized ? FollowMode.Locked : FollowMode.Stabilized);
         Haptics.Pulse(false, 0.3f, 0.04f); //short tick on the left hand
      }
   }

   public void SetMode(FollowMode newMode)
   {
      mode = newMode; //the view blends smoothly into the new mode (turnSmoothing)
      UpdateControlLabel();
      ModeChanged?.Invoke(mode);
   }

   //Shows the current camera mode next to Y on the controller overlay
   private void UpdateControlLabel()
   {
      var bar = ControlBar.Instance;
      if (bar == null || bar.items == null)
         return;
      foreach (var item in bar.items)
      {
         if (item.id != "y" || item.label == null)
            continue;
         string on = "<b>", off = "<color=#A9A7D3>";
         string stabilised = mode == FollowMode.Stabilized ? on + "Stabilised</b>" : off + "Stabilised</color>";
         string locked = mode == FollowMode.Locked ? on + "Locked</b>" : off + "Locked</color>";
         item.label.text = $"<color=#E5CA1B><b>Y</b></color>  Camera: {stabilised} / {locked}";
      }
   }

   public void Recenter()
   {
      if (head == null)
         return;
      
      Vector3 localForward = transform.InverseTransformDirection(head.forward);
      _yawOffset = Mathf.Atan2(localForward.x, localForward.z) * Mathf.Rad2Deg;
      _initialized = false; //snap turn, no smooth turn
   }

   private void LateUpdate()
   {
      if (cameraMount == null)
         return;
      transform.position = cameraMount.position;
      Quaternion target = mode == FollowMode.Locked
         ? cameraMount.rotation
         : GetStabilizedRotation(transform.rotation * Quaternion.Euler(0f, _yawOffset, 0f));
      
      target *= Quaternion.Euler(0f, -_yawOffset, 0f);
      
      //First frame, snap turn, after that: smooth behaviour
      float t = _initialized ? 1f - Mathf.Exp(-turnSmoothing * Time.deltaTime) : 1f;
      transform.rotation = Quaternion.Slerp(transform.rotation, target, t);
      _initialized = true;
   }

   //Decouples the view from the robot's tilt (pitch) and roll on the curved blade:
   //the horizon stays level and only the robot's heading (yaw) is passed on.
   private Quaternion GetStabilizedRotation(Quaternion fallback)
   {
      Vector3 forwardFlat = Vector3.ProjectOnPlane(cameraMount.forward, Vector3.up);
      Vector3 intoSurfaceFlat = Vector3.ProjectOnPlane(-cameraMount.up, Vector3.up);

      //Driving straight up/down a vertical surface leaves no usable forward direction.
      //The more vertical the robot's forward axis gets, the more the view turns towards the surface instead.
      float verticalness = 1f - Mathf.Clamp01(forwardFlat.magnitude);
      Vector3 heading = forwardFlat + intoSurfaceFlat * (verticalness * verticalness);
      if (heading.sqrMagnitude < 0.0001f)
      {
         return fallback;
      }
      return Quaternion.LookRotation(heading.normalized, Vector3.up);
   }
}
