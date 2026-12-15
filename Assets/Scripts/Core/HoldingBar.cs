using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>Kết quả khi thêm một xe vào thanh chờ.</summary>
    public sealed class HoldingAddResult
    {
        /// <summary>Vị trí xe được chèn vào (trước khi xoá bộ ba). Các xe từ vị trí này trở đi bị đẩy sang phải.</summary>
        public int InsertIndex { get; }

        /// <summary>3 xe cùng màu vừa được ghép và xoá, theo thứ tự trên thanh; rỗng nếu chưa ghép.</summary>
        public IReadOnlyList<Car> Matched { get; }

        /// <summary>Vị trí của xe đầu tiên trong bộ ba vừa xoá (-1 nếu không ghép).</summary>
        public int MatchedStartIndex { get; }

        public bool IsMatch => Matched.Count > 0;

        /// <summary>Thanh đầy sau khi đã xoá bộ ba = thua.</summary>
        public bool IsFullAfter { get; }

        internal HoldingAddResult(int insertIndex, IReadOnlyList<Car> matched, int matchedStartIndex, bool isFullAfter)
        {
            InsertIndex = insertIndex;
            Matched = matched;
            MatchedStartIndex = matchedStartIndex;
            IsFullAfter = isFullAfter;
        }
    }

    /// <summary>
    /// Thanh chờ có <see cref="Capacity"/> chỗ. Xe mới được xếp ngay sau các xe cùng màu
    /// (nhóm màu luôn liền nhau); đủ 3 xe cùng màu thì cả 3 bị xoá và các xe còn lại dồn trái.
    /// Thanh đầy sau khi đã xoá bộ ba thì thua (khớp với level_solver.py: còn lại >= barSize là thua).
    /// </summary>
    public sealed class HoldingBar
    {
        public const int MatchCount = 3;

        private readonly List<Car> _slots;

        public int Capacity { get; }
        public IReadOnlyList<Car> Slots => _slots;
        public int Count => _slots.Count;
        public bool IsEmpty => _slots.Count == 0;
        public bool IsFull => _slots.Count >= Capacity;

        public HoldingBar(int capacity)
        {
            if (capacity < MatchCount)
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, $"The holding bar needs at least {MatchCount} slots.");
            Capacity = capacity;
            _slots = new List<Car>(capacity);
        }

        /// <exception cref="InvalidOperationException">Thêm vào thanh đã đầy (lẽ ra ván đã thua).</exception>
        public HoldingAddResult Add(Car car)
        {
            if (car == null) throw new ArgumentNullException(nameof(car));
            if (IsFull) throw new InvalidOperationException("The holding bar is full.");

            // Chèn ngay sau xe cùng màu cuối cùng; chưa có thì thêm vào cuối.
            int insert = _slots.Count;
            int firstSame = -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].Color != car.Color) continue;
                if (firstSame < 0) firstSame = i;
                insert = i + 1;
            }
            _slots.Insert(insert, car);

            int sameCount = firstSame < 0 ? 1 : insert - firstSame + 1;
            if (sameCount >= MatchCount)
            {
                int start = insert - (MatchCount - 1);
                var matched = _slots.GetRange(start, MatchCount);
                _slots.RemoveRange(start, MatchCount);
                return new HoldingAddResult(insert, matched, start, IsFull);
            }

            return new HoldingAddResult(insert, Array.Empty<Car>(), -1, IsFull);
        }

        /// <summary>Số xe của một màu đang nằm trên thanh.</summary>
        public int CountOf(string color)
        {
            int n = 0;
            foreach (var c in _slots)
                if (c.Color == color) n++;
            return n;
        }

        public void Clear() => _slots.Clear();
    }
}
