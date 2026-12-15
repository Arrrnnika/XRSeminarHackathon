using System;
using System.Collections.Generic;
using ShoreBot;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD map of the blade the robot is currently on, seen from above (root left, tip right),
/// with a red dot that follows the robot. When the robot drives over to another blade,
/// the map switches to that blade; a small rotor icon shows which blade is active.
/// Set up with Tools > Reality Hackers > Add Blade Minimap (bakes the outlines and fills in the blade list).
/// </summary>
public class BladeMinimap : MonoBehaviour
{
    [Serializable]
    public class Blade
    {
        public string label;
        public Collider surface;
        public Texture2D outline;
        [Tooltip("All in the surface's local space; span points from root to tip")]
        public Vector3 origin;
        public Vector3 spanAxis;
        public Vector3 chordAxis;
        public Vector2 spanRange;
        public Vector2 chordRange;
        public Graphic overviewArm;
        public float overviewAngle; //direction of this blade in the rotor icon, degrees
    }

    [SerializeField] private Transform robot;
    [SerializeField] private LayerMask surfaceMask;
    [SerializeField] private RawImage map;
    [SerializeField] private RectTransform dot; //child of the map
    [SerializeField] private TMP_Text title;
    [SerializeField] private RectTransform overviewIcon; //rotor icon (fixed orientation, like the real rotor)
    [SerializeField] private bool mirrorOverview; //tick if the rotor icon looks mirrored compared to the scene
    [SerializeField] private RectTransform overviewDot; //robot position on the rotor icon
    [SerializeField] private float overviewArmLength = 32f;
    [SerializeField] private List<Blade> blades = new List<Blade>();
    [SerializeField] private Color activeArm = new Color(0.95f, 0.16f, 0.12f, 1f);
    [SerializeField] private Color inactiveArm = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] private bool pulseOnBladeChange = true; //short vibration on the driving (left) hand

    private readonly Dictionary<Collider, Blade> _byCollider = new Dictionary<Collider, Blade>();
    private Blade _current;

    private void Awake()
    {
        foreach (var blade in blades)
            if (blade.surface != null)
                _byCollider[blade.surface] = blade;
    }

    private void Start()
    {
        if (overviewIcon != null)
        {
            overviewIcon.localRotation = Quaternion.identity; //undo the rotation older versions applied
            Vector3 scale = overviewIcon.localScale;
            scale.x = Mathf.Abs(scale.x) * (mirrorOverview ? -1f : 1f);
            overviewIcon.localScale = scale;
        }
        Show(Detect() ?? (blades.Count > 0 ? blades[0] : null));
    }

    private void LateUpdate()
    {
        if (robot == null)
            return;

        // Keep the last blade while nothing new is under the robot (e.g. crossing the hub)
        var under = Detect();
        if (under != null && under != _current)
        {
            Show(under);
            if (pulseOnBladeChange)
                Haptics.Pulse(false, 0.35f, 0.08f);
        }

        if (_current == null || dot == null)
            return;

        Vector3 local = _current.surface.transform.InverseTransformPoint(robot.position) - _current.origin;
        float u = Mathf.InverseLerp(_current.spanRange.x, _current.spanRange.y, Vector3.Dot(local, _current.spanAxis));
        float v = Mathf.InverseLerp(_current.chordRange.x, _current.chordRange.y, Vector3.Dot(local, _current.chordAxis));
        Vector2 anchor = new Vector2(u, v);
        dot.anchorMin = anchor;
        dot.anchorMax = anchor;
        dot.anchoredPosition = Vector2.zero;

        if (overviewDot != null)
        {
            float a = _current.overviewAngle * Mathf.Deg2Rad;
            overviewDot.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (u * overviewArmLength);
        }
    }

    private Blade Detect()
    {
        if (robot == null)
            return null;
        Vector3 up = robot.up;
        if (Physics.Raycast(robot.position + up * 0.5f, -up, out RaycastHit hit, 1.5f, surfaceMask, QueryTriggerInteraction.Ignore)
            && _byCollider.TryGetValue(hit.collider, out Blade blade))
            return blade;
        return null;
    }

    private void Show(Blade blade)
    {
        _current = blade;
        if (blade == null)
            return;
        if (map != null) map.texture = blade.outline;
        if (title != null) title.text = blade.label;
        foreach (var b in blades)
            if (b.overviewArm != null)
                b.overviewArm.color = b == blade ? activeArm : inactiveArm;
    }
}
