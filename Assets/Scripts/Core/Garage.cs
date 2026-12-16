using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>Garage chắn một ô như tường, cửa quay xuống. Người chơi chỉ thấy số xe còn lại, không thấy màu.</summary>
    public sealed class Garage
    {
        private readonly Queue<Car> _waiting;

        public Cell Cell { get; }

        /// <summary>Ô ngay trước cửa, nơi xe kế tiếp hiện ra.</summary>
        public Cell Door => new Cell(Cell.X, Cell.Y - 1);

        /// <summary>Số xe còn bên trong.</summary>
        public int Count => _waiting.Count;

        public Garage(Cell cell, IEnumerable<Car> cars)
        {
            Cell = cell;
            _waiting = new Queue<Car>(cars);
        }

        internal Car Release() => _waiting.Dequeue();
    }
}
