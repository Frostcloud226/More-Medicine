using UnityEngine;
using UnityEngine.EventSystems;

namespace more_medicine.UI
{
    /// <summary>挂在右下角缩放手柄上，把拖动事件转给窗口控制器。</summary>
    public sealed class MonitorHudResizeHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public MonitorHudWindow Window;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Window != null)
            {
                Window.BeginResize(eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Window != null)
            {
                Window.Resize(eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Window != null)
            {
                Window.EndResize();
            }
        }
    }
}
