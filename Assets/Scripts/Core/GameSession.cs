using System;
using System.Collections.Generic;

namespace CarMatch.Core
{
    public enum GameState
    {
        Playing,
        Won,
        Lost
    }

    public enum LoseReason
    {
        None,
        /// <summary>Thanh chờ vẫn đầy sau khi đã xoá bộ ba.</summary>
        BarFull,
        /// <summary>Còn xe nhưng không xe nào ra được (hoặc bãi trống mà thanh còn xe lẻ).</summary>
        NoMoves
    }

    public enum TapOutcome
    {
        /// <summary>Ván đã kết thúc (Won/Lost): không làm gì.</summary>
        Ignored,
        /// <summary>Id không phải xe đang có trên bãi: không làm gì.</summary>
        InvalidCar,
        /// <summary>Xe bị chặn: bãi và thanh không đổi, chỉ để phần hiển thị làm animation húc rồi lùi.</summary>
        Blocked,
        /// <summary>Xe đã ra khỏi bãi và vào thanh chờ.</summary>
        Exited
    }

    /// <summary>Mọi dữ liệu phần hiển thị cần để diễn lại một lần chạm.</summary>
    public sealed class TapResult
    {
        public TapOutcome Outcome { get; internal set; }

        /// <summary>Xe được chạm (null nếu Ignored/InvalidCar).</summary>
        public Car Car { get; internal set; }

        /// <summary>Các ô trống xe chạy qua: tới mép lưới nếu Exited, tới ngay trước vật chặn nếu Blocked.</summary>
        public IReadOnlyList<Cell> Path { get; internal set; } = Array.Empty<Cell>();

        // --- Chỉ có nghĩa khi Blocked ---
        public Car BlockingCar { get; internal set; }
        public bool BlockedByObstacle { get; internal set; }
        public Cell BlockedAt { get; internal set; }

        // --- Chỉ có nghĩa khi Exited ---
        /// <summary>Vị trí xe được chèn vào thanh chờ (trước khi xoá bộ ba). -1 nếu không Exited.</summary>
        public int InsertIndex { get; internal set; } = -1;
        /// <summary>3 xe vừa ghép và xoá; rỗng nếu không ghép.</summary>
        public IReadOnlyList<Car> Matched { get; internal set; } = Array.Empty<Car>();
        /// <summary>Vị trí xe đầu tiên của bộ ba trên thanh; -1 nếu không ghép.</summary>
        public int MatchedStartIndex { get; internal set; } = -1;
        public bool IsMatch => Matched.Count > 0;

        // --- Trạng thái sau lần chạm ---
        public GameState State { get; internal set; }
        public LoseReason LoseReason { get; internal set; }

        /// <summary>Lần chạm này làm ván kết thúc (Won hoặc Lost).</summary>
        public bool EndedGame { get; internal set; }
    }

    /// <summary>
    /// Một ván chơi: giữ bãi xe, thanh chờ và trạng thái thắng/thua. C# thuần, không dùng Unity,
    /// để test được bằng NUnit và chạy giống hệt solver. Luật khớp Tools/level_solver.py:
    /// xe ra được khi đường tới mép trống; sau khi thêm xe và xoá bộ ba, thanh còn >= barSize xe là thua;
    /// còn xe mà không xe nào ra được là thua; bãi trống và thanh trống là thắng.
    /// </summary>
    public sealed class GameSession
    {
        public LevelData Level { get; }
        public GridBoard Board { get; private set; }
        public HoldingBar Bar { get; private set; }
        public GameState State { get; private set; }
        public LoseReason LoseReason { get; private set; }

        /// <summary>Số lần xe ra khỏi bãi (chạm vào xe bị chặn không tính).</summary>
        public int MoveCount { get; private set; }

        /// <summary>
        /// Không tự gọi LevelData.Validate(): dữ liệu đã được kiểm ở LevelIndexGenerator và LevelLoader.
        /// Nếu tạo từ dữ liệu chưa kiểm mà có màu không chia hết cho 3, bãi trống nhưng thanh còn xe lẻ
        /// sẽ là Lost/NoMoves (solver thì coi bãi trống là thắng).
        /// </summary>
        /// <exception cref="FormatException">Dữ liệu màn sai (xem LevelData.CreateBoard).</exception>
        /// <exception cref="ArgumentOutOfRangeException">barSize nhỏ hơn 3.</exception>
        public GameSession(LevelData level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            Restart();
        }

        /// <summary>Tạo lại bãi và thanh chờ từ LevelData gốc (LevelData không bị thay đổi khi chơi).</summary>
        public void Restart()
        {
            Board = Level.CreateBoard();
            Bar = Level.CreateHoldingBar();
            State = GameState.Playing;
            LoseReason = LoseReason.None;
            MoveCount = 0;
            // Màn có thể kẹt ngay từ đầu (dữ liệu xấu): xét luôn để không bắt người chơi chạm vô ích.
            EvaluateEnd();
        }

        public TapResult Tap(int carId)
        {
            var result = new TapResult { State = State, LoseReason = LoseReason };

            // 1. Ván đã kết thúc: bỏ qua.
            if (State != GameState.Playing)
            {
                result.Outcome = TapOutcome.Ignored;
                return result;
            }

            var car = Board.GetCar(carId);
            if (car == null)
            {
                result.Outcome = TapOutcome.InvalidCar;
                return result;
            }
            result.Car = car;

            // 2. Kiểm tra đường ra; bị chặn thì trả dữ liệu cho animation, không đổi gì.
            var exit = Board.TryRemove(car, out bool removed);
            result.Path = exit.Path;
            if (!removed)
            {
                result.Outcome = TapOutcome.Blocked;
                result.BlockingCar = exit.BlockingCar;
                result.BlockedByObstacle = exit.BlockedByObstacle;
                result.BlockedAt = exit.BlockedAt;
                return result;
            }

            // 3. Xe đã ra: thêm vào thanh chờ (HoldingBar tự ghép 3).
            //    Không thể đầy ở đây: nếu thanh đầy thì lần chạm trước đã làm ván thua.
            var add = Bar.Add(car);
            MoveCount++;
            result.Outcome = TapOutcome.Exited;
            result.InsertIndex = add.InsertIndex;
            result.Matched = add.Matched;
            result.MatchedStartIndex = add.MatchedStartIndex;

            // 4. Xét thắng rồi thua.
            EvaluateEnd();
            result.State = State;
            result.LoseReason = LoseReason;
            result.EndedGame = State != GameState.Playing;
            return result;
        }

        /// <summary>Thứ tự: thắng, thua vì thanh đầy, thua vì hết nước đi.</summary>
        private void EvaluateEnd()
        {
            if (Board.IsEmpty && Bar.IsEmpty)
            {
                State = GameState.Won;
            }
            else if (Bar.IsFull)
            {
                State = GameState.Lost;
                LoseReason = LoseReason.BarFull;
            }
            // Kẹt: không xe nào ra được nên thanh chờ không bao giờ nhận thêm xe, không thể ghép thêm.
            // Bãi trống mà thanh còn xe lẻ (màu không chia hết cho 3) cũng là hết nước đi.
            else if (Board.IsEmpty || Board.IsDeadlocked)
            {
                State = GameState.Lost;
                LoseReason = LoseReason.NoMoves;
            }
        }
    }
}
