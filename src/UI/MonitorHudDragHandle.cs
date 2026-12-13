using UnityEngine;
using UnityEngine.EventSystems;

namespace more_medicine.UI
{
    /// <summary>挂在顶部透明拖动层上，把 EventSystem 的拖动事件转给窗口控制器。</summary>
    public sealed class MonitorHudDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public MonitorHudWindow Window;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Window != null)
            {
                Window.BeginMove(eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Window != null)
            {
                Window.Move(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Window != null)
            {
                Window.EndMove();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left
                && eventData.clickCount == 2
                && Window != null)
            {
                Window.ResetLayout();
            }
        }
    }
}
