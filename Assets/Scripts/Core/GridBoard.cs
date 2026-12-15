using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>Kết quả kiểm tra đường ra của một xe.</summary>
    public sealed class ExitCheck
    {
        /// <summary>Đường ra thông tới mép lưới.</summary>
        public bool CanExit { get; }

        /// <summary>
        /// Các ô trống xe đi qua, tính từ ô ngay trước đầu xe. Nếu xe ra được: tới mép lưới.
        /// Nếu bị chặn: dừng ngay trước vật chặn (để làm animation "xe húc rồi lùi lại").
        /// </summary>
        public IReadOnlyList<Cell> Path { get; }

        /// <summary>Xe chặn đường gần nhất, hoặc null.</summary>
        public Car BlockingCar { get; }

        /// <summary>Vật chặn gần nhất là vật cản (xe này sẽ không bao giờ ra được).</summary>
        public bool BlockedByObstacle { get; }

        /// <summary>Ô của vật chặn đầu tiên (xe hoặc vật cản). Chỉ có nghĩa khi !CanExit.</summary>
        public Cell BlockedAt { get; }

        internal ExitCheck(bool canExit, IReadOnlyList<Cell> path, Car blockingCar, bool blockedByObstacle, Cell blockedAt)
        {
            CanExit = canExit;
            Path = path;
            BlockingCar = blockingCar;
            BlockedByObstacle = blockedByObstacle;
            BlockedAt = blockedAt;
        }
    }

    /// <summary>
    /// Bãi xe: lưới width x height, các xe và vật cản. Không phụ thuộc Unity.
    /// Luật: chạm vào xe thì xe chạy thẳng theo hướng mũi xe; xe chỉ ra được nếu
    /// mọi ô từ đầu xe tới mép lưới đều trống (không xe, không vật cản).
    /// </summary>
    public sealed class GridBoard
    {
        private readonly Dictionary<Cell, Car> _occupied = new Dictionary<Cell, Car>();
        private readonly HashSet<Cell> _obstacles = new HashSet<Cell>();
        private readonly Dictionary<int, Car> _cars = new Dictionary<int, Car>();

        public int Width { get; }
        public int Height { get; }

        /// <summary>Bản sao danh sách xe còn trên bãi: duyệt rồi TryRemove trong vòng lặp vẫn an toàn.</summary>
        public IReadOnlyList<Car> Cars => new List<Car>(_cars.Values);
        public IReadOnlyCollection<Cell> Obstacles => _obstacles;
        public int CarCount => _cars.Count;
        public bool IsEmpty => _cars.Count == 0;

        /// <exception cref="ArgumentException">Xe/vật cản nằm ngoài lưới, chồng lên nhau, hoặc trùng Id.</exception>
        public GridBoard(int width, int height, IEnumerable<Car> cars, IEnumerable<Cell> obstacles = null)
        {
            if (width < 1 || height < 1)
                throw new ArgumentException($"Invalid grid size: {width}x{height}.");

            Width = width;
            Height = height;

            if (obstacles != null)
            {
                foreach (var o in obstacles)
                {
                    if (!IsInside(o)) throw new ArgumentException($"Obstacle {o} is outside the {width}x{height} grid.");
                    if (!_obstacles.Add(o)) throw new ArgumentException($"Obstacle {o} is declared twice.");
                }
            }

            if (cars == null) throw new ArgumentNullException(nameof(cars));
            foreach (var car in cars)
            {
                if (_cars.ContainsKey(car.Id)) throw new ArgumentException($"Duplicate car Id: {car.Id}.");
                foreach (var c in car.Cells)
                {
                    if (!IsInside(c)) throw new ArgumentException($"{car} has cell {c} outside the {width}x{height} grid.");
                    if (_obstacles.Contains(c)) throw new ArgumentException($"{car} overlaps an obstacle at {c}.");
                    if (_occupied.TryGetValue(c, out var other)) throw new ArgumentException($"{car} overlaps {other} at {c}.");
                    _occupied[c] = car;
                }
                _cars.Add(car.Id, car);
            }
        }

        public bool IsInside(Cell c) => c.X >= 0 && c.X < Width && c.Y >= 0 && c.Y < Height;
        public bool IsObstacle(Cell c) => _obstacles.Contains(c);
        public bool Contains(Car car) => car != null && _cars.TryGetValue(car.Id, out var c) && ReferenceEquals(c, car);

        /// <summary>Xe đang ở ô này, hoặc null.</summary>
        public Car GetCarAt(Cell c) => _occupied.TryGetValue(c, out var car) ? car : null;

        /// <summary>Xe còn trên bãi có Id này, hoặc null (không tồn tại hoặc đã ra khỏi bãi).</summary>
        public Car GetCar(int id) => _cars.TryGetValue(id, out var car) ? car : null;

        /// <summary>Đi từ đầu xe theo hướng mũi xe tới mép lưới, dừng ở vật chặn đầu tiên.</summary>
        public ExitCheck CheckExit(Car car)
        {
            if (!Contains(car)) throw new ArgumentException($"{car} is no longer on the board.", nameof(car));

            var step = car.Direction.ToOffset();
            var path = new List<Cell>();
            for (var c = car.Head + step; IsInside(c); c += step)
            {
                if (_obstacles.Contains(c)) return new ExitCheck(false, path, null, true, c);
                if (_occupied.TryGetValue(c, out var blocker)) return new ExitCheck(false, path, blocker, false, c);
                path.Add(c);
            }
            return new ExitCheck(true, path, null, false, default);
        }

        public bool CanExit(Car car) => CheckExit(car).CanExit;

        /// <summary>Nếu xe ra được thì gỡ khỏi bãi. Trả về kết quả kiểm tra trong mọi trường hợp.</summary>
        public ExitCheck TryRemove(Car car, out bool removed)
        {
            var check = CheckExit(car);
            removed = check.CanExit;
            if (removed)
            {
                foreach (var c in car.Cells) _occupied.Remove(c);
                _cars.Remove(car.Id);
            }
            return check;
        }

        /// <summary>Các xe hiện có đường ra.</summary>
        public List<Car> GetMovableCars()
        {
            var result = new List<Car>();
            foreach (var car in _cars.Values)
                if (CheckExit(car).CanExit) result.Add(car);
            return result;
        }

        /// <summary>Còn xe trên bãi nhưng không xe nào ra được = kẹt (thua).</summary>
        public bool IsDeadlocked
        {
            get
            {
                if (IsEmpty) return false;
                foreach (var car in _cars.Values)
                    if (CheckExit(car).CanExit) return false;
                return true;
            }
        }
    }
}
