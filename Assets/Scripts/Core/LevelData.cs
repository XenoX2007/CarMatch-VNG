using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>
    /// Dữ liệu một màn, khớp 1-1 với file JSON trong StreamingAssets/Levels.
    /// Trường public + [Serializable] để JsonUtility của Unity đọc được.
    /// </summary>
    [Serializable]
    public sealed class LevelData
    {
        public int id;
        public string name;
        public int width;
        public int height;
        public int barSize = 7;
        /// <summary>Câu hướng dẫn hiện dưới tên màn; không bắt buộc.</summary>
        public string hint = "";
        public CarData[] cars = Array.Empty<CarData>();
        public CellData[] obstacles = Array.Empty<CellData>();

        /// <summary>Tạo bãi xe mới (mỗi lần chơi lại gọi lại hàm này). Id xe = vị trí trong mảng cars.</summary>
        /// <exception cref="FormatException">Dữ liệu màn sai (hướng xe, kích thước, xe chồng nhau...).</exception>
        public GridBoard CreateBoard()
        {
            try
            {
                var carList = new List<Car>(cars?.Length ?? 0);
                for (int i = 0; i < (cars?.Length ?? 0); i++)
                {
                    var c = cars[i] ?? throw new FormatException($"car #{i} is null.");
                    carList.Add(new Car(i, new Cell(c.x, c.y), c.length, DirectionExtensions.Parse(c.dir), NormalizeColor(c.color)));
                }

                var obstacleList = new List<Cell>(obstacles?.Length ?? 0);
                if (obstacles != null)
                    foreach (var o in obstacles)
                        if (o != null) obstacleList.Add(new Cell(o.x, o.y));

                return new GridBoard(width, height, carList, obstacleList);
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException)
            {
                throw new FormatException($"Level {id}: {e.Message}", e);
            }
        }

        public HoldingBar CreateHoldingBar() => new HoldingBar(barSize);

        /// <summary>"Red", " red" và "red" là một màu: nếu không, xe nhìn giống nhau mà không ghép được.</summary>
        private static string NormalizeColor(string color) => color?.Trim().ToLowerInvariant();

        /// <summary>
        /// Kiểm tra dữ liệu, trả về danh sách lỗi (rỗng = hợp lệ). Không kiểm tra giải được hay không:
        /// việc đó để solver làm.
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (cars == null || cars.Length == 0) errors.Add("The level has no cars.");
            if (barSize < HoldingBar.MatchCount) errors.Add($"barSize = {barSize}, must be >= {HoldingBar.MatchCount}.");

            GridBoard board = null;
            try { board = CreateBoard(); }
            catch (Exception e) when (e is FormatException || e is ArgumentException) { errors.Add(e.Message); }

            // "Bóc lớp" như layers() của level_solver.py: gỡ dần mọi xe đang ra được, bỏ qua thanh chờ.
            // Xe đã ra được thì mãi ra được (vật chặn chỉ bớt đi), nên xe còn sót lại là xe kẹt vĩnh viễn:
            // bị vật cản chắn đường, hoặc chặn nhau vòng tròn (ví dụ hai xe đối đầu). Màn đó không thể thắng.
            if (board != null)
            {
                List<Car> movable;
                while ((movable = board.GetMovableCars()).Count > 0)
                    foreach (var car in movable) board.TryRemove(car, out _);

                if (!board.IsEmpty)
                {
                    var stuck = new List<string>();
                    foreach (var car in board.Cars) stuck.Add(car.ToString());
                    errors.Add($"Level {id}: {board.CarCount} car(s) can never exit (blocked by an obstacle or in a blocking cycle): {string.Join("; ", stuck)}.");
                }
            }

            // Mỗi màu phải có bội số của 3 xe, nếu không sẽ không bao giờ dọn sạch thanh chờ.
            if (cars != null)
            {
                var perColor = new Dictionary<string, int>();
                foreach (var c in cars)
                {
                    if (c?.color == null) continue;
                    string color = NormalizeColor(c.color);
                    perColor.TryGetValue(color, out int n);
                    perColor[color] = n + 1;
                }
                foreach (var kv in perColor)
                    if (kv.Value % HoldingBar.MatchCount != 0)
                        errors.Add($"Color '{kv.Key}' has {kv.Value} cars, not a multiple of {HoldingBar.MatchCount}.");
            }
            return errors;
        }
    }

    [Serializable]
    public sealed class CarData
    {
        public int x;
        public int y;
        public int length = 2;
        public string dir;
        public string color;
    }

    [Serializable]
    public sealed class CellData
    {
        public int x;
        public int y;
    }

    /// <summary>Nội dung Levels/index.json: danh sách file màn theo thứ tự chơi.</summary>
    [Serializable]
    public sealed class LevelIndex
    {
        public string[] levels = Array.Empty<string>();
    }
}
