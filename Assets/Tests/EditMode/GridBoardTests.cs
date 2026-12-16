using System.Linq;
using NUnit.Framework;

namespace CarMatch.Core.Tests
{
    /// <summary>Luật bãi xe: xe nào ra được, chạy lối nào, garage nhả xe lúc nào. Nhớ: hàng cuối của rows là y = 0.</summary>
    public class GridBoardTests
    {
        private static GridBoard Board(params string[] rows) => TestLevels.Make(rows).CreateBoard();

        private static string Movable(GridBoard board) =>
            string.Join(" ", board.GetMovableCars().Select(c => c.Cell).OrderBy(c => c.Y).ThenBy(c => c.X));

        [Test]
        public void OnlyRoadRow_IsMovable_WhenLotIsFull()
        {
            Assert.AreEqual("(0,0) (1,0) (2,0)", Movable(Board("RRR", "BBB", "GGG")));
        }

        [Test]
        public void TakingACar_OpensNeighborsAboveAndBesides()
        {
            // Giống giây thứ 3 trong video game gốc: lối mở ra cho cả xe ở cột bên cạnh.
            var board = Board("RRR", "BBB", "#G#");
            Assert.AreEqual("(1,0)", Movable(board));
            board.Take(board.GetCarAt(new Cell(1, 0)));
            Assert.AreEqual("(1,1)", Movable(board));
            board.Take(board.GetCarAt(new Cell(1, 1)));
            Assert.AreEqual("(0,1) (2,1) (1,2)", Movable(board));
        }

        [Test]
        public void EnclosedEmptyCell_DoesNotOpenItsNeighbors()
        {
            // Ô trống (1,1) bị xe vây kín, không thông ra đường nên xe quanh nó vẫn bị chặn.
            var board = Board("RRR", "B.B", "GGG");
            Assert.AreEqual("(0,0) (1,0) (2,0)", Movable(board));
            board.Take(board.GetCarAt(new Cell(1, 0)));
            Assert.AreEqual("(0,0) (2,0) (0,1) (2,1) (1,2)", Movable(board));
        }

        [Test]
        public void Path_GoesAroundWalls_ByTheShortestWay()
        {
            var board = Board(
                "R..",
                "##.",
                "...");
            var take = board.Take(board.GetCarAt(new Cell(0, 2)));
            CollectionAssert.AreEqual(new[] { new Cell(1, 2), new Cell(2, 2), new Cell(2, 1), new Cell(2, 0) }, take.Path);
        }

        [Test]
        public void Path_IsEmpty_OnRoadRow()
        {
            var board = Board("R");
            Assert.IsEmpty(board.Take(board.GetCarAt(new Cell(0, 0))).Path);
        }

        [Test]
        public void BlockedCar_CannotBeTaken()
        {
            var board = Board("R", "B");
            Assert.Throws<System.InvalidOperationException>(() => board.Take(board.GetCarAt(new Cell(0, 1))));
            Assert.AreEqual(2, board.CarCount);
        }

        [Test]
        public void Garage_FillsEmptyDoor_AtStart()
        {
            var board = TestLevels.Make(new[] { "1", "." }, new[] { "RB" }).CreateBoard();
            Assert.AreEqual("red", board.GetCarAt(new Cell(0, 0)).Color);
            Assert.AreEqual(1, board.Garages[0].Count);
            Assert.AreEqual(2, board.CarCount, "Cars inside garages count too");
        }

        [Test]
        public void Garage_ReleasesNextCar_InOrder_UntilEmpty()
        {
            var board = TestLevels.Make(new[] { "1", "G" }, new[] { "RB" }).CreateBoard();
            var door = new Cell(0, 0);

            var first = board.Take(board.GetCarAt(door));
            Assert.AreEqual("red", first.Released.Color);
            Assert.AreSame(board.Garages[0], first.Garage);
            Assert.AreEqual("blue", board.Take(board.GetCarAt(door)).Released.Color);

            var last = board.Take(board.GetCarAt(door));
            Assert.IsNull(last.Released);
            Assert.IsNull(last.Garage);
            Assert.IsTrue(board.IsEmpty);
        }

        [Test]
        public void Garage_BlocksTheWay_EvenWhenEmpty()
        {
            // Garage đã hết xe vẫn chắn: xe ở (0,2) không chui qua garage (0,1) được.
            var board = TestLevels.Make(new[] { "R#", "1#", ".#" }, new[] { "" }).CreateBoard();
            Assert.AreEqual("", Movable(board));
        }

        [Test]
        public void TakingACarElsewhere_DoesNotTriggerGarage()
        {
            var board = TestLevels.Make(new[] { "1#", "GB" }, new[] { "R" }).CreateBoard();
            Assert.IsNull(board.Take(board.GetCarAt(new Cell(1, 0))).Released);
            Assert.AreEqual(1, board.Garages[0].Count);
        }
    }
}
