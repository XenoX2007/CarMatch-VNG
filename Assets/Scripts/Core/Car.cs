using System;

namespace CarMatch.Core
{
    /// <summary>Một chiếc xe, bất biến, chiếm một ô. Xe trong garage có <see cref="Cell"/> là ô trước cửa garage.</summary>
    public sealed class Car
    {
        public int Id { get; }
        public string Color { get; }
        public Cell Cell { get; }

        public Car(int id, string color, Cell cell)
        {
            if (string.IsNullOrWhiteSpace(color)) throw new ArgumentException("A car must have a color.", nameof(color));
            Id = id;
            Color = color;
            Cell = cell;
        }

        public override string ToString() => $"Car#{Id} {Color} {Cell}";
    }
}
