using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ScreenEffects {
    public class ColoredVignette : MonoBehaviour
    {
        public static ColoredVignette Instance { get; private set; }
        [SerializeField] private Image img;
        private Material material;
        private Coroutine tintRoutine;
        // Start is called once before the first execution of Update after the MonoBehaviour is created
        void Awake()
        {
            Instance = this;

            material = new Material(img.material);
            img.material = material;

            material.SetFloat("_Intensity", 0f);
        }

        public void Tint(Color color, float intensity = 0.77f, float thickness = 0.33f, float duration = 0.1f, float fadeOut = 0.4f)
        {
            if (tintRoutine != null) StopCoroutine(tintRoutine);
            material.SetColor("_TintColor", color);
            material.SetFloat("_Thickness", thickness);

            tintRoutine = StartCoroutine(TintRoutine(intensity, duration, fadeOut));
        }

        private IEnumerator TintRoutine(float intensity, float duration, float fadeOut)
        {
            material.SetFloat("_Intensity", intensity);

            yield return new WaitForSecondsRealtime(duration);

            float elapsed = 0f;

            while (elapsed < fadeOut)
            {
                elapsed += Time.unscaledDeltaTime;

                material.SetFloat("_Intensity", Mathf.Lerp(intensity, 0f, elapsed / fadeOut));

                yield return null;
            }

            material.SetFloat("_Intensity", 0f);
            tintRoutine = null;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            Destroy(material);
        }
    }
}
