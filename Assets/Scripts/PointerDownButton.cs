using UnityEngine;
using UnityEngine.EventSystems;

namespace NeonSnake
{
    public class PointerDownButton : MonoBehaviour, IPointerDownHandler
    {
        public System.Action OnPressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            OnPressed?.Invoke();
        }
    }
}