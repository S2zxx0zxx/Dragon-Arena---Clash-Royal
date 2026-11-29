using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonArena.V5
{
    // Attach to the SAME object as the verified existing ScrollRect, not a card
    // or its child. Observe drag events without forwarding/replacing ScrollRect.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ScrollRect))]
    public sealed class V5ModeScrollGuard : MonoBehaviour, IBeginDragHandler, IEndDragHandler
    {
        private readonly System.Collections.Generic.HashSet<int> pointers =
            new System.Collections.Generic.HashSet<int>();
        private float suppressUntil;
        [SerializeField, Range(0f,0.5f)] private float postDragSeconds=0.2f;

        public bool AllowsCardTap
        {
            get
            {
                if(!isActiveAndEnabled || pointers.Count!=0 || Time.unscaledTime<suppressUntil)
                    return false;
                var scroll=GetComponent<ScrollRect>();
                return scroll && scroll.velocity.sqrMagnitude<1f;
            }
        }
        public void OnBeginDrag(PointerEventData data)
        {
            if(data!=null)pointers.Add(data.pointerId);
        }
        public void OnEndDrag(PointerEventData data)
        {
            if(data!=null && pointers.Remove(data.pointerId))
                suppressUntil=Time.unscaledTime+Mathf.Clamp(postDragSeconds,0f,0.5f);
        }
        private void OnDisable()
        {
            pointers.Clear();
            suppressUntil=Time.unscaledTime+Mathf.Clamp(postDragSeconds,0f,0.5f);
        }
        private void OnApplicationFocus(bool focused)
        {
            if(!focused)
            {
                pointers.Clear();
                suppressUntil=Time.unscaledTime+Mathf.Clamp(postDragSeconds,0f,0.5f);
            }
        }
        private void OnApplicationPause(bool paused)
        {
            if(paused)OnApplicationFocus(false);
        }
    }
}
