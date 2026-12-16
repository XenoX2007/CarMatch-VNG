using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    /// <summary>
    /// Dữ liệu một màn, khớp 1-1 với file JSON trong StreamingAssets/Levels (định dạng: Docs/LUAT_V3.md).
    /// Trường public + [Serializable] để JsonUtility của Unity đọc được.
    /// </summary>
    [Serializable]
    public sealed class LevelData
    {
        public const char Wall = '#';
        public const char Empty = '.';

        public int id;
        public string name;
        public int barSize = 7;

        /// <summary>Câu hướng dẫn hiện dưới tên màn; không bắt buộc.</summary>
        public string hint = "";

        /// <summary>Bãi xe, hàng đầu ở trên cùng, hàng cuối sát đường. Chữ = xe, # = tường, . = trống, 1-9 = garage.</summary>
        public string[] rows = Array.Empty<string>();

        /// <summary>Xe trong từng garage, chữ đầu ra trước. Phần tử thứ nhất là garage số 1.</summary>
        public string[] garages = Array.Empty<string>();

        /// <summary>Tạo bãi xe mới (mỗi lần chơi lại gọi lại hàm này).</summary>
        /// <exception cref="FormatException">Dữ liệu màn sai.</exception>
        public GridBoard CreateBoard()
        {
            if (rows == null || rows.Length == 0) throw Error("\"rows\" is empty.");

            int width = Clean(rows[0]).Length;
            int height = rows.Length;
            int garageCount = garages?.Length ?? 0;
            if (width == 0) throw Error("row 1 is empty.");

            var cars = new List<Car>();
            var walls = new List<Cell>();
            var garageCells = new Cell?[garageCount];
            for (int r = 0; r < height; r++)
            {
                string row = Clean(rows[r]);
                if (row.Length != width) throw Error($"row {r + 1} has {row.Length} cells, row 1 has {width}.");
                for (int x = 0; x < width; x++)
                {
                    char letter = row[x];
                    var cell = new Cell(x, height - 1 - r); // y = 0 là hàng sát đường
                    string color = CarColors.FromLetter(letter);
                    if (color != null) cars.Add(new Car(cars.Count, color, cell));
                    else if (letter == Wall) walls.Add(cell);
                    else if (letter >= '1' && letter <= '9')
                    {
                        int index = letter - '1';
                        if (index >= garageCount) throw Error($"garage {letter} is in \"rows\" but not in \"garages\".");
                        if (garageCells[index] != null) throw Error($"garage {letter} appears twice.");
                        garageCells[index] = cell;
                    }
                    else if (letter != Empty) throw Error($"unknown letter '{letter}' in row {r + 1}.");
                }
            }

            var garageList = new List<Garage>();
            int nextId = cars.Count; // Id nối tiếp: xe trên bãi trước, rồi tới xe từng garage
            for (int i = 0; i < garageCount; i++)
            {
                if (garageCells[i] == null) throw Error($"garage {i + 1} is in \"garages\" but not in \"rows\".");
                var cell = garageCells[i].Value;
                var door = new Cell(cell.X, cell.Y - 1);
                if (door.Y < 0 || walls.Contains(door) || Array.IndexOf(garageCells, door) >= 0)
                    throw Error($"garage {i + 1} needs a free cell or a car below it.");

                var waiting = new List<Car>();
                foreach (char letter in Clean(garages[i]))
                {
                    string color = CarColors.FromLetter(letter) ?? throw Error($"unknown letter '{letter}' in garage {i + 1}.");
                    waiting.Add(new Car(nextId++, color, door));
                }
                garageList.Add(new Garage(cell, waiting));
            }
            return new GridBoard(width, height, cars, walls, garageList);
        }

        public HoldingBar CreateHoldingBar() => new HoldingBar(barSize);

        /// <summary>
        /// Kiểm tra dữ liệu, trả về danh sách lỗi (rỗng = hợp lệ). Không kiểm tra giải được hay không:
        /// việc đó để Tools/level_solver.py làm.
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (barSize < HoldingBar.MatchCount) errors.Add($"Level {id}: barSize = {barSize}, must be >= {HoldingBar.MatchCount}.");

            GridBoard board;
            try { board = CreateBoard(); }
            catch (FormatException e)
            {
                errors.Add(e.Message);
                return errors;
            }
            if (board.IsEmpty)
            {
                errors.Add($"Level {id}: there are no cars.");
                return errors;
            }

            // Lấy dần mọi xe ra được, không quan tâm thanh chờ. Xe còn sót là xe bị tường và garage vây kín.
            // Thứ tự lấy không quan trọng: xe đã ra được thì mãi ra được, vì tường không đổi, xe chỉ bớt đi, còn ô trước
            // cửa garage chỉ thật sự trống khi garage hết xe. Nên không sót xe nào nghĩa là màn không bao giờ kẹt.
            var perColor = new SortedDictionary<string, int>();
            List<Car> movable;
            while ((movable = board.GetMovableCars()).Count > 0)
                foreach (var car in movable)
                {
                    perColor.TryGetValue(car.Color, out int n);
                    perColor[car.Color] = n + 1;
                    board.Take(car);
                }
            if (!board.IsEmpty)
            {
                errors.Add($"Level {id}: {board.CarCount} car(s) can never reach the road, for example {First(board.Cars)}.");
                return errors;
            }

            // Mỗi màu phải có bội số của 3 xe, nếu không sẽ không bao giờ dọn sạch thanh chờ.
            foreach (var pair in perColor)
                if (pair.Value % HoldingBar.MatchCount != 0)
                    errors.Add($"Level {id}: {pair.Value} {pair.Key} cars, not a multiple of {HoldingBar.MatchCount}.");
            return errors;
        }

        /// <summary>Cho phép viết thường và chèn dấu cách cho dễ nhìn: "r b # g".</summary>
        private static string Clean(string text) => (text ?? "").Replace(" ", "").ToUpperInvariant();

        private FormatException Error(string message) => new FormatException($"Level {id}: {message}");

        private static Car First(IEnumerable<Car> cars)
        {
            foreach (var car in cars) return car;
            return null;
        }
    }

    /// <summary>Nội dung Levels/index.json: danh sách file màn theo thứ tự chơi.</summary>
    [Serializable]
    public sealed class LevelIndex
    {
        public string[] levels = Array.Empty<string>();
    }
}
