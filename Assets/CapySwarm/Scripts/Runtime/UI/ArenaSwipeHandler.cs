using UnityEngine;
using UnityEngine.EventSystems;

namespace CapySwarm.UI
{
    [DisallowMultipleComponent]
    public sealed class ArenaSwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private ArenaSelectController _controller;

        private Vector2 _pressPosition;

        public void OnBeginDrag(PointerEventData eventData)
        {
            _pressPosition = eventData.pressPosition;
        }

        public void OnDrag(PointerEventData eventData)
        {
            // uGUI requires IDragHandler to choose this object as pointerDrag; movement is handled on release.
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_controller != null)
                _controller.HandleSwipe(eventData.position - _pressPosition);
        }
    }
}
