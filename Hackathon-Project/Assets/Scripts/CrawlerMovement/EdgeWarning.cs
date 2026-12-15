using ShoreBot;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Warns before the crawler reaches a blade edge (the hard stop in CrawlerController stays as a safety net):
/// - a short text just below the centre of view that says where the edge is (ahead, left, right, behind)
/// - a light vibration on the driving (left) hand that gets stronger the closer the edge is
/// Only while driving towards the edge; nothing when standing still or driving away.
/// Added automatically to every scene with a CrawlerController; place one yourself to tweak the values.
/// </summary>
public class EdgeWarning : MonoBehaviour
{
    [SerializeField] private CrawlerController crawler;
    [SerializeField] private Transform head; //main camera; the text is attached to it

    [Header("Detection")]
    [Tooltip("How far beyond the hard-stop point the warning starts (m)")]
    [SerializeField] private float warnDistance = 0.4f;
    [Tooltip("Half the robot's width: the edge is also checked this far to the left and right (m)")]
    [SerializeField] private float halfWidth = 0.15f;
    [SerializeField] private int samples = 6; //checks along the warn distance

    [Header("Text")]
    [SerializeField] private Vector3 textPosition = new Vector3(0f, -0.12f, 0.9f); //metres from the eyes, just below the centre
    [SerializeField] private Color textColor = new Color(1f, 0.62f, 0.2f);

    [Header("Haptics (left hand)")]
    [SerializeField, Range(0f, 1f)] private float farAmplitude = 0.1f;
    [SerializeField, Range(0f, 1f)] private float nearAmplitude = 0.6f;

    private const float HapticRefresh = 0.05f;
    private const float HapticPulseLength = 0.1f;

    private CanvasGroup _group;
    private TextMeshProUGUI _label;
    private float _nextHaptic;

    private void Start()
    {
        if (crawler == null) crawler = FindFirstObjectByType<CrawlerController>();
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (head != null) BuildText();
    }

    private void Update()
    {
        float closeness = Check(out string message);
        bool warn = closeness > 0f;

        if (_group != null)
        {
            _group.alpha = warn ? Mathf.Lerp(0.65f, 1f, closeness) : 0f;
            if (warn) _label.text = message;
        }

        if (warn && Time.time >= _nextHaptic)
        {
            Haptics.Pulse(false, Mathf.Lerp(farAmplitude, nearAmplitude, closeness), HapticPulseLength);
            _nextHaptic = Time.time + HapticRefresh;
        }
    }

    // 0 = no edge ahead (or not driving towards it), 1 = at the hard-stop point
    private float Check(out string message)
    {
        message = null;
        if (crawler == null || !crawler.DriveMode || !crawler.IsOnSurface)
            return 0f;

        // Direction the robot is driving or being pushed: forward (+1), backward (-1)
        float dir = Mathf.Abs(crawler.DriveInput) > 0.05f ? Mathf.Sign(crawler.DriveInput)
                  : Mathf.Abs(crawler.CurrentSpeed) > 0.02f ? Mathf.Sign(crawler.CurrentSpeed)
                  : 0f;
        if (dir == 0f)
            return 0f;

        Transform t = crawler.transform;
        Vector3 forward = t.forward * dir;
        Vector3 right = t.right;
        float nose = crawler.NoseDistance;

        for (int i = 0; i <= samples; i++)
        {
            float extra = warnDistance * i / Mathf.Max(1, samples);
            Vector3 centre = t.position + forward * (nose + extra);
            bool c = crawler.HasSurfaceAt(centre);
            bool l = crawler.HasSurfaceAt(centre - right * halfWidth);
            bool r = crawler.HasSurfaceAt(centre + right * halfWidth);
            if (c && l && r)
                continue;

            if (dir < 0f) message = "EDGE BEHIND";
            else if (!c || (!l && !r)) message = "EDGE AHEAD";
            else if (!l) message = "<  EDGE LEFT";
            else message = "EDGE RIGHT  >";
            return 1f - extra / warnDistance;
        }
        return 0f;
    }

    private void BuildText()
    {
        var canvasGo = new GameObject("HUD_EdgeWarning", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        canvasGo.transform.SetParent(head, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 20;
        var rt = (RectTransform)canvasGo.transform;
        rt.sizeDelta = new Vector2(360, 64);
        rt.localScale = Vector3.one * 0.0007f;
        rt.localPosition = textPosition;
        rt.localRotation = Quaternion.LookRotation(textPosition); //face the eyes
        _group = canvasGo.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.interactable = false;
        _group.blocksRaycasts = false;

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(rt, false);
        var bg = bgGo.GetComponent<Image>();
        bg.color = new Color(0.05f, 0.05f, 0.05f, 0.7f);
        bg.raycastTarget = false;
        Stretch(bg.rectTransform);

        var labelGo = new GameObject("Text", typeof(RectTransform));
        labelGo.transform.SetParent(rt, false);
        _label = labelGo.AddComponent<TextMeshProUGUI>();
        if (_label.font == null) _label.font = TMP_Settings.defaultFontAsset;
        _label.fontSize = 34;
        _label.fontStyle = FontStyles.Bold;
        _label.color = textColor;
        _label.alignment = TextAlignmentOptions.Center;
        _label.raycastTarget = false;
        Stretch(_label.rectTransform);

        int hudLayer = LayerMask.NameToLayer("HUD");
        if (hudLayer >= 0)
            foreach (var tr in canvasGo.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = hudLayer;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Adds the component to every loaded scene that has a CrawlerController and none of these yet
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        AddIfNeeded();
        SceneManager.sceneLoaded += (_, _) => AddIfNeeded();
    }

    private static void AddIfNeeded()
    {
        if (FindFirstObjectByType<EdgeWarning>() != null || FindFirstObjectByType<CrawlerController>() == null)
            return;
        new GameObject("EdgeWarning (auto)").AddComponent<EdgeWarning>();
    }
}
