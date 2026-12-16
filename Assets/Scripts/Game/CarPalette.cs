using UnityEngine;

namespace CarMatch.Game
{
    public enum CarSymbol { Circle, Triangle, Square, Diamond, Star, Plus }

    /// <summary>
    /// Đổi tên màu (xem CarColors) thành màu hiển thị và ký hiệu trên nóc xe.
    /// Ký hiệu giúp người mù màu phân biệt xe; 5 màn chính chỉ dùng 6 màu đầu nên mỗi màu một ký hiệu riêng.
    /// </summary>
    public static class CarPalette
    {
        public static (Color color, CarSymbol symbol) Get(string name)
        {
            switch (name)
            {
                case "red": return (new Color32(226, 54, 70, 255), CarSymbol.Circle);
                case "blue": return (new Color32(61, 130, 246, 255), CarSymbol.Triangle);
                case "green": return (new Color32(90, 205, 120, 255), CarSymbol.Square);
                case "yellow": return (new Color32(255, 224, 90, 255), CarSymbol.Diamond);
                case "purple": return (new Color32(134, 70, 196, 255), CarSymbol.Star);
                case "orange": return (new Color32(240, 120, 30, 255), CarSymbol.Plus);
                case "pink": return (new Color32(255, 150, 200, 255), CarSymbol.Circle);
                case "cyan": return (new Color32(64, 214, 230, 255), CarSymbol.Triangle);
                case "brown": return (new Color32(140, 92, 58, 255), CarSymbol.Square);
                case "white": return (new Color32(236, 240, 246, 255), CarSymbol.Diamond);
                default: return (Color.gray, CarSymbol.Circle); // thêm màu vào CarColors thì thêm cả ở đây
            }
        }
    }
}
