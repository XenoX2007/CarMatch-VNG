using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>
    /// Một chiếc xe, bất biến. Xe chiếm <see cref="Length"/> ô bắt đầu từ <see cref="Origin"/>
    /// và kéo dài theo <see cref="Direction"/>; ô cuối cùng là đầu xe (<see cref="Head"/>).
    /// Ví dụ {x:0, y:1, length:2, dir:"up"} chiếm (0,1) và (0,2), đầu xe ở (0,2).
    /// Màu là chuỗi (lấy thẳng từ JSON) để thêm màu mới không phải sửa code logic.
    /// </summary>
    public sealed class Car
    {
        public int Id { get; }
        public Cell Origin { get; }
        public int Length { get; }
        public Direction Direction { get; }
        public string Color { get; }

        public Car(int id, Cell origin, int length, Direction direction, string color)
        {
            if (length < 1) throw new ArgumentOutOfRangeException(nameof(length), length, "A car must be at least 1 cell long.");
            if (string.IsNullOrWhiteSpace(color)) throw new ArgumentException("A car must have a color.", nameof(color));

            Id = id;
            Origin = origin;
            Length = length;
            Direction = direction;
            Color = color;
        }

        public Cell Head => Origin + Direction.ToOffset() * (Length - 1);

        /// <summary>Các ô xe chiếm, từ đuôi tới đầu.</summary>
        public IEnumerable<Cell> Cells
        {
            get
            {
                var step = Direction.ToOffset();
                for (int i = 0; i < Length; i++)
                    yield return Origin + step * i;
            }
        }

        public override string ToString() => $"Car#{Id} {Color} {Origin} {Direction} len {Length}";
    }
}
