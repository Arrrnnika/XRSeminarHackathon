using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Shows the logged findings on a TextMeshPro text.
/// Used in two places:
///  - Control room monitor: Max Entries = 0 (all), Newest First = off
///  - Headset HUD (bottom left): Max Entries = 4, Newest First = on
/// Updates automatically when the scene opens and whenever a new entry is logged.
/// </summary>
public class InspectionLogDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [Tooltip("How many entries to show. 0 = all.")]
    [SerializeField] private int maxEntries = 0;
    [SerializeField] private bool newestFirst = false;
    [SerializeField] private string emptyText = "No findings yet.";
    [Tooltip("Leave out the oldest shown entries while the text would not fit into its box")]
    [SerializeField] private bool dropOldestToFit = true;

    private void OnEnable()
    {
        InspectionLog.EntryAdded += OnEntryAdded;
        Refresh();
    }

    private void OnDisable()
    {
        InspectionLog.EntryAdded -= OnEntryAdded;
    }

    private void OnEntryAdded(InspectionEntry entry) => Refresh();

    public void Refresh()
    {
        var entries = InspectionLog.Entries;
        if (entries.Count == 0)
        {
            text.text = emptyText;
            return;
        }

        int count = maxEntries > 0 ? Mathf.Min(maxEntries, entries.Count) : entries.Count;
        var lines = new List<string>(); //newest first

        for (int i = 0; i < count; i++)
        {
            InspectionEntry entry = entries[entries.Count - 1 - i];
            lines.Add($"{entry.time}  {entry.spotId}: {entry.action}");
        }

        //an entry that wraps onto two lines could push the last one out of the box: drop the oldest until it fits
        string result = Join(lines);
        while (dropOldestToFit && lines.Count > 1 && !Fits(result))
        {
            lines.RemoveAt(lines.Count - 1);
            result = Join(lines);
        }

        text.text = result;
    }

    //newest first, or oldest first (newest at the bottom)
    private string Join(List<string> newestFirstLines)
    {
        var ordered = new List<string>(newestFirstLines);
        if (!newestFirst) ordered.Reverse();
        return string.Join("\n", ordered);
    }

    private bool Fits(string candidate)
    {
        Rect rect = text.rectTransform.rect;
        Vector4 margin = text.margin; //left, top, right, bottom
        float width = rect.width - margin.x - margin.z;
        float height = rect.height - margin.y - margin.w;
        if (width <= 0f || height <= 0f)
            return true; //no layout yet, can't tell
        return text.GetPreferredValues(candidate, width, 0f).y <= height + 0.5f;
    }
}