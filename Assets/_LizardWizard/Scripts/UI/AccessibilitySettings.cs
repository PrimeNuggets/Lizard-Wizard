using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

//-- arachnophobia mode and dyslexia font, both saved in PlayerPrefs
public static class AccessibilitySettings
{
    private const string ArachnophobiaKey = "Accessibility.Arachnophobia";
    private const string DyslexiaFontKey = "Accessibility.DyslexiaFont";

    //-- every text we swapped and its old font, so turning the option off puts them back
    private static readonly Dictionary<TMP_Text, (TMP_FontAsset font, Material material)> OriginalFonts = new();
    private static readonly HashSet<TMP_Text> PendingText = new();
    private static TMP_FontAsset dyslexiaFont;

    public static event Action<bool> ArachnophobiaChanged; //-- SpiderLegVisibility listens to this
    public static bool Arachnophobia => PlayerPrefs.GetInt(ArachnophobiaKey) == 1;
    public static bool DyslexiaFont => PlayerPrefs.GetInt(DyslexiaFontKey) == 1;

    //-- clears the static stuff when play mode starts, for when domain reload is off in the editor
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(QueueNewText);
        OriginalFonts.Clear();
        PendingText.Clear();
        dyslexiaFont = null;
        ArachnophobiaChanged = null;
    }

    public static void ToggleArachnophobia()
    {
        bool enabled = !Arachnophobia;
        PlayerPrefs.SetInt(ArachnophobiaKey, enabled ? 1 : 0);
        PlayerPrefs.Save();
        ArachnophobiaChanged?.Invoke(enabled);
    }

    public static void InitializeFont(TMP_FontAsset font)
    {
        if (font == null) return;
        dyslexiaFont = font;
        if (DyslexiaFont) ApplyFontToScene();
    }

    public static void ToggleDyslexiaFont()
    {
        if (dyslexiaFont == null) return;
        bool enabled = !DyslexiaFont;
        PlayerPrefs.SetInt(DyslexiaFontKey, enabled ? 1 : 0);
        PlayerPrefs.Save();

        if (enabled)
        {
            ApplyFontToScene();
            return;
        }

        //-- turned off: stop catching new text and put the old fonts back
        TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(QueueNewText);
        foreach (var entry in OriginalFonts)
        {
            TMP_Text text = entry.Key;
            if (text == null) continue;
            text.font = entry.Value.font;
            if (entry.Value.material != null) text.fontSharedMaterial = entry.Value.material;
        }
        OriginalFonts.Clear();
        PendingText.Clear();
    }

    public static TMP_FontAsset GetOriginalFont(TMP_Text text)
    {
        return OriginalFonts.TryGetValue(text, out var original) ? original.font : text.font;
    }

    //-- swap everything that exists now, then catch any text that gets made or changed later
    private static void ApplyFontToScene()
    {
        foreach (TMP_Text text in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            ApplyFont(text);
        TMPro_EventManager.TEXT_CHANGED_EVENT.Add(QueueNewText);
    }

    private static void QueueNewText(UnityEngine.Object changed)
    {
        if (changed is TMP_Text text && !OriginalFonts.ContainsKey(text))
            PendingText.Add(text);
    }

    //-- wait until the canvas is done rebuilding before swapping its fonts
    public static void ApplyPendingFontChanges()
    {
        if (PendingText.Count == 0) return;
        foreach (TMP_Text text in PendingText)
            ApplyFont(text);
        PendingText.Clear();
    }

    private static void ApplyFont(TMP_Text text)
    {
        if (text == null || OriginalFonts.ContainsKey(text)) return;
        OriginalFonts.Add(text, (text.font, text.fontSharedMaterial));
        text.font = dyslexiaFont;
    }
}
