using System.Collections;
using System.Collections.Generic;
using ScreenEffects;
using UnityEngine;

[DisallowMultipleComponent]
public class PaletteReciever : MonoBehaviour
{
    [SerializeField] private Renderer[] renderers;

    private readonly List<Material> materials = new();
    private readonly List<Color> originalColors = new();
    private readonly List<Color> originalEmissionColors = new();
    private readonly List<Material[]> originalAssignments = new();

    //-- the toon shader adds emission on top, so red emission tints the whole lizard
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private Coroutine sequence;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        foreach (var render in renderers)
        {
            if (render == null)
            {
                originalAssignments.Add(null);
                continue;
            }

            originalAssignments.Add(render.sharedMaterials);

            Material[] copies = render.sharedMaterials;

            for (int i = 0; i < copies.Length; i++)
            {
                if (copies[i] == null) continue;

                copies[i] = new Material(copies[i]);
                materials.Add(copies[i]);
                originalColors.Add(copies[i].color);
                originalEmissionColors.Add(
                    copies[i].HasProperty(EmissionColor) ?
                        copies[i].GetColor(EmissionColor) :
                        Color.black
                );
            }

            render.sharedMaterials = copies;
        }
    }

    private void ApplyEmission(Color color, float strength)
    {
        for (int i = 0; i < materials.Count; i++)
        {
            Material material = materials[i];
            if (material == null || !material.HasProperty(EmissionColor)) continue;

            material.SetColor(EmissionColor, Color.Lerp(originalEmissionColors[i], color, strength * (1f - color.a)));
        }
    }

    public void Inflict(PaletteFX[] palette)
    {
        if (!isActiveAndEnabled || palette == null || palette.Length == 0) return;

        if (sequence != null)
        {
            StopCoroutine(sequence);
            sequence = null;
        }

        RestoreColors();
        sequence = StartCoroutine(PlayPalette(palette));
    }

    private IEnumerator PlayPalette(PaletteFX[] palette)
    {
        yield return null;

        foreach (var entry in palette)
        {
            if (entry == null || entry.frames <= 0f) continue;

            float duration = entry.frames / 60f;

            if (duration <= 0f) continue;
            RestoreColors();

            float elapsed = 0f;

            ApplyColor(entry.color, 0f);
            while (elapsed < duration)
            {
                float fade = entry.fadeOut ? Mathf.Clamp01(elapsed / duration) : 0f;
                if (entry.blink)
                {
                    bool flashOn = Mathf.Repeat(elapsed * entry.blinksPerSecond, 1f) < 0.5f;

                    ApplyEmission(entry.color, flashOn ? 1f - fade : 0f);
                } else ApplyColor(entry.color, fade);
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

        RestoreColors();
        sequence = null;
    }

    private void ApplyColor(Color color, float fade)
    {
        float strength = (1f - fade) * (1f - color.a);
        for (int i = 0; i < materials.Count; i++)
        {
            if (materials[i] == null) continue;

            Color tint = color;
            tint.a = originalColors[i].a;

            materials[i].color = Color.Lerp(tint, originalColors[i], strength);
        }
    }
    private void RestoreColors()
    {
        for (int i = 0; i < materials.Count; i++)
        {
            Material material = materials[i];
            if (material == null) continue;
            
            material.color = originalColors[i];
            if (material.HasProperty(EmissionColor))
            {
                material.SetColor(EmissionColor, originalEmissionColors[i]);
            }
        }
    }
    void OnDisable()
    {
        if (sequence != null)
        {
            StopCoroutine(sequence);
            sequence = null;
        }
        RestoreColors();
    }
    void OnDestroy()
    {
        for (int i = 0; i < originalAssignments.Count; i++)
        {
            if (renderers[i] == null || originalAssignments[i] == null) continue;

            renderers[i].sharedMaterials = originalAssignments[i];
        }
        foreach (var material in materials)
        {
            if (material != null) Destroy(material);
        }
    }
}
