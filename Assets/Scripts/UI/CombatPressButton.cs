using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectFrontier
{
    /// <summary>A touch button that acts on finger-down (snappier than onClick, which waits for release) and knows if it's held.</summary>
    public sealed class CombatPressButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool Held { get; private set; }
        private int _presses;

        /// <summary>True once per press since the last call.</summary>
        public bool ConsumePress()
        {
            if (_presses == 0) return false;
            _presses = 0;
            return true;
        }

        public void OnPointerDown(PointerEventData e) { Held = true; _presses++; }
        public void OnPointerUp(PointerEventData e) => Held = false;
        public void OnPointerExit(PointerEventData e) => Held = false;
        private void OnDisable() { Held = false; _presses = 0; }
    }
}
