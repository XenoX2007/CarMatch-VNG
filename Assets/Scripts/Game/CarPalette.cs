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
        public static (BubbleColors colors, CarSymbol symbol) Get(string name)
        {
            switch (name)
            {
                case "red": return (new BubbleColors(BubbleTheme.Hex(0xFF5D73), BubbleTheme.Hex(0xD63A55)), CarSymbol.Circle);
                case "blue": return (new BubbleColors(BubbleTheme.Hex(0x3FA9FF), BubbleTheme.Hex(0x1F7FD6)), CarSymbol.Triangle);
                case "green": return (new BubbleColors(BubbleTheme.Hex(0x3DD47D), BubbleTheme.Hex(0x1FA65A)), CarSymbol.Square);
                case "yellow": return (new BubbleColors(BubbleTheme.Hex(0xFFD23F), BubbleTheme.Hex(0xE0A61A)), CarSymbol.Diamond);
                case "purple": return (new BubbleColors(BubbleTheme.Hex(0xA77BFF), BubbleTheme.Hex(0x7A4FE0)), CarSymbol.Star);
                case "orange": return (new BubbleColors(BubbleTheme.Hex(0xFF9F3D), BubbleTheme.Hex(0xE0761A)), CarSymbol.Plus);
                case "pink": return (WithDarkLip(255, 150, 200), CarSymbol.Circle);
                case "cyan": return (WithDarkLip(64, 214, 230), CarSymbol.Triangle);
                case "brown": return (WithDarkLip(140, 92, 58), CarSymbol.Square);
                case "white": return (WithDarkLip(236, 240, 246), CarSymbol.Diamond);
                default: return (WithDarkLip(128, 128, 128), CarSymbol.Circle); // thêm màu vào CarColors thì thêm cả ở đây
            }
        }

        private static BubbleColors WithDarkLip(byte r, byte g, byte b)
        {
            Color body = new Color32(r, g, b, 255);
            return new BubbleColors(body, Color.Lerp(body, Color.black, 0.2f));
        }
    }
}
