using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HellFall
{
    /// <summary>Reports the moment the player lets go of a slider, which Slider itself has no event for.</summary>
    public class SliderReleaseHandler : MonoBehaviour, IPointerUpHandler
    {
        private Action _onReleased;

        public static void Set(Slider slider, Action onReleased)
        {
            if (!slider.TryGetComponent(out SliderReleaseHandler handler))
                handler = slider.gameObject.AddComponent<SliderReleaseHandler>();
            handler._onReleased = onReleased;
        }

        public void OnPointerUp(PointerEventData eventData) => _onReleased?.Invoke();
    }
}
