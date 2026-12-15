using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CarMatch.Core.Tests
{
    /// <summary>Test LevelData.Validate(), nhất là bước "bóc lớp" tìm xe kẹt vĩnh viễn.</summary>
    public class LevelDataTests
    {
        [TestCase("level_01.json")]
        [TestCase("level_02.json")]
        [TestCase("level_03.json")]
        [TestCase("level_04.json")]
        [TestCase("level_05.json")]
        public void RealLevels_AreValid(string file)
        {
            var level = JsonUtility.FromJson<LevelData>(File.ReadAllText(Path.Combine("Assets/StreamingAssets/Levels", file)).TrimStart('\uFEFF'));
            CollectionAssert.IsEmpty(level.Validate());
        }

        [Test]
        public void CarBlockedByObstacle_IsRejected()
        {
            // 3 xe đỏ dài 1. Xe ở (0,0) hướng phải bị vật cản (2,0) chắn mãi; hai xe hàng trên ra được.
            var level = Make(3, 2,
                Car(0, 1, "up"), Car(1, 1, "up"), Car(0, 0, "right"));
            level.obstacles = new[] { new CellData { x = 2, y = 0 } };

            var errors = level.Validate();
            Assert.AreEqual(1, errors.Count, string.Join(" | ", errors));
            StringAssert.Contains("1 xe không bao giờ ra được", errors[0]);
            StringAssert.Contains("Car#2", errors[0]);
        }

        [Test]
        public void HeadOnCars_AreRejected()
        {
            // Hai xe nhìn thẳng vào nhau ở giữa hàng dưới, xe thứ ba ra được.
            var level = Make(4, 2,
                Car(1, 0, "right"), Car(2, 0, "left"), Car(0, 1, "up"));

            var errors = level.Validate();
            Assert.AreEqual(1, errors.Count, string.Join(" | ", errors));
            StringAssert.Contains("2 xe không bao giờ ra được", errors[0]);
        }

        [Test]
        public void ChainOfBlockers_IsAccepted()
        {
            // Xe 0 bị xe 1 chặn, xe 1 bị xe 2 chặn, xe 2 ra được: bóc từng lớp thì ra hết.
            var level = Make(1, 4,
                Car(0, 0, "up"), Car(0, 1, "up"), Car(0, 2, "up"));
            CollectionAssert.IsEmpty(level.Validate());
            Assert.AreEqual(1, level.CreateBoard().GetMovableCars().Count, "Lúc đầu chỉ xe trên cùng ra được");
        }

        private static CarData Car(int x, int y, string dir) =>
            new CarData { x = x, y = y, length = 1, dir = dir, color = "red" };

        private static LevelData Make(int w, int h, params CarData[] cars) =>
            new LevelData { id = 200, name = "test", width = w, height = h, barSize = 7, cars = cars.ToArray() };
    }
}
