using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-click setup for the blade minimap. For every crawlable blade (mesh collider on the crawler's
/// surface layers) it bakes a top-down outline (root left, tip right) and builds a HUD panel
/// (top right, mirroring HUD_Log) with a robot dot and a small rotor icon. Run again after changing
/// the blades. Save the scene afterwards.
/// </summary>
public static class BladeMinimapSetup
{
    const string PanelName = "HUD_BladeMap";
    const string TextureFolder = "Assets/Generated";
    const int MapW = 480, MapH = 170;          // texture and map area in canvas pixels
    const float CanvasW = 500, CanvasH = 246;
    const float PadPx = 10f;                   // empty space at root and tip
    const float ChordFill = 0.7f;              // widest part of the blade uses this share of the map height

    class Baked
    {
        public MeshCollider collider;
        public string label;
        public Vector3 origin, span, chord;    // collider-local
        public Vector2 spanRange, chordRange;
        public Vector3 worldCenter, worldSpan, worldNormal;
        public List<Vector3> points = new List<Vector3>();
        public int[] tris;
        public Texture2D texture;
    }

    [MenuItem("Tools/Reality Hackers/Add Blade Minimap")]
    private static void AddBladeMinimap()
    {
        var follow = Object.FindFirstObjectByType<RobotCameraFollow>();
        var crawler = Object.FindFirstObjectByType<CrawlerController>();
        if (follow == null || crawler == null) { Fail("Needs RobotCameraFollow and CrawlerController in the open scene."); return; }
        var head = new SerializedObject(follow).FindProperty("head").objectReferenceValue as Transform;
        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (head == null) { Fail("No head/main camera found. Assign 'Head' on RobotCameraFollow first."); return; }

        int mask = new SerializedObject(crawler).FindProperty("surfaceMask").intValue;
        var blades = new List<Baked>();
        foreach (var mc in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (mc.sharedMesh == null || (mask & (1 << mc.gameObject.layer)) == 0) continue;
            var b = new Baked { collider = mc };
            b.points.AddRange(mc.sharedMesh.vertices);
            b.tris = mc.sharedMesh.triangles;
            if (b.points.Count >= 3) blades.Add(b);
        }
        if (blades.Count == 0) { Fail("No mesh colliders on the crawler's surface layers found."); return; }

        // Principal axes per blade: longest = span (root to tip), second = chord, smallest = surface normal
        foreach (var b in blades)
        {
            PrincipalAxes(b.points, out b.origin, out b.span, out b.chord);
            var t = b.collider.transform;
            b.worldCenter = t.TransformPoint(b.origin);
            b.worldSpan = t.TransformDirection(b.span).normalized;
            b.worldNormal = Vector3.Cross(t.TransformDirection(b.span), t.TransformDirection(b.chord)).normalized;
        }

        // View the first blade from the side facing the sky ("from above"), and use the same side for all
        // blades so the chord direction stays consistent between them
        if (Vector3.Dot(blades[0].worldNormal, Vector3.up) < 0f)
        {
            blades[0].chord = -blades[0].chord;
            blades[0].worldNormal = -blades[0].worldNormal;
        }
        for (int i = 1; i < blades.Count; i++)
            if (Vector3.Dot(blades[i].worldNormal, blades[0].worldNormal) < 0f)
            {
                blades[i].chord = -blades[i].chord;
                blades[i].worldNormal = -blades[i].worldNormal;
            }

        // Root end towards the hub (centre of all blades); with a single blade: the wider end
        Vector3 hub = Vector3.zero;
        foreach (var b in blades) hub += b.worldCenter;
        hub /= blades.Count;
        foreach (var b in blades)
        {
            Ranges(b, out float sMin, out float sMax, out _, out _);
            var t = b.collider.transform;
            bool flip = blades.Count > 1
                ? Vector3.Distance(t.TransformPoint(b.origin + b.span * sMax), hub) < Vector3.Distance(t.TransformPoint(b.origin + b.span * sMin), hub)
                : EndWidth(b, sMax, sMin) > EndWidth(b, sMin, sMax);
            if (flip)
            {
                b.span = -b.span;
                b.chord = -b.chord; // keep the same handedness (normal unchanged)
                b.worldSpan = -b.worldSpan;
            }
            Ranges(b, out sMin, out sMax, out float cMin, out float cMax);
            b.spanRange = Expand(sMin, sMax, PadPx / MapW);
            float cHalf = Mathf.Max(Mathf.Abs(cMin), Mathf.Abs(cMax), 0.0001f) / ChordFill;
            b.chordRange = new Vector2(-cHalf, cHalf);
        }

        // Labels: from the object name (…Blade_B, WorkBlade = A), otherwise the next free letter
        var used = new HashSet<string>();
        foreach (var b in blades)
        {
            string name = b.collider.gameObject.name;
            var m = Regex.Match(name, @"Blade_?([A-Z])\b");
            string letter = m.Success ? m.Groups[1].Value : name.Contains("Work") ? "A" : null;
            if (letter != null && used.Add(letter)) b.label = "BLADE " + letter;
        }
        char next = 'A';
        foreach (var b in blades)
        {
            if (b.label != null) continue;
            while (used.Contains(next.ToString())) next++;
            used.Add(next.ToString());
            b.label = "BLADE " + next;
        }

        // Bake one top-down outline per blade
        if (!AssetDatabase.IsValidFolder(TextureFolder)) AssetDatabase.CreateFolder("Assets", "Generated");
        foreach (var b in blades)
        {
            string path = $"{TextureFolder}/BladeMap_{b.label.Replace("BLADE ", "")}.png";
            File.WriteAllBytes(path, Bake(b).EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            b.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // HUD panel (replaces an existing one)
        var old = head.Find(PanelName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var canvasGo = new GameObject(PanelName, typeof(RectTransform), typeof(Canvas));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Add Blade Minimap");
        canvasGo.transform.SetParent(head, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;
        var crt = (RectTransform)canvasGo.transform;
        crt.sizeDelta = new Vector2(CanvasW, CanvasH);
        crt.localScale = Vector3.one * 0.0007f;
        var hudLog = head.Find("HUD_Log");
        Vector3 pos = hudLog != null
            ? new Vector3(-hudLog.localPosition.x, hudLog.localPosition.y, hudLog.localPosition.z)
            : new Vector3(0.35f, 0.18f, 0.9f);
        crt.localPosition = pos;
        crt.localRotation = Quaternion.LookRotation(pos); // face the eyes

        var bg = NewChild<Image>("Background", crt);
        bg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.04f, 0.07f, 0.09f, 0.6f);
        Stretch(bg.rectTransform, 0, 0, 0, 0);

        var title = Text("Title", crt, blades[0].label, 24, FontStyles.Bold, Color.white, TextAlignmentOptions.TopLeft);
        Stretch(title.rectTransform, 14, 10, 120, CanvasH - 42);

        // Small rotor icon, top right: one arm per blade, active blade highlighted
        var overview = new GameObject("RotorIcon", typeof(RectTransform)).GetComponent<RectTransform>();
        overview.SetParent(crt, false);
        overview.anchorMin = overview.anchorMax = overview.pivot = Vector2.one;
        overview.sizeDelta = new Vector2(72, 72);
        overview.anchoredPosition = new Vector2(-12, -6);
        // Rotor plane = the plane the blades point along (not their surface normals: pitched blades face sideways)
        Vector3 rotorNormal = Vector3.zero;
        for (int i = 0; i < blades.Count && blades.Count > 1; i++)
        {
            Vector3 c = Vector3.Cross(blades[i].worldSpan, blades[(i + 1) % blades.Count].worldSpan);
            if (rotorNormal.sqrMagnitude > 0f && Vector3.Dot(c, rotorNormal) < 0f) c = -c;
            rotorNormal += c;
        }
        if (rotorNormal.sqrMagnitude < 1e-6f) rotorNormal = blades[0].worldNormal;
        rotorNormal.Normalize();
        Vector3 up2 = Vector3.ProjectOnPlane(Vector3.up, rotorNormal);
        if (up2.sqrMagnitude < 0.0001f) up2 = Vector3.ProjectOnPlane(Vector3.forward, rotorNormal);
        up2.Normalize();
        Vector3 right2 = Vector3.Cross(up2, rotorNormal);
        var arms = new List<Image>();
        var angles = new List<float>();
        foreach (var b in blades)
        {
            var arm = NewChild<Image>("Arm_" + b.label, overview);
            var art = arm.rectTransform;
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            art.pivot = new Vector2(0f, 0.5f);
            art.sizeDelta = new Vector2(32, 5);
            art.anchoredPosition = Vector2.zero;
            float angle = Mathf.Atan2(Vector3.Dot(b.worldSpan, up2), Vector3.Dot(b.worldSpan, right2)) * Mathf.Rad2Deg;
            art.localRotation = Quaternion.Euler(0, 0, angle);
            arms.Add(arm);
            angles.Add(angle);
        }
        var hubDot = NewChild<Image>("Hub", overview);
        hubDot.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        hubDot.rectTransform.anchorMin = hubDot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        hubDot.rectTransform.sizeDelta = new Vector2(10, 10);
        var iconDot = NewChild<Image>("RobotDot", overview);
        iconDot.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        iconDot.color = Color.white;
        iconDot.rectTransform.anchorMin = iconDot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        iconDot.rectTransform.sizeDelta = new Vector2(9, 9);

        var map = NewChild<RawImage>("Map", crt);
        map.texture = blades[0].texture;
        Stretch(map.rectTransform, (CanvasW - MapW) / 2, CanvasH - MapH - 10, (CanvasW - MapW) / 2, 10);

        var dot = NewChild<Image>("RobotDot", map.rectTransform);
        dot.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        dot.color = new Color(0.95f, 0.16f, 0.12f, 1f);
        dot.rectTransform.sizeDelta = new Vector2(18, 18);
        var ring = dot.gameObject.AddComponent<Outline>();
        ring.effectColor = new Color(1f, 1f, 1f, 0.9f);
        ring.effectDistance = new Vector2(2f, -2f);

        foreach (var g in canvasGo.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        int hudLayer = LayerMask.NameToLayer("HUD");
        if (hudLayer >= 0)
            foreach (var t in canvasGo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = hudLayer;

        var minimap = canvasGo.AddComponent<BladeMinimap>();
        var so = new SerializedObject(minimap);
        so.FindProperty("robot").objectReferenceValue = crawler.transform;
        so.FindProperty("surfaceMask").intValue = mask;
        so.FindProperty("map").objectReferenceValue = map;
        so.FindProperty("dot").objectReferenceValue = dot.rectTransform;
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("overviewIcon").objectReferenceValue = overview;
        so.FindProperty("overviewDot").objectReferenceValue = iconDot.rectTransform;
        var list = so.FindProperty("blades");
        list.arraySize = blades.Count;
        for (int i = 0; i < blades.Count; i++)
        {
            var e = list.GetArrayElementAtIndex(i);
            var b = blades[i];
            e.FindPropertyRelative("label").stringValue = b.label;
            e.FindPropertyRelative("surface").objectReferenceValue = b.collider;
            e.FindPropertyRelative("outline").objectReferenceValue = b.texture;
            e.FindPropertyRelative("origin").vector3Value = b.origin;
            e.FindPropertyRelative("spanAxis").vector3Value = b.span;
            e.FindPropertyRelative("chordAxis").vector3Value = b.chord;
            e.FindPropertyRelative("spanRange").vector2Value = b.spanRange;
            e.FindPropertyRelative("chordRange").vector2Value = b.chordRange;
            e.FindPropertyRelative("overviewArm").objectReferenceValue = arms[i];
            e.FindPropertyRelative("overviewAngle").floatValue = angles[i];
        }
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(canvasGo.scene);
        Selection.activeGameObject = canvasGo;
        var names = new List<string>();
        foreach (var b in blades) names.Add($"{b.label} = {b.collider.gameObject.name}");
        Debug.Log("Blade minimap added: " + string.Join(", ", names) + ". Save the scene to keep it.");
    }

    static void Fail(string message) => EditorUtility.DisplayDialog("Blade Minimap", message, "OK");

    // Mean and principal directions of a point cloud (power iteration on the covariance matrix)
    static void PrincipalAxes(List<Vector3> pts, out Vector3 mean, out Vector3 first, out Vector3 second)
    {
        mean = Vector3.zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
        foreach (var p in pts)
        {
            Vector3 d = p - mean;
            xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z;
            yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z;
        }
        var c = new Matrix4x4();
        c.SetRow(0, new Vector4(xx, xy, xz, 0));
        c.SetRow(1, new Vector4(xy, yy, yz, 0));
        c.SetRow(2, new Vector4(xz, yz, zz, 0));
        first = Dominant(c, new Vector3(1f, 0.7f, 0.3f));
        float l1 = Vector3.Dot(first, c.MultiplyVector(first));
        var deflated = new Matrix4x4();
        for (int r = 0; r < 3; r++)
            for (int k = 0; k < 3; k++)
                deflated[r, k] = c[r, k] - l1 * first[r] * first[k];
        second = Dominant(deflated, Vector3.Cross(first, new Vector3(0.3f, 1f, 0.6f)));
        second = Vector3.ProjectOnPlane(second, first).normalized;
    }

    static Vector3 Dominant(Matrix4x4 m, Vector3 start)
    {
        Vector3 v = start.normalized;
        for (int i = 0; i < 100; i++)
        {
            Vector3 n = m.MultiplyVector(v);
            if (n.sqrMagnitude < 1e-12f) break;
            v = n.normalized;
        }
        return v;
    }

    static void Ranges(Baked b, out float sMin, out float sMax, out float cMin, out float cMax)
    {
        sMin = cMin = float.MaxValue;
        sMax = cMax = float.MinValue;
        foreach (var p in b.points)
        {
            Vector3 d = p - b.origin;
            float s = Vector3.Dot(d, b.span), c = Vector3.Dot(d, b.chord);
            sMin = Mathf.Min(sMin, s); sMax = Mathf.Max(sMax, s);
            cMin = Mathf.Min(cMin, c); cMax = Mathf.Max(cMax, c);
        }
    }

    // Widest chord within the last 15% of the span towards 'end'
    static float EndWidth(Baked b, float end, float other)
    {
        float limit = end + (other - end) * 0.15f;
        float lo = Mathf.Min(end, limit), hi = Mathf.Max(end, limit);
        float width = 0f;
        foreach (var p in b.points)
        {
            Vector3 d = p - b.origin;
            float s = Vector3.Dot(d, b.span);
            if (s >= lo && s <= hi) width = Mathf.Max(width, Mathf.Abs(Vector3.Dot(d, b.chord)));
        }
        return width;
    }

    static Vector2 Expand(float a, float b, float padFraction)
    {
        float size = Mathf.Max(b - a, 0.0001f);
        float pad = size * padFraction / (1f - 2f * padFraction);
        return new Vector2(a - pad, b + pad);
    }

    static Texture2D Bake(Baked b)
    {
        var px = new Vector2[b.points.Count];
        for (int i = 0; i < px.Length; i++)
        {
            Vector3 d = b.points[i] - b.origin;
            px[i] = new Vector2(Mathf.InverseLerp(b.spanRange.x, b.spanRange.y, Vector3.Dot(d, b.span)) * MapW,
                                Mathf.InverseLerp(b.chordRange.x, b.chordRange.y, Vector3.Dot(d, b.chord)) * MapH);
        }
        var filled = new bool[MapW * MapH];
        for (int t = 0; t + 2 < b.tris.Length; t += 3)
            FillTriangle(filled, px[b.tris[t]], px[b.tris[t + 1]], px[b.tris[t + 2]]);
        filled = Erode(Dilate(filled)); // close tiny gaps between triangles

        var edge = new bool[MapW * MapH];
        for (int y = 0; y < MapH; y++)
            for (int x = 0; x < MapW; x++)
                if (filled[y * MapW + x] && HasEmptyNeighbour(filled, x, y)) edge[y * MapW + x] = true;
        edge = Dilate(edge);

        var tex = new Texture2D(MapW, MapH, TextureFormat.RGBA32, false);
        var pixels = new Color32[MapW * MapH];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = edge[i] ? new Color32(255, 255, 255, 240)
                      : filled[i] ? new Color32(255, 255, 255, 40)
                      : new Color32(0, 0, 0, 0);
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    static float Edge(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

    static void FillTriangle(bool[] filled, Vector2 a, Vector2 b, Vector2 c)
    {
        Mark(filled, a); Mark(filled, b); Mark(filled, c);
        float area = Edge(a, b, c);
        if (Mathf.Abs(area) < 1e-6f) return;
        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int maxX = Mathf.Min(MapW - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int maxY = Mathf.Min(MapH - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float w0 = Edge(b, c, p), w1 = Edge(c, a, p), w2 = Edge(a, b, p);
                if (area > 0 ? (w0 >= 0 && w1 >= 0 && w2 >= 0) : (w0 <= 0 && w1 <= 0 && w2 <= 0))
                    filled[y * MapW + x] = true;
            }
    }

    static void Mark(bool[] filled, Vector2 p)
    {
        int x = Mathf.Clamp((int)p.x, 0, MapW - 1), y = Mathf.Clamp((int)p.y, 0, MapH - 1);
        filled[y * MapW + x] = true;
    }

    static bool HasEmptyNeighbour(bool[] m, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= MapW || ny >= MapH || !m[ny * MapW + nx]) return true;
            }
        return false;
    }

    static bool[] Dilate(bool[] m)
    {
        var r = new bool[m.Length];
        for (int y = 0; y < MapH; y++)
            for (int x = 0; x < MapW; x++)
            {
                bool any = false;
                for (int dy = -1; dy <= 1 && !any; dy++)
                    for (int dx = -1; dx <= 1 && !any; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        any = nx >= 0 && ny >= 0 && nx < MapW && ny < MapH && m[ny * MapW + nx];
                    }
                r[y * MapW + x] = any;
            }
        return r;
    }

    static bool[] Erode(bool[] m)
    {
        var r = new bool[m.Length];
        for (int y = 0; y < MapH; y++)
            for (int x = 0; x < MapW; x++)
                r[y * MapW + x] = m[y * MapW + x] && !HasEmptyNeighbour(m, x, y);
        return r;
    }

    static TextMeshProUGUI Text(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
    {
        var t = NewChild<TextMeshProUGUI>(name, parent);
        if (t.font == null) t.font = TMP_Settings.defaultFontAsset;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        return t;
    }

    static T NewChild<T>(string name, Transform parent) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.AddComponent<T>();
    }

    // Insets from the parent's edges, in canvas pixels
    static void Stretch(RectTransform rt, float left, float top, float right, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }
}
