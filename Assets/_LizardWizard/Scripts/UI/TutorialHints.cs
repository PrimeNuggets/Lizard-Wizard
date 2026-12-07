using System;
using System.Collections.Generic;
using UnityEngine;

public enum TutorialStep
{
    Slide,
    Flip,
    TrickBoost,
    ShootEnemy,
    OasisRefill,
    SteamDash,
    ExpandMap,
}

//-- tracks which hints the player already did so bubbles and 2d tips disappear after
public static class TutorialHints
{
    private static readonly HashSet<TutorialStep> completed = new HashSet<TutorialStep>();
    private static Sprite pillSprite;

    public static event Action<TutorialStep> OnCompleted;
    public static event Action OnMissedTrickLanding;

    public static bool IsDone(TutorialStep step) => completed.Contains(step);

    //-- shared 9-sliced rounded pill sprite so hint backgrounds aren't sharp boxes
    //-- https://docs.unity3d.com/ScriptReference/Sprite.Create.html
    public static Sprite PillSprite()
    {
        if (pillSprite != null) return pillSprite;
        const int size = 32, r = 12;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - r));
            float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - r));
            float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        pillSprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        return pillSprite;
    }

    public static void Complete(TutorialStep step)
    {
        if (!completed.Add(step)) return;
        OnCompleted?.Invoke(step);
    }

    //-- player flipped but didnt land clean, lets the 2d hud show the slope tip
    public static void ReportMissedTrickLanding()
    {
        if (IsDone(TutorialStep.TrickBoost)) return;
        OnMissedTrickLanding?.Invoke();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        completed.Clear();
        pillSprite = null;
        OnCompleted = null;
        OnMissedTrickLanding = null;
    }
}
