using NUnit.Framework;

namespace CarMatch.Core.Tests
{
    /// <summary>Đọc rows/garages và Validate(): màn đúng thì qua, màn sai thì báo lỗi dễ hiểu.</summary>
    public class LevelDataTests
    {
        [TestCaseSource(typeof(TestLevels), nameof(TestLevels.Files))]
        public void RealLevels_AreValid(string file)
        {
            CollectionAssert.IsEmpty(TestLevels.Load(file).Validate());
        }

        [Test]
        public void Rows_AreReadTopToBottom_LastRowIsTheRoad()
        {
            var board = TestLevels.Make(new[] { "R#", "1.", "GB" }, new[] { "Y" }).CreateBoard();
            Assert.AreEqual("red", board.GetCarAt(new Cell(0, 2)).Color);
            Assert.AreEqual("blue", board.GetCarAt(new Cell(1, 0)).Color);
            CollectionAssert.AreEqual(new[] { new Cell(1, 2) }, board.Walls);
            Assert.AreEqual(new Cell(0, 1), board.Garages[0].Cell);
            Assert.AreEqual(new Cell(0, 0), board.Garages[0].Door);
        }

        [Test]
        public void SpacesAndLowerCase_AreAccepted()
        {
            CollectionAssert.IsEmpty(TestLevels.Make(new[] { "r R r" }).Validate());
        }

        // Mỗi dòng: rows nối bằng '/', garages nối bằng '/' (null = không có), đoạn chữ phải có trong lỗi.
        [TestCase("", null, "row 1 is empty")]
        [TestCase("RRR/RR", null, "row 2 has 2 cells, row 1 has 3")]
        [TestCase("RRX", null, "unknown letter 'X' in row 1")]
        [TestCase("...", null, "there are no cars")]
        [TestCase("RRRB", null, "1 blue cars, not a multiple of 3")]
        [TestCase("1#/RR", null, "garage 1 is in \"rows\" but not in \"garages\"")]
        [TestCase("RRR", "B", "garage 1 is in \"garages\" but not in \"rows\"")]
        [TestCase("11/RR", "R", "garage 1 appears twice")]
        [TestCase("RRR/1..", "BBB", "garage 1 needs a free cell or a car below it")]
        [TestCase("1R/#R", "R", "garage 1 needs a free cell or a car below it")]
        [TestCase("1R/R#", "Z", "unknown letter 'Z' in garage 1")]
        [TestCase("RBR/###/BRB", null, "3 car(s) can never reach the road")]
        public void BadLevel_IsRejected(string rows, string garages, string expected)
        {
            var errors = TestLevels.Make(rows.Split('/'), garages?.Split('/')).Validate();
            Assert.AreEqual(1, errors.Count, string.Join(" | ", errors));
            StringAssert.Contains(expected, errors[0]);
        }

        [Test]
        public void MissingRows_AndSmallBar_AreRejected()
        {
            StringAssert.Contains("\"rows\" is empty", new LevelData { id = 9 }.Validate()[0]);
            StringAssert.Contains("barSize = 2", TestLevels.Make(new[] { "RRR" }, null, 2).Validate()[0]);
        }

        [Test]
        public void CarsInsideGarages_CountTowardMultiplesOfThree()
        {
            CollectionAssert.IsEmpty(TestLevels.Make(new[] { "1", "R" }, new[] { "RR" }).Validate());
            StringAssert.Contains("2 red cars", TestLevels.Make(new[] { "1", "R" }, new[] { "R" }).Validate()[0]);
        }
    }
}
