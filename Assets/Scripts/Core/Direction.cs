using System;

namespace CarMatch.Core
{
    public enum Direction
    {
        Up,
        Down,
        Left,
        Right
    }

    public static class DirectionExtensions
    {
        /// <summary>Vector một bước theo hướng (Up = +Y).</summary>
        public static Cell ToOffset(this Direction dir)
        {
            switch (dir)
            {
                case Direction.Up: return new Cell(0, 1);
                case Direction.Down: return new Cell(0, -1);
                case Direction.Left: return new Cell(-1, 0);
                case Direction.Right: return new Cell(1, 0);
                default: throw new ArgumentOutOfRangeException(nameof(dir), dir, null);
            }
        }

        /// <summary>Đọc "up" / "down" / "left" / "right" từ JSON (không phân biệt hoa thường).</summary>
        public static Direction Parse(string value)
        {
            switch (value?.Trim().ToLowerInvariant())
            {
                case "up": return Direction.Up;
                case "down": return Direction.Down;
                case "left": return Direction.Left;
                case "right": return Direction.Right;
                default: throw new FormatException($"Hướng xe không hợp lệ: '{value}'. Dùng up/down/left/right.");
            }
        }
    }
}
