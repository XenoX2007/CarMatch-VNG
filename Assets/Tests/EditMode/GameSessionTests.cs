using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace CarMatch.Core.Tests
{
    /// <summary>
    /// Test GameSession trên 5 màn thật. Kết quả được so với SolverRules: bản chép lại luật của
    /// Tools/level_solver.py (bãi là một chuỗi ký tự), không dùng GridBoard/HoldingBar, để không lấy code kiểm chính nó.
    /// </summary>
    public class GameSessionTests
    {
        /// <summary>Lời giải in ra bởi: python Tools/level_solver.py. Đổi màn thì chạy lại và chép vào đây.</summary>
        private static readonly Dictionary<string, string> SolverSolutions = new Dictionary<string, string>
        {
            ["level_01.json"] = "(2,0) (1,0) (0,0) (2,1) (1,1) (0,1) (2,2) (0,2) (1,2) (1,3) (2,3) (0,3)",
            ["level_02.json"] = "(3,0) (3,1) (4,1) (2,0) (2,1) (1,1) (3,2) (2,2) (2,3) (0,1) (4,2) (1,2) (0,2) (3,3) (1,3)",
            ["level_03.json"] = "(4,0) (4,1) (1,0) (1,1) (2,1) (5,1) (0,1) (5,2) (5,3) (2,2) (0,2) (2,3) (3,3) (3,4) (3,2) (4,4) (0,3) (0,4) (1,4) (5,4) (2,4)",
            ["level_04.json"] = "(5,0) (1,0) (5,1) (1,1) (5,2) (6,2) (4,2) (3,2) (1,2) (2,2) (1,2) (1,2) (4,3) (3,1) (1,2) (1,2) (1,2) (4,4) (5,4) (0,2) (6,4) (2,3) (2,4) (1,4) (6,3) (0,3) (0,4)",
            ["level_05.json"] = "(5,0) (3,0) (0,0) (0,1) (1,0) (1,0) (1,0) (5,1) (4,1) (1,0) (5,2) (4,2) (3,2) (2,2) (6,1) (1,2) (5,3) (5,3) (2,1) (3,3) (1,3) (5,3) (5,3) (6,3) (1,3) (1,3) (3,4) (2,4) (1,3) (4,4) (2,5) (1,5) (0,5) (0,4) (0,3) (6,4) (6,5) (5,5) (4,5)",
        };

        private static List<Cell> Solution(string file) =>
            Regex.Matches(SolverSolutions[file], @"\((\d+),(\d+)\)").Cast<Match>()
                .Select(m => new Cell(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value))).ToList();

        // ------------------------------------------------------------------ thắng

        [TestCaseSource(typeof(TestLevels), nameof(TestLevels.Files))]
        public void SolverSolution_Wins(string file)
        {
            var session = new GameSession(TestLevels.Load(file));
            int cars = session.Board.CarCount;
            foreach (var cell in Solution(file))
            {
                Assert.AreEqual(GameState.Playing, session.State, $"Before {cell}");
                Assert.AreEqual(TapOutcome.Exited, session.Tap(cell).Outcome, $"Tap {cell}");
            }
            Assert.AreEqual(GameState.Won, session.State);
            Assert.AreEqual(LoseReason.None, session.LoseReason);
            Assert.AreEqual(cars, session.MoveCount);
        }

        [Test]
        public void NotWon_UntilGarageIsEmptyToo()
        {
            var session = new GameSession(TestLevels.Make(new[] { "1", "R" }, new[] { "RRRRR" }));
            var door = new Cell(0, 0);
            for (int i = 0; i < 5; i++) Assert.AreEqual(GameState.Playing, session.Tap(door).State, $"Tap {i}");
            Assert.AreEqual(GameState.Won, session.Tap(door).State);
        }

        // ------------------------------------------------------------------ chơi bừa, so với luật của solver

        [TestCaseSource(typeof(TestLevels), nameof(TestLevels.Files))]
        public void RandomTaps_MatchSolverRules_UntilGameEnds(string file)
        {
            var level = TestLevels.Load(file);
            int lost = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var rng = new System.Random(seed);
                var session = new GameSession(level);
                var rules = new SolverRules(level);
                for (int step = 0; session.State == GameState.Playing; step++)
                {
                    Assert.Less(step, 10000, "The game never ended");
                    // Chạm bừa vào ô bất kỳ: có thể là xe, tường, ô trống hay garage.
                    var cell = new Cell(rng.Next(session.Board.Width), rng.Next(session.Board.Height));
                    var expected = rules.Tap(cell.X, cell.Y);
                    var result = session.Tap(cell);
                    string where = $"seed {seed} step {step} tap {cell}";
                    Assert.AreEqual(expected, result.Outcome, where);
                    Assert.AreEqual(rules.State, session.State, where);
                    Assert.AreEqual(rules.State == GameState.Lost ? LoseReason.BarFull : LoseReason.None, session.LoseReason, where);
                    Assert.AreEqual(rules.BarCount, session.Bar.Count, where);
                }
                if (session.State == GameState.Lost) lost++;
            }
            TestContext.WriteLine($"{file}: lost {lost} of 200 random games");
            if (level.id == 1) Assert.AreEqual(0, lost, "Level 1 cannot be lost");
            if (level.id >= 3) Assert.Greater(lost, 100, "Hard levels must punish random taps");
        }

        // ------------------------------------------------------------------ thua

        [Test]
        public void BarFull_Loses()
        {
            var session = new GameSession(TestLevels.Make(new[] { "RBG" }, null, 3));
            session.Tap(new Cell(0, 0));
            session.Tap(new Cell(1, 0));
            var last = session.Tap(new Cell(2, 0));
            Assert.AreEqual(GameState.Lost, last.State);
            Assert.AreEqual(LoseReason.BarFull, last.LoseReason);
            Assert.IsTrue(last.EndedGame);
        }

        [Test]
        public void MatchIsRemoved_BeforeCheckingFullBar()
        {
            // Thanh 3 chỗ, xe đỏ thứ ba lấp đầy thanh nhưng ghép xong thì thanh trống: không thua.
            var session = new GameSession(TestLevels.Make(new[] { "RRRB" }, null, 3));
            for (int x = 0; x < 3; x++) session.Tap(new Cell(x, 0));
            Assert.AreEqual(GameState.Playing, session.State);
            Assert.IsTrue(session.Bar.IsEmpty);
        }

        [Test]
        public void NoMoves_IsASafetyNet_ForUncheckedLevels()
        {
            // Xe bị tường chặn mãi. Validate() loại màn này, nhưng GameSession vẫn phải kết thúc được ván.
            var session = new GameSession(TestLevels.Make(new[] { "R", "#" }));
            Assert.AreEqual(GameState.Lost, session.State);
            Assert.AreEqual(LoseReason.NoMoves, session.LoseReason);
        }

        // ------------------------------------------------------------------ dữ liệu cho animation

        [Test]
        public void BlockedTap_ChangesNothing()
        {
            var session = new GameSession(TestLevels.Make(new[] { "R", "B" }));
            var result = session.Tap(new Cell(0, 1));
            Assert.AreEqual(TapOutcome.Blocked, result.Outcome);
            Assert.AreEqual("red", result.Car.Color);
            Assert.AreEqual(0, session.MoveCount);
            Assert.AreEqual(2, session.Board.CarCount);
            Assert.AreEqual(TapOutcome.NoCar, session.Tap(new Cell(5, 5)).Outcome);
        }

        [Test]
        public void ThirdCar_ReturnsMatchAndGarageData()
        {
            // Đỏ, xanh, đỏ, đỏ: xe đỏ cuối chen vào vị trí 2 và ghép với hai xe đỏ ở vị trí 0, 1.
            var session = new GameSession(TestLevels.Make(new[] { "##1#", "RBRR" }, new[] { "G" }));
            session.Tap(new Cell(0, 0));
            session.Tap(new Cell(1, 0));
            var second = session.Tap(new Cell(2, 0));
            Assert.AreEqual(1, second.InsertIndex);
            Assert.AreEqual("green", second.Released.Color);
            Assert.AreSame(session.Board.Garages[0], second.Garage);

            var third = session.Tap(new Cell(3, 0));
            Assert.AreEqual(2, third.InsertIndex);
            Assert.AreEqual(0, third.MatchedStartIndex);
            Assert.IsTrue(third.Matched.Count == 3 && third.Matched.All(c => c.Color == "red"));
            Assert.AreEqual(1, session.Bar.Count);
        }

        // ------------------------------------------------------------------ kết thúc và chơi lại

        [Test]
        public void TapsAfterTheEnd_AreIgnored()
        {
            var session = new GameSession(TestLevels.Make(new[] { "RBGY" }, null, 3));
            for (int x = 0; x < 3; x++) session.Tap(new Cell(x, 0));
            Assert.AreEqual(GameState.Lost, session.State);

            var result = session.Tap(new Cell(3, 0));
            Assert.AreEqual(TapOutcome.Ignored, result.Outcome);
            Assert.IsFalse(result.EndedGame);
            Assert.AreEqual(3, session.MoveCount);
            Assert.AreEqual(1, session.Board.CarCount);
        }

        [TestCaseSource(typeof(TestLevels), nameof(TestLevels.Files))]
        public void Restart_ReturnsToInitialState(string file)
        {
            var session = new GameSession(TestLevels.Load(file));
            string start = Describe(session.Board);
            var rng = new System.Random(7);
            while (session.State == GameState.Playing)
            {
                var movable = session.Board.GetMovableCars();
                session.Tap(movable[rng.Next(movable.Count)].Cell);
            }
            session.Restart();

            Assert.AreEqual(GameState.Playing, session.State);
            Assert.AreEqual(LoseReason.None, session.LoseReason);
            Assert.AreEqual(0, session.MoveCount);
            Assert.IsTrue(session.Bar.IsEmpty);
            Assert.AreEqual(start, Describe(session.Board));
            foreach (var cell in Solution(file)) session.Tap(cell);
            Assert.AreEqual(GameState.Won, session.State);
        }

        private static string Describe(GridBoard board) =>
            string.Join(";", board.Cars.OrderBy(c => c.Id)) + "|" + string.Join(",", board.Garages.Select(g => g.Count));

        /// <summary>Chép lại luật của level_solver.py: bãi là chuỗi ký tự, loang bằng ngăn xếp, thanh chờ chỉ là số đếm.</summary>
        private sealed class SolverRules
        {
            private readonly StringBuilder _grid;
            private readonly int _width, _height, _bar;
            private readonly Dictionary<int, Queue<char>> _garageAtDoor = new Dictionary<int, Queue<char>>();
            private readonly Dictionary<char, int> _held = new Dictionary<char, int>();

            public GameState State { get; private set; } = GameState.Playing;
            public int BarCount => _held.Values.Sum();

            public SolverRules(LevelData level)
            {
                _grid = new StringBuilder(string.Concat(level.rows));
                _width = level.rows[0].Length;
                _height = level.rows.Length;
                _bar = level.barSize;
                for (int i = 0; i < _grid.Length; i++)
                    if (char.IsDigit(_grid[i])) _garageAtDoor[i + _width] = new Queue<char>(level.garages[_grid[i] - '1']);
                foreach (int door in _garageAtDoor.Keys) Feed(door);
            }

            public TapOutcome Tap(int x, int y)
            {
                int i = (_height - 1 - y) * _width + x;
                if (!char.IsLetter(_grid[i])) return TapOutcome.NoCar;
                if (!Movable().Contains(i)) return TapOutcome.Blocked;

                char color = _grid[i];
                _held.TryGetValue(color, out int n);
                _held[color] = (n + 1) % 3;
                _grid[i] = '.';
                Feed(i);
                if (BarCount >= _bar) State = GameState.Lost;
                else if (BarCount == 0 && !Enumerable.Range(0, _grid.Length).Any(k => char.IsLetter(_grid[k]))) State = GameState.Won;
                return TapOutcome.Exited;
            }

            private void Feed(int door)
            {
                if (_grid[door] == '.' && _garageAtDoor.TryGetValue(door, out var queue) && queue.Count > 0) _grid[door] = queue.Dequeue();
            }

            private HashSet<int> Movable()
            {
                var cars = new HashSet<int>();
                var seen = new HashSet<int>();
                var stack = new Stack<int>(Enumerable.Range(_grid.Length - _width, _width));
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    if (!seen.Add(i)) continue;
                    if (char.IsLetter(_grid[i])) cars.Add(i);
                    if (_grid[i] != '.') continue;
                    if (i + _width < _grid.Length) stack.Push(i + _width);
                    if (i >= _width) stack.Push(i - _width);
                    if (i % _width > 0) stack.Push(i - 1);
                    if (i % _width < _width - 1) stack.Push(i + 1);
                }
                return cars;
            }
        }
    }
}
