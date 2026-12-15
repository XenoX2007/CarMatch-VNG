using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace CarMatch.Core.Tests
{
    /// <summary>
    /// Test GameSession trên 5 màn thật. Kết quả được so với SolverRules: một bản chép lại độc lập
    /// luật của Tools/level_solver.py (tập xe đã ra dạng bitmask, "free" và "barcount"),
    /// không dùng GridBoard/HoldingBar, để không lấy code kiểm chính nó.
    /// </summary>
    public class GameSessionTests
    {
        private const string LevelsDir = "Assets/StreamingAssets/Levels";

        /// <summary>Lời giải in ra bởi: python Tools/level_solver.py Assets/StreamingAssets/Levels/level_*.json</summary>
        private static readonly Dictionary<string, string> SolverSolutions = new Dictionary<string, string>
        {
            ["level_01.json"] = "red(0,1)^ blue(1,3)> red(4,0)^ blue(3,4)< red(2,0)^ blue(3,1)v",
            ["level_02.json"] = "blue(1,3)< red(3,3)> green(3,4)^ red(2,2)< blue(2,0)^ green(0,4)> red(0,1)v blue(4,1)< green(4,0)<",
            ["level_03.json"] = "green(0,4)v green(1,1)v red(2,6)< yellow(1,4)v green(2,1)v yellow(2,3)v blue(5,0)< yellow(4,1)< blue(3,6)v blue(5,2)v red(4,5)v red(5,6)<",
            ["level_04.json"] = "purple(4,3)^ blue(1,1)v purple(4,0)< green(1,6)< green(2,2)v green(6,4)^ red(2,5)^ blue(5,3)> purple(6,1)^ red(5,1)^ yellow(3,2)> red(0,2)> yellow(3,4)v yellow(0,4)> blue(1,5)<",
            ["level_05.json"] = "red(6,5)> blue(2,6)^ orange(5,7)< orange(6,6)> orange(4,2)> blue(1,1)< blue(0,5)v red(7,3)^ purple(6,0)> purple(1,0)> purple(3,1)< yellow(5,1)< yellow(5,4)v yellow(4,5)v green(2,5)> green(2,2)^ green(3,3)v red(4,6)>",
        };

        private static IEnumerable<string> LevelFiles => SolverSolutions.Keys;

        private static LevelData LoadLevel(string file)
        {
            var json = File.ReadAllText(Path.Combine(LevelsDir, file)).TrimStart('\uFEFF');
            return JsonUtility.FromJson<LevelData>(json);
        }

        /// <summary>Đổi "red(0,1)^ ..." thành danh sách Id xe (Id = vị trí trong mảng cars).</summary>
        private static List<int> ParseSolution(LevelData level, string solution)
        {
            var ids = new List<int>();
            foreach (Match m in Regex.Matches(solution, @"(\w+)\((\d+),(\d+)\)"))
            {
                string color = m.Groups[1].Value;
                int x = int.Parse(m.Groups[2].Value), y = int.Parse(m.Groups[3].Value);
                int id = Array.FindIndex(level.cars, c => c.x == x && c.y == y && c.color == color);
                Assert.GreaterOrEqual(id, 0, $"Car {m.Value} not found in level {level.id}");
                ids.Add(id);
            }
            return ids;
        }

        // ------------------------------------------------------------------
        // 1. Chơi theo lời giải của solver thì phải thắng
        // ------------------------------------------------------------------
        [TestCaseSource(nameof(LevelFiles))]
        public void SolverSolution_Wins(string file)
        {
            var level = LoadLevel(file);
            var session = new GameSession(level);
            var moves = ParseSolution(level, SolverSolutions[file]);
            Assert.AreEqual(level.cars.Length, moves.Count, "The solution must tap every car exactly once");

            for (int i = 0; i < moves.Count; i++)
            {
                Assert.AreEqual(GameState.Playing, session.State, $"Step {i}: the game must still be playing");
                var r = session.Tap(moves[i]);
                Assert.AreEqual(TapOutcome.Exited, r.Outcome, $"Step {i}: car {moves[i]} must exit");
            }

            Assert.AreEqual(GameState.Won, session.State);
            Assert.AreEqual(LoseReason.None, session.LoseReason);
            Assert.IsTrue(session.Board.IsEmpty && session.Bar.IsEmpty);
            Assert.AreEqual(level.cars.Length, session.MoveCount);
        }

        // ------------------------------------------------------------------
        // 2. Chạm bừa đến khi ván kết thúc: mỗi bước phải khớp luật của solver
        // ------------------------------------------------------------------
        [TestCaseSource(nameof(LevelFiles))]
        public void RandomTaps_MatchSolverRules_UntilGameEnds(string file)
        {
            var level = LoadLevel(file);
            var rules = new SolverRules(level);
            int lostBarFull = 0, won = 0;

            for (int seed = 0; seed < 200; seed++)
            {
                var rng = new System.Random(seed);
                var session = new GameSession(level);
                long removed = 0;

                for (int step = 0; session.State == GameState.Playing; step++)
                {
                    Assert.Less(step, 10000, "The game never ended");
                    // Chạm bừa vào bất kỳ xe nào còn trên bãi, kể cả xe đang bị chặn.
                    var remaining = Enumerable.Range(0, rules.N).Where(i => (removed >> i & 1) == 0).ToList();
                    int id = remaining[rng.Next(remaining.Count)];

                    bool expectExit = rules.Free(removed, id);
                    var r = session.Tap(id);
                    Assert.AreEqual(expectExit ? TapOutcome.Exited : TapOutcome.Blocked, r.Outcome, $"seed {seed} step {step} car {id}");
                    if (expectExit) removed |= 1L << id;

                    var (state, reason) = rules.Expected(removed);
                    Assert.AreEqual(state, session.State, $"seed {seed} step {step}: state");
                    Assert.AreEqual(reason, session.LoseReason, $"seed {seed} step {step}: lose reason");
                    Assert.AreEqual(state, r.State);
                    Assert.AreEqual(reason, r.LoseReason);
                }

                if (session.State == GameState.Won) won++;
                else if (session.LoseReason == LoseReason.BarFull) lostBarFull++;
            }

            TestContext.WriteLine($"{file}: 200 random games: won {won}, lost (bar full) {lostBarFull}");
            // Màn 3-5 có tỉ lệ thua khi chơi bừa 26%, 66%, 97% (theo solver), nên phải gặp ít nhất một ván thua.
            if (level.id >= 3) Assert.Greater(lostBarFull, 0, "Hard levels must produce losses under random taps");
        }

        // ------------------------------------------------------------------
        // 3. Thua vì hết nước đi (màn thật không có tình huống này nên dựng màn nhỏ)
        // ------------------------------------------------------------------
        [Test]
        public void HeadOnCars_LoseWithNoMoves_Immediately()
        {
            // Hai xe dài 1 nhìn thẳng vào nhau: không xe nào ra được ngay từ đầu.
            var level = MakeLevel(2, 1, 3, Car(0, 0, "right", "red"), Car(1, 0, "left", "red"));
            var session = new GameSession(level);
            Assert.AreEqual(GameState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoMoves, session.LoseReason);
        }

        [Test]
        public void CarBlockedByObstacle_LeftAlone_LosesWithNoMoves()
        {
            // Lưới 3x2. Hai xe đỏ hàng trên ra được; xe đỏ hàng dưới bị vật cản (2,0) chặn mãi.
            var level = MakeLevel(3, 2, 7,
                Car(0, 1, "up", "red"), Car(1, 1, "up", "red"), Car(0, 0, "right", "red"));
            level.obstacles = new[] { new CellData { x = 2, y = 0 } };
            var session = new GameSession(level);

            var blocked = session.Tap(2);
            Assert.AreEqual(TapOutcome.Blocked, blocked.Outcome);
            Assert.IsTrue(blocked.BlockedByObstacle);
            Assert.AreEqual(new Cell(2, 0), blocked.BlockedAt);
            Assert.AreEqual(1, blocked.Path.Count); // chạy được 1 ô (1,0) rồi húc vật cản

            Assert.AreEqual(GameState.Playing, session.Tap(0).State);
            var last = session.Tap(1);
            Assert.AreEqual(GameState.Lost, last.State);
            Assert.AreEqual(LoseReason.NoMoves, last.LoseReason);
            Assert.IsTrue(last.EndedGame);
        }

        [Test]
        public void BarFullAfterMatch_LosesWithBarFull()
        {
            // barSize 3, ba xe khác màu ra liên tiếp: sau xe thứ 3 thanh đầy (không ghép được) thì thua.
            var level = MakeLevel(3, 1, 3, Car(0, 0, "up", "red"), Car(1, 0, "up", "blue"), Car(2, 0, "up", "green"));
            var session = new GameSession(level);
            session.Tap(0);
            session.Tap(1);
            var r = session.Tap(2);
            Assert.AreEqual(TapOutcome.Exited, r.Outcome);
            Assert.AreEqual(GameState.Lost, r.State);
            Assert.AreEqual(LoseReason.BarFull, r.LoseReason);
        }

        // ------------------------------------------------------------------
        // 4. Dữ liệu cho animation
        // ------------------------------------------------------------------
        [Test]
        public void Level01_BlockedCar_ReturnsPathAndBlocker()
        {
            var session = new GameSession(LoadLevel("level_01.json"));
            // Xe 1 (red, (2,0)-(2,1), hướng lên) bị xe 2 (blue, (1,3)-(2,3)) chặn ở (2,3).
            var r = session.Tap(1);
            Assert.AreEqual(TapOutcome.Blocked, r.Outcome);
            Assert.AreEqual(2, r.BlockingCar.Id);
            Assert.IsFalse(r.BlockedByObstacle);
            Assert.AreEqual(new Cell(2, 3), r.BlockedAt);
            CollectionAssert.AreEqual(new[] { new Cell(2, 2) }, r.Path);
            Assert.AreEqual(0, session.MoveCount, "Tapping a blocked car is not a move");
            Assert.AreEqual(6, session.Board.CarCount);
        }

        [Test]
        public void Level01_ThirdRed_ReturnsMatchData()
        {
            var session = new GameSession(LoadLevel("level_01.json"));
            // Theo lời giải: red(0,1) -> blue(1,3) -> red(4,0): thanh [red, blue] rồi red chèn vào vị trí 1, chưa ghép.
            session.Tap(0);
            session.Tap(2);
            var r = session.Tap(3);
            Assert.AreEqual(1, r.InsertIndex);
            Assert.IsFalse(r.IsMatch);
            session.Tap(4); // blue(3,4): thanh [red, red, blue, blue]
            var third = session.Tap(1); // red(2,0): đủ 3 đỏ
            Assert.AreEqual(2, third.InsertIndex);
            Assert.IsTrue(third.IsMatch);
            Assert.AreEqual(0, third.MatchedStartIndex);
            Assert.IsTrue(third.Matched.All(c => c.Color == "red") && third.Matched.Count == 3);
            Assert.AreEqual(2, session.Bar.Count);
            Assert.AreEqual(-1, session.Tap(99).InsertIndex);
            Assert.AreEqual(TapOutcome.InvalidCar, session.Tap(99).Outcome);
            Assert.AreEqual(TapOutcome.InvalidCar, session.Tap(1).Outcome, "A car that already left cannot be tapped");
        }

        // ------------------------------------------------------------------
        // 5. Chạm sau khi đã thắng hoặc thua: không đổi gì
        // ------------------------------------------------------------------
        [Test]
        public void TapAfterWin_ChangesNothing()
        {
            var level = LoadLevel("level_01.json");
            var session = new GameSession(level);
            foreach (var id in ParseSolution(level, SolverSolutions["level_01.json"])) session.Tap(id);
            Assert.AreEqual(GameState.Won, session.State);
            AssertTapsIgnored(session, level.cars.Length);
        }

        [Test]
        public void TapAfterLoss_ChangesNothing()
        {
            var level = LoadLevel("level_05.json");
            var rules = new SolverRules(level);
            // Tìm một ván chạm bừa bị thua (màn 5 thua 97% khi chơi bừa).
            for (int seed = 0; seed < 100; seed++)
            {
                var rng = new System.Random(seed);
                var session = new GameSession(level);
                while (session.State == GameState.Playing)
                {
                    var movable = session.Board.GetMovableCars();
                    session.Tap(movable[rng.Next(movable.Count)].Id);
                }
                if (session.State != GameState.Lost) continue;

                Assert.AreEqual(LoseReason.BarFull, session.LoseReason);
                AssertTapsIgnored(session, rules.N);
                return;
            }
            Assert.Fail("No losing game found in 100 random runs");
        }

        private static void AssertTapsIgnored(GameSession session, int carCount)
        {
            var state = session.State;
            var reason = session.LoseReason;
            int moves = session.MoveCount;
            var boardIds = session.Board.Cars.Select(c => c.Id).OrderBy(i => i).ToList();
            var barIds = session.Bar.Slots.Select(c => c.Id).ToList();

            for (int id = -1; id <= carCount; id++)
            {
                var r = session.Tap(id);
                Assert.AreEqual(TapOutcome.Ignored, r.Outcome, $"Tap car {id}");
                Assert.AreEqual(state, r.State);
                Assert.AreEqual(reason, r.LoseReason);
                Assert.IsFalse(r.EndedGame);
            }

            Assert.AreEqual(state, session.State);
            Assert.AreEqual(reason, session.LoseReason);
            Assert.AreEqual(moves, session.MoveCount);
            CollectionAssert.AreEqual(boardIds, session.Board.Cars.Select(c => c.Id).OrderBy(i => i).ToList());
            CollectionAssert.AreEqual(barIds, session.Bar.Slots.Select(c => c.Id).ToList());
        }

        // ------------------------------------------------------------------
        // 6. Restart về đúng trạng thái đầu
        // ------------------------------------------------------------------
        [TestCaseSource(nameof(LevelFiles))]
        public void Restart_ReturnsToInitialState(string file)
        {
            var level = LoadLevel(file);
            var fresh = new GameSession(level);
            var session = new GameSession(level);
            var rng = new System.Random(7);

            // Chơi bừa tới khi kết thúc, Restart, rồi so với một ván mới tinh. Làm 2 lần cho chắc.
            for (int round = 0; round < 2; round++)
            {
                while (session.State == GameState.Playing)
                {
                    var movable = session.Board.GetMovableCars();
                    session.Tap(movable[rng.Next(movable.Count)].Id);
                }
                session.Restart();

                Assert.AreEqual(GameState.Playing, session.State);
                Assert.AreEqual(LoseReason.None, session.LoseReason);
                Assert.AreEqual(0, session.MoveCount);
                Assert.IsTrue(session.Bar.IsEmpty);
                Assert.AreEqual(level.barSize, session.Bar.Capacity);
                Assert.AreEqual(Describe(fresh.Board), Describe(session.Board));
            }

            // Sau Restart vẫn thắng được bằng lời giải của solver.
            foreach (var id in ParseSolution(level, SolverSolutions[file])) session.Tap(id);
            Assert.AreEqual(GameState.Won, session.State);
        }

        private static string Describe(GridBoard board) =>
            string.Join(";", board.Cars.OrderBy(c => c.Id).Select(c => c.ToString())) +
            "|" + string.Join(";", board.Obstacles.OrderBy(o => o.X).ThenBy(o => o.Y));

        // ------------------------------------------------------------------
        // Tiện ích
        // ------------------------------------------------------------------
        private static CarData Car(int x, int y, string dir, string color) =>
            new CarData { x = x, y = y, length = 1, dir = dir, color = color };

        private static LevelData MakeLevel(int w, int h, int bar, params CarData[] cars) =>
            new LevelData { id = 100, name = "test", width = w, height = h, barSize = bar, cars = cars };

        /// <summary>
        /// Bản chép lại luật của level_solver.py: removed là bitmask các xe đã ra.
        /// Free(i): không có vật cản trên đường ra và mọi xe trên đường ra đã ra.
        /// BarCount: tổng (số xe đã ra mỗi màu % 3). Thua nếu BarCount >= barSize.
        /// </summary>
        private sealed class SolverRules
        {
            public readonly int N;
            private readonly int _bar;
            private readonly List<int>[] _blockers; // null = bị vật cản chặn mãi
            private readonly string[] _colors;

            public SolverRules(LevelData level)
            {
                N = level.cars.Length;
                _bar = level.barSize;
                _colors = level.cars.Select(c => c.color).ToArray();
                var obstacles = new HashSet<(int, int)>(level.obstacles.Select(o => (o.x, o.y)));
                var occupied = new Dictionary<(int, int), int>();
                var cells = new List<(int, int)>[N];
                for (int i = 0; i < N; i++)
                {
                    var (dx, dy) = Step(level.cars[i].dir);
                    cells[i] = Enumerable.Range(0, level.cars[i].length)
                        .Select(k => (level.cars[i].x + k * dx, level.cars[i].y + k * dy)).ToList();
                    foreach (var p in cells[i]) occupied[p] = i;
                }

                _blockers = new List<int>[N];
                for (int i = 0; i < N; i++)
                {
                    var (dx, dy) = Step(level.cars[i].dir);
                    var (x, y) = cells[i][cells[i].Count - 1];
                    var list = new List<int>();
                    for (x += dx, y += dy; x >= 0 && x < level.width && y >= 0 && y < level.height; x += dx, y += dy)
                    {
                        if (obstacles.Contains((x, y))) { list = null; break; }
                        if (occupied.TryGetValue((x, y), out int j)) list.Add(j);
                    }
                    _blockers[i] = list;
                }
            }

            private static (int, int) Step(string dir)
            {
                switch (dir)
                {
                    case "up": return (0, 1);
                    case "down": return (0, -1);
                    case "left": return (-1, 0);
                    default: return (1, 0);
                }
            }

            public bool Free(long removed, int i) =>
                (removed >> i & 1) == 0 && _blockers[i] != null && _blockers[i].All(j => (removed >> j & 1) != 0);

            private int BarCount(long removed) =>
                Enumerable.Range(0, N).Where(i => (removed >> i & 1) != 0)
                    .GroupBy(i => _colors[i]).Sum(g => g.Count() % 3);

            public (GameState, LoseReason) Expected(long removed)
            {
                long full = (1L << N) - 1;
                int bar = BarCount(removed);
                if (removed == full && bar == 0) return (GameState.Won, LoseReason.None);
                if (bar >= _bar) return (GameState.Lost, LoseReason.BarFull);
                if (!Enumerable.Range(0, N).Any(i => Free(removed, i))) return (GameState.Lost, LoseReason.NoMoves);
                return (GameState.Playing, LoseReason.None);
            }
        }
    }
}
