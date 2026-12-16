using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>Kết quả khi lấy một xe ra khỏi bãi.</summary>
    public sealed class TakeResult
    {
        /// <summary>Các ô trống xe chạy qua, từ ô kề xe tới hàng sát đường. Rỗng nếu xe đã ở hàng sát đường.</summary>
        public IReadOnlyList<Cell> Path { get; }

        /// <summary>Garage vừa nhả xe vào ô xe này bỏ trống, hoặc null.</summary>
        public Garage Garage { get; }

        /// <summary>Xe vừa ra khỏi garage, hoặc null.</summary>
        public Car Released { get; }

        internal TakeResult(IReadOnlyList<Cell> path, Garage garage, Car released)
        {
            Path = path;
            Garage = garage;
            Released = released;
        }
    }

    /// <summary>
    /// Bãi xe: lưới ô gồm tường, garage, xe và ô trống; đường nằm ngay dưới hàng y = 0. Không phụ thuộc Unity.
    /// Luật: xe ra được nếu nó ở hàng y = 0, hoặc kề một ô trống có lối trống thông ra đường.
    /// </summary>
    public sealed class GridBoard
    {
        // Thứ tự này quyết định xe chọn lối nào khi có nhiều lối ngắn bằng nhau: ưu tiên đi xuống.
        private static readonly Cell[] Neighbors = { new Cell(0, -1), new Cell(-1, 0), new Cell(1, 0), new Cell(0, 1) };

        private readonly Dictionary<Cell, Car> _cars = new Dictionary<Cell, Car>();
        private readonly HashSet<Cell> _walls;
        private readonly List<Garage> _garages;

        // Với mỗi ô trống thông ra đường: còn mấy ô nữa thì tới đường. Tính lại sau mỗi lần bãi thay đổi.
        private Dictionary<Cell, int> _distance;

        public int Width { get; }
        public int Height { get; }
        public IReadOnlyCollection<Car> Cars => _cars.Values;
        public IReadOnlyCollection<Cell> Walls => _walls;
        public IReadOnlyList<Garage> Garages => _garages;

        /// <summary>Số xe còn lại, tính cả xe trong garage.</summary>
        public int CarCount
        {
            get
            {
                int count = _cars.Count;
                foreach (var garage in _garages) count += garage.Count;
                return count;
            }
        }

        public bool IsEmpty => CarCount == 0;

        /// <summary>LevelData.CreateBoard là nơi dựng bãi từ JSON và báo lỗi dữ liệu.</summary>
        public GridBoard(int width, int height, IEnumerable<Car> cars, IEnumerable<Cell> walls, IEnumerable<Garage> garages)
        {
            Width = width;
            Height = height;
            _walls = new HashSet<Cell>(walls);
            _garages = new List<Garage>(garages);
            foreach (var car in cars) _cars.Add(car.Cell, car);

            // Ô trước cửa có thể trống sẵn từ đầu màn.
            foreach (var garage in _garages) TryRelease(garage);
            _distance = MeasureFromRoad();
        }

        /// <summary>Xe đang đỗ ở ô này, hoặc null.</summary>
        public Car GetCarAt(Cell cell) => _cars.TryGetValue(cell, out var car) ? car : null;

        public bool CanExit(Car car)
        {
            if (car.Cell.Y == 0) return true;
            foreach (var step in Neighbors)
                if (_distance.ContainsKey(car.Cell + step)) return true;
            return false;
        }

        public List<Car> GetMovableCars()
        {
            var result = new List<Car>();
            foreach (var car in _cars.Values)
                if (CanExit(car)) result.Add(car);
            return result;
        }

        /// <summary>Lấy xe ra; garage có cửa ở ô đó thì nhả xe kế tiếp ngay.</summary>
        /// <exception cref="InvalidOperationException">Xe không có trên bãi hoặc đang bị chặn.</exception>
        public TakeResult Take(Car car)
        {
            if (GetCarAt(car.Cell) != car || !CanExit(car))
                throw new InvalidOperationException($"{car} cannot leave.");

            var path = FindPath(car);
            _cars.Remove(car.Cell);

            Garage source = null;
            Car released = null;
            foreach (var garage in _garages)
            {
                if (garage.Door != car.Cell) continue;
                released = TryRelease(garage);
                if (released != null) source = garage;
            }

            _distance = MeasureFromRoad();
            return new TakeResult(path, source, released);
        }

        /// <summary>Từ xe, luôn bước sang ô gần đường hơn cho tới hàng y = 0.</summary>
        private List<Cell> FindPath(Car car)
        {
            var path = new List<Cell>();
            for (var cell = car.Cell; cell.Y > 0;)
            {
                var next = cell;
                int best = int.MaxValue;
                foreach (var step in Neighbors)
                    if (_distance.TryGetValue(cell + step, out int d) && d < best)
                    {
                        best = d;
                        next = cell + step;
                    }
                path.Add(next);
                cell = next;
            }
            return path;
        }

        /// <summary>
        /// Loang theo chiều rộng (BFS) từ đường vào, chỉ đi qua ô trống. Chạy một lần là biết mọi xe nào ra được
        /// và lối ngắn nhất của từng xe, thay vì tìm đường riêng cho mỗi xe.
        /// </summary>
        private Dictionary<Cell, int> MeasureFromRoad()
        {
            var distance = new Dictionary<Cell, int>();
            var queue = new Queue<Cell>();
            for (int x = 0; x < Width; x++) Visit(new Cell(x, 0), 0);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var step in Neighbors) Visit(cell + step, distance[cell] + 1);
            }
            return distance;

            void Visit(Cell cell, int d)
            {
                if (!IsFree(cell) || distance.ContainsKey(cell)) return;
                distance.Add(cell, d);
                queue.Enqueue(cell);
            }
        }

        private bool IsFree(Cell cell)
        {
            if (cell.X < 0 || cell.X >= Width || cell.Y < 0 || cell.Y >= Height) return false;
            if (_walls.Contains(cell) || _cars.ContainsKey(cell)) return false;
            foreach (var garage in _garages)
                if (garage.Cell == cell) return false;
            return true;
        }

        private Car TryRelease(Garage garage)
        {
            if (garage.Count == 0 || _cars.ContainsKey(garage.Door)) return null;
            var car = garage.Release();
            _cars.Add(car.Cell, car);
            return car;
        }
    }
}
