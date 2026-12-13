using UnityEngine;
using UnityEngine.EventSystems;

namespace more_medicine.UI
{
    /// <summary>
    /// 监护仪 HUD 的窗口控制器：拖动顶部功能栏移动，拖右下角手柄等比缩放。
    /// 顶层 root 的尺寸 = 基础内容尺寸 × Scale，内容挂在 Content 上统一缩放；
    /// 位置和大小写入 PlayerPrefs，下次穿戴时恢复。双击顶部功能栏可复位。
    /// </summary>
    public sealed class MonitorHudWindow : MonoBehaviour
    {
        private const string PositionXKey = "more_medicine.ecg_monitor.hud_x";
        private const string PositionYKey = "more_medicine.ecg_monitor.hud_y";
        private const string ScaleKey = "more_medicine.ecg_monitor.hud_scale";

        private const float EdgeMargin = 18f;
        private const float MinScale = 0.6f;
        private const float MaxScale = 2f;
        private const float AbsoluteMinScale = 0.2f;

        public RectTransform Content;
        public Vector2 BaseSize = new Vector2(620f, 452f);

        private RectTransform window;
        private RectTransform parent;
        private Vector2 dragStartPointer;
        private Vector2 dragStartPosition;
        private Vector2 resizeStartPointer;
        private float resizeStartDesiredScale;
        private float desiredScale = 1f;
        private Vector2 lastParentSize;
        private bool dragging;
        private bool resizing;
        private bool initialized;

        public void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            window = (RectTransform)transform;
            parent = window.parent as RectTransform;

            window.anchorMin = new Vector2(0f, 1f);
            window.anchorMax = new Vector2(0f, 1f);
            window.pivot = new Vector2(0f, 1f);

            desiredScale = Mathf.Clamp(PlayerPrefs.GetFloat(ScaleKey, 1f), MinScale, MaxScale);
            ApplyScale(desiredScale);

            float defaultX = ParentSize().x - EdgeMargin - window.sizeDelta.x;
            window.anchoredPosition = new Vector2(
                PlayerPrefs.GetFloat(PositionXKey, defaultX),
                PlayerPrefs.GetFloat(PositionYKey, -EdgeMargin));
            ClampToParent();
            lastParentSize = ParentSize();
            Save();
        }

        public void BeginMove(PointerEventData eventData)
        {
            if (window == null || !TryPointerLocal(eventData, out Vector2 local))
            {
                return;
            }

            dragging = true;
            dragStartPointer = local;
            dragStartPosition = window.anchoredPosition;
        }

        public void Move(PointerEventData eventData)
        {
            if (!dragging || window == null || !TryPointerLocal(eventData, out Vector2 local))
            {
                return;
            }

            window.anchoredPosition = dragStartPosition + (local - dragStartPointer);
            ClampToParent();
        }

        public void EndMove()
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            Save();
        }

        public void BeginResize(PointerEventData eventData)
        {
            if (window == null || !TryPointerLocal(eventData, out Vector2 local))
            {
                return;
            }

            resizing = true;
            resizeStartPointer = local;
            resizeStartDesiredScale = desiredScale;
        }

        public void Resize(PointerEventData eventData)
        {
            if (!resizing || window == null || !TryPointerLocal(eventData, out Vector2 local))
            {
                return;
            }

            // 沿内容对角线投影，保证宽高比不变，拖动角时手感更自然。
            Vector2 delta = local - resizeStartPointer;
            float denominator = BaseSize.x * BaseSize.x + BaseSize.y * BaseSize.y;
            float scaleDelta = (delta.x * BaseSize.x - delta.y * BaseSize.y) / Mathf.Max(1f, denominator);
            ApplyScale(resizeStartDesiredScale + scaleDelta);
            ClampToParent();
        }

        public void EndResize()
        {
            if (!resizing)
            {
                return;
            }

            resizing = false;
            Save();
        }

        public void ResetLayout()
        {
            if (window == null)
            {
                return;
            }

            desiredScale = 1f;
            ApplyScale(desiredScale);
            window.anchoredPosition = new Vector2(
                ParentSize().x - EdgeMargin - window.sizeDelta.x,
                -EdgeMargin);
            ClampToParent();
            Save();
        }

        private void LateUpdate()
        {
            if (!initialized || window == null)
            {
                return;
            }

            Vector2 size = ParentSize();
            if (size == lastParentSize)
            {
                return;
            }

            lastParentSize = size;
            ApplyScale(desiredScale);
            ClampToParent();
            Save();
        }

        private void ApplyScale(float scale)
        {
            if (window == null)
            {
                return;
            }

            desiredScale = Mathf.Clamp(scale, MinScale, MaxScale);
            float fit = FitScale();
            float actual = Mathf.Max(AbsoluteMinScale, Mathf.Min(desiredScale, fit));
            window.sizeDelta = BaseSize * actual;

            if (Content != null)
            {
                Content.localScale = new Vector3(actual, actual, 1f);
            }
        }

        private void ClampToParent()
        {
            if (window == null || parent == null)
            {
                return;
            }

            Vector2 size = ParentSize();
            Vector2 panel = window.sizeDelta;
            float maxX = Mathf.Max(0f, size.x - panel.x);
            float minY = -Mathf.Max(0f, size.y - panel.y);
            window.anchoredPosition = new Vector2(
                Mathf.Clamp(window.anchoredPosition.x, 0f, maxX),
                Mathf.Clamp(window.anchoredPosition.y, minY, 0f));
        }

        private float FitScale()
        {
            Vector2 size = ParentSize();
            if (BaseSize.x <= 0f || BaseSize.y <= 0f)
            {
                return MaxScale;
            }

            return Mathf.Min(size.x / BaseSize.x, size.y / BaseSize.y);
        }

        private Vector2 ParentSize()
        {
            if (parent != null)
            {
                Vector2 size = parent.rect.size;
                if (size.x > 1f && size.y > 1f)
                {
                    return size;
                }
            }

            return new Vector2(Screen.width, Screen.height);
        }

        private bool TryPointerLocal(PointerEventData eventData, out Vector2 local)
        {
            local = Vector2.zero;
            if (parent == null)
            {
                return false;
            }

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent,
                eventData.position,
                eventData.pressEventCamera,
                out local);
        }

        private void Save()
        {
            if (window == null)
            {
                return;
            }

            PlayerPrefs.SetFloat(PositionXKey, window.anchoredPosition.x);
            PlayerPrefs.SetFloat(PositionYKey, window.anchoredPosition.y);
            PlayerPrefs.SetFloat(
                ScaleKey,
                window.sizeDelta.x / Mathf.Max(1f, BaseSize.x));
            PlayerPrefs.Save();
        }
    }

}
