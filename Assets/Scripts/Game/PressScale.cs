using UnityEngine;
using UnityEngine.EventSystems;

namespace CarMatch.Game
{
    /// <summary>Nút lún nhẹ khi nhấn và nảy lại khi thả. Gắn cùng GameObject với Button.</summary>
    public sealed class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private Coroutine _tween;

        public void OnPointerDown(PointerEventData eventData) => ScaleTo(0.94f, 0.06f, Ease.Out);
        public void OnPointerUp(PointerEventData eventData) => ScaleTo(1f, 0.16f, Ease.OutBack);

        // Bấm nút có thể làm bảng chứa nó tắt ngay giữa chừng; coroutine dừng theo, nên trả lại cỡ gốc ở đây.
        private void OnDisable() => transform.localScale = Vector3.one;

        private void ScaleTo(float target, float seconds, System.Func<float, float> ease)
        {
            if (_tween != null) StopCoroutine(_tween);
            if (!isActiveAndEnabled) return; // bảng vừa bị tắt trước khi nhận sự kiện thả
            float from = transform.localScale.x;
            _tween = StartCoroutine(Tween.Run(seconds, ease, k => transform.localScale = Vector3.one * Mathf.LerpUnclamped(from, target, k)));
        }
    }
}
