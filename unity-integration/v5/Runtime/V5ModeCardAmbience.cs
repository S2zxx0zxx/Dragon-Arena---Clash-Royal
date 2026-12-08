using UnityEngine;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Animation owns only the color of a decorative, non-interactive image.
    [DisallowMultipleComponent]
    public sealed class V5ModeCardAmbience : MonoBehaviour
    {
        [SerializeField] private Image decoration;
        [SerializeField] private Color accent = Color.white;
        [SerializeField] private int phase;
        private float elapsed;

        public void Configure(Image image, int cardIndex)
        {
            decoration = image;
            accent = image.color;
            phase = cardIndex;
            Apply(0f);
        }

        private void OnEnable()
        {
            elapsed = 0f;
            Apply(0f);
        }

        private void Update()
        {
            elapsed = (elapsed + Time.unscaledDeltaTime) % 6f;
            Apply(elapsed);
        }

        private void Apply(float seconds)
        {
            if (!decoration) return;
            var color = accent;
            color.a = 0.15f + 0.065f * Mathf.Sin(seconds * Mathf.PI / 3f + phase * 1.7f);
            decoration.color = color;
        }
    }
}
