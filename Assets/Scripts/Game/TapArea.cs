using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CarMatch.Game
{
    /// <summary>
    /// Tấm UI trong suốt phủ cả màn hình, nằm dưới mọi nút: báo vị trí mỗi lần nhấn chuột hoặc chạm.
    /// Dùng chung EventSystem với các nút nên bảng kết quả/chọn màn tự che bãi xe, và mỗi ngón tay
    /// là một lần chạm riêng (đọc Pointer.current thì chỉ thấy ngón chính).
    /// Cần một Image (alpha 0, Raycast Target bật) trên cùng GameObject.
    /// </summary>
    public sealed class TapArea : MonoBehaviour, IPointerDownHandler
    {
        /// <summary>Vị trí nhấn, tính bằng pixel màn hình. Báo ngay khi nhấn xuống, không đợi nhả ra.</summary>
        public event Action<Vector2> Pressed;

        public void OnPointerDown(PointerEventData eventData)
        {
            // Chạm ngón tay cũng tính là Left; chuột phải/giữa thì bỏ qua (trên web, chuột phải mở menu trình duyệt).
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Pressed?.Invoke(eventData.position);
        }
    }
}
