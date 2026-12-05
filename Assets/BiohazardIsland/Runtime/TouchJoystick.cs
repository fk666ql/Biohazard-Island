using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BiohazardIsland
{
    /// <summary>单浮动摇杆控件，其他手指仍可独立操作界面按钮。</summary>
    public sealed class TouchJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public static Vector2 Value { get; private set; }

        [SerializeField] private RectTransform area;
        [SerializeField] private RectTransform knob;
        [SerializeField] private float radius;
        private int activePointer = int.MinValue;

        public void Initialize(RectTransform knobTransform)
        {
            area = (RectTransform)transform;
            knob = knobTransform;
            radius = area.rect.width * 0.31f;
            Value = Vector2.zero;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            activePointer = eventData.pointerId;
            Track(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointer) Track(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointer) return;
            activePointer = int.MinValue;
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
        }

        private void Track(PointerEventData eventData)
        {
            if (area == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position, eventData.pressEventCamera, out local)) return;
            Value = DeviceLayout.NormalizeStick(local, radius);
            if (knob != null) knob.anchoredPosition = Value * radius;
        }

        private void OnDisable()
        {
            activePointer = int.MinValue;
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
        }
    }
}
