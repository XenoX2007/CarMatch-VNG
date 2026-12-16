using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>Màu của một khối bubble: thân, môi (bản đậm hơn nằm lệch xuống dưới) và viền chữ trên thân.</summary>
    public readonly struct BubbleColors
    {
        public readonly Color Body;
        public readonly Color Lip;
        public readonly Color Outline;

        public BubbleColors(Color body, Color lip, Color outline = default)
        {
            Body = body;
            Lip = lip;
            Outline = outline;
        }

        /// <summary>Nền màu thì chữ trắng có viền; nền trắng và nền xám (không khai viền) thì chữ tối, không viền.</summary>
        public bool HasOutline => Outline.a > 0f;
    }

    /// <summary>
    /// Mọi màu của giao diện, theo Docs/UI_BUBBLE.md mục 2. Màu từng loại xe nằm ở CarPalette.
    /// Chỉ chứa màu (kiểu giá trị) nên để static được; texture thì không, xem ShapeSprites.
    /// </summary>
    public static class BubbleTheme
    {
        // Nền và bãi
        public static readonly Color Sky = Hex(0x8ED6FF);
        public static readonly Color Hill = Hex(0x5DBDF5);
        public static readonly BubbleColors Lot = new BubbleColors(Hex(0xEAF6FF), Hex(0xB4DAF2));
        public static readonly Color Cell = Hex(0xD2EAFB);
        public static readonly BubbleColors Wall = new BubbleColors(Hex(0x6B7AA8), Hex(0x48568A));
        public static readonly Color WallGloss = Hex(0x98A5CC);
        public static readonly BubbleColors Road = new BubbleColors(Hex(0x4B5A92), Hex(0x344071));
        public static readonly Color RoadLine = Hex(0xFFE27A);
        public static readonly BubbleColors Garage = new BubbleColors(Hex(0xB79CFF), Hex(0x8B6BE8));
        public static readonly BubbleColors EmptyGarage = new BubbleColors(Hex(0xD8D3EC), Hex(0xA9A2C6));
        public static readonly Color EmptyGarageText = Hex(0x6E6A8A);
        public static readonly BubbleColors Tray = new BubbleColors(Hex(0xFFFFFF), Hex(0x6FB8E6));
        public static readonly Color Slot = Hex(0xE1EFFB);
        public static readonly Color DangerSlot = Hex(0xFFE0E5);
        public static readonly Color LightOn = Hex(0xFFF6B0);
        public static readonly Color LightOff = Hex(0x8E94AC);

        // Chữ
        public static readonly Color Ink = Hex(0x24265A);
        public static readonly Color InkSoft = Hex(0x4A4E86);

        // Nút và bảng
        public static readonly BubbleColors Primary = new BubbleColors(Hex(0x3DD47D), Hex(0x1FA65A), Hex(0x137A3F));
        public static readonly BubbleColors Accent = new BubbleColors(Hex(0xFF9F3D), Hex(0xE0761A), Hex(0xA44F0A));
        public static readonly BubbleColors Danger = new BubbleColors(Hex(0xFF5D73), Hex(0xD63A55), Hex(0xA1243C));
        public static readonly BubbleColors Info = new BubbleColors(Hex(0x3FA9FF), Hex(0x1F7FD6), Hex(0x145A9E));
        public static readonly BubbleColors Secondary = new BubbleColors(Hex(0xFFFFFF), Hex(0xB9D3EA));
        /// <summary>Nút phụ nằm trên bảng trắng: thân hơi xanh, vì thân trắng thì chìm mất vào bảng.</summary>
        public static readonly BubbleColors SecondaryOnPanel = new BubbleColors(Hex(0xEAF6FF), Hex(0xB9D3EA));
        public static readonly BubbleColors SecondaryOnSky = new BubbleColors(Hex(0xFFFFFF), Hex(0x6FB8E6));
        public static readonly BubbleColors Disabled = new BubbleColors(Hex(0xD5DCE8), Hex(0xB3BDCC));
        public static readonly Color DisabledText = Hex(0x7D879B);
        public static readonly Color Overlay = WithAlpha(Ink, 0.55f);
        public static readonly Color Gloss = WithAlpha(Color.white, 0.5f);

        public static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        /// <summary>0xRRGGBB thành Color, để màu trong code chép thẳng được từ bảng màu.</summary>
        public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
