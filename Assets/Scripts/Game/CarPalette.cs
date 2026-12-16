using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Đổi tên màu trong JSON thành màu hiển thị. Tên lạ vẫn chạy: thử "#rrggbb" và các tên màu HTML,
    /// cuối cùng chọn một màu dự phòng theo tên, nên màn mới dùng màu mới không phải sửa code.
    /// Hai tên lạ có thể rơi vào cùng màu dự phòng; muốn chắc chắn thì ghi thẳng "#rrggbb" trong JSON.
    /// </summary>
    public static class CarPalette
    {
        // Cố ý khác tông với mọi màu có tên bên dưới, để không lẫn với xe không ghép được với nó.
        private static readonly Color[] Fallbacks =
        {
            new Color32(170, 222, 60, 255),  // vàng chanh
            new Color32(26, 128, 122, 255),  // xanh mòng két đậm
            new Color32(212, 60, 214, 255),  // hồng tím
            new Color32(60, 66, 170, 255),   // xanh chàm
            new Color32(134, 32, 58, 255)    // đỏ mận
        };

        public static Color Get(string name)
        {
            string key = name.Trim().ToLowerInvariant();
            switch (key)
            {
                case "red": return new Color32(232, 72, 85, 255);
                case "blue": return new Color32(61, 130, 246, 255);
                case "green": return new Color32(52, 188, 110, 255);
                case "yellow": return new Color32(250, 204, 46, 255);
                case "purple": return new Color32(158, 98, 235, 255);
                case "orange": return new Color32(250, 134, 42, 255);
                case "pink": return new Color32(255, 150, 200, 255);
                case "cyan": return new Color32(64, 214, 230, 255);
                case "brown": return new Color32(140, 92, 58, 255);
                case "white": return new Color32(236, 240, 246, 255);
                case "gray":
                case "grey": return new Color32(150, 156, 168, 255);
                case "black": return new Color32(84, 88, 100, 255); // sáng hơn đen thật để nổi trên nền tối
            }
            if (ColorUtility.TryParseHtmlString(key, out var parsed)) return parsed;

            // string.GetHashCode có thể khác nhau giữa các nền tảng, nên tự cộng dồn cho ổn định.
            uint hash = 17;
            foreach (char c in key) hash = unchecked(hash * 31 + c);
            return Fallbacks[hash % (uint)Fallbacks.Length];
        }
    }
}
