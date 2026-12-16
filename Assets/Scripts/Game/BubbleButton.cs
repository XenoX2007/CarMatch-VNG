using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarMatch.Game
{
    /// <summary>
    /// Nút phồng: môi nằm yên, mặt nút (thân + bóng + chữ) lún xuống gần chạm môi khi nhấn và nảy lại khi thả.
    /// Được BubbleUi.AddButton dựng sẵn, không gắn tay trong Editor.
    /// </summary>
    public sealed class BubbleButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const float PressTime = 0.06f;
        private const float ReleaseTime = 0.16f;
        private const float PressedScale = 0.96f;
        private const float LipLeftWhenPressed = 4f;

        private Button _button;
        private Image _lip;
        private Image _body;
        private float _travel; // mặt nút lún được bao nhiêu
        private float _pressed; // 0 = thường, 1 = lún hết cỡ
        private BubbleColors _colors;
        private Coroutine _tween;

        /// <summary>Mặt nút: phần lún xuống khi nhấn. Chữ và icon là con của nó.</summary>
        public RectTransform Face { get; private set; }

        /// <summary>Chữ trên nút; null nếu nút chỉ có icon.</summary>
        public Text Label { get; private set; }

        /// <summary>Hình trên nút; null nếu nút chỉ có chữ.</summary>
        public Image Icon { get; private set; }

        public event Action Clicked;

        public void Init(Button button, Image lip, RectTransform face, Image body, float lipHeight, BubbleColors colors)
        {
            _button = button;
            _lip = lip;
            Face = face;
            _body = body;
            _travel = lipHeight - LipLeftWhenPressed;
            _button.onClick.AddListener(() => Clicked?.Invoke());
            _colors = colors;
        }

        public void SetContent(Text label, Image icon)
        {
            Label = label;
            Icon = icon;
            Paint();
        }

        public bool Interactable
        {
            get => _button.interactable;
            set
            {
                _button.interactable = value;
                Paint();
            }
        }

        public void SetColors(BubbleColors colors)
        {
            _colors = colors;
            Paint();
        }

        private void Paint()
        {
            bool enabled = _button.interactable;
            var colors = enabled ? _colors : BubbleTheme.Disabled;
            _lip.color = colors.Lip;
            _body.color = colors.Body;

            var ink = !enabled ? BubbleTheme.DisabledText : colors.HasOutline ? Color.white : BubbleTheme.Ink;
            if (Icon != null) Icon.color = ink;
            if (Label == null) return;
            Label.color = ink;
            var outline = Label.GetComponent<Outline>();
            outline.enabled = colors.HasOutline;
            outline.effectColor = colors.Outline;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_button.interactable) PressTo(1f, PressTime, Ease.Out);
        }

        public void OnPointerUp(PointerEventData eventData) => PressTo(0f, ReleaseTime, Ease.OutBack);

        // Bấm nút có thể làm bảng chứa nó tắt ngay giữa chừng; coroutine dừng theo, nên trả lại vị trí gốc ở đây.
        private void OnDisable() => SetPressed(0f);

        private void PressTo(float target, float seconds, Func<float, float> ease)
        {
            if (_tween != null) StopCoroutine(_tween);
            if (!isActiveAndEnabled) return; // bảng vừa bị tắt trước khi nhận sự kiện thả
            float from = _pressed;
            _tween = StartCoroutine(Tween.Run(seconds, ease, k => SetPressed(Mathf.LerpUnclamped(from, target, k))));
        }

        private void SetPressed(float amount)
        {
            _pressed = amount;
            Face.anchoredPosition = Vector2.down * (_travel * amount);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(1f, PressedScale, amount);
        }
    }
}
