using System.IO;
using UnityEngine;

namespace CarMatch.Core.Tests
{
    /// <summary>Cách tạo màn cho test: đọc màn thật, hoặc vẽ màn nhỏ ngay trong test.</summary>
    internal static class TestLevels
    {
        public static readonly string[] Files = { "level_01.json", "level_02.json", "level_03.json", "level_04.json", "level_05.json" };

        public static LevelData Load(string file) =>
            JsonUtility.FromJson<LevelData>(File.ReadAllText(Path.Combine("Assets/StreamingAssets/Levels", file)).TrimStart('\uFEFF'));

        public static LevelData Make(string[] rows, string[] garages = null, int barSize = 7) =>
            new LevelData { id = 100, name = "test", barSize = barSize, rows = rows, garages = garages };
    }
}
