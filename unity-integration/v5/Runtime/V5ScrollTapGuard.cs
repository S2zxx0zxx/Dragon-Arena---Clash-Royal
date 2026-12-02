using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonArena.V5
{
    [DisallowMultipleComponent]
    public sealed class V5ScrollTapGuard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private bool dragging;
        private float lastDragRealtime = -10f;
        private ScrollRect scroll;

        private void Awake()
        {
            scroll = GetComponent<ScrollRect>();
            if (scroll) scroll.onValueChanged.AddListener(_ => lastDragRealtime = Time.unscaledTime);
        }

        public bool AllowsTap => !dragging && (Time.unscaledTime - lastDragRealtime >= 0.2f);

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragging = true;
            lastDragRealtime = Time.unscaledTime;
        }

        public void OnDrag(PointerEventData eventData)
        {
            lastDragRealtime = Time.unscaledTime;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            dragging = false;
            lastDragRealtime = Time.unscaledTime;
        }

        public void OnScroll(PointerEventData eventData)
        {
            lastDragRealtime = Time.unscaledTime;
        }
    }
}
