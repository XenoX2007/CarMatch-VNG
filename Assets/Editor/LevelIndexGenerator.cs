using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CarMatch.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarMatch.EditorTools
{
    /// <summary>
    /// Tự sinh StreamingAssets/Levels/index.json từ mọi file level_*.json trong thư mục đó,
    /// sắp xếp theo "id" đọc trong file (không theo tên file).
    /// Chạy ở 3 thời điểm: trước khi vào Play, trước khi build, và khi bấm menu Tools/Regenerate Level Index.
    /// Nhờ vậy thêm màn mới chỉ cần thả file JSON vào thư mục, không phải sửa index.json bằng tay.
    /// </summary>
    [InitializeOnLoad]
    public sealed class LevelIndexGenerator : IPreprocessBuildWithReport
    {
        private const string LevelsAssetPath = "Assets/StreamingAssets/" + LevelLoader.LevelsFolder;
        private const string IndexAssetPath = LevelsAssetPath + "/" + LevelLoader.IndexFile;
        private const string LevelFilePattern = "level_*.json";
        private const string LogPrefix = "[LevelIndexGenerator] ";

        /// <summary>Chỉ đọc trường id. Mặc định int.MinValue để phân biệt "thiếu id" với "id = 0".</summary>
        [Serializable]
        private sealed class IdOnly
        {
            public int id = int.MinValue;
        }

        /// <summary>Kết quả một lần sinh index.</summary>
        public sealed class Result
        {
            public readonly List<string> Files = new List<string>();   // tên file theo thứ tự id
            public readonly List<string> Errors = new List<string>();  // lỗi chặn (trùng id): không ghi index
            public readonly List<string> Warnings = new List<string>(); // file hỏng bị bỏ qua
            public bool Written;                                       // index.json có thay đổi và đã được ghi
            public bool Success => Errors.Count == 0;
        }

        // [InitializeOnLoad] gọi static constructor mỗi lần Unity nạp lại script trong Editor.
        static LevelIndexGenerator()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        // ---- 1. Trước khi vào Play ----
        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            // ExitingEditMode: đã bấm Play nhưng game chưa chạy, vẫn kịp ghi file và huỷ Play nếu lỗi.
            if (state != PlayModeStateChange.ExitingEditMode) return;

            var result = Generate();
            if (!result.Success)
            {
                EditorApplication.isPlaying = false; // huỷ Play để không chạy với index sai
                Debug.LogError(LogPrefix + "Play cancelled because the level data has errors (see above).");
            }
        }

        // ---- 2. Trước khi build ----
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            // Khi build, cảnh báo (file hỏng / thiếu id) cũng là lỗi: không để bản build thiếu màn mà không ai biết.
            var result = Generate();
            if (!result.Success || result.Warnings.Count > 0)
                throw new BuildFailedException(LogPrefix + string.Join("\n", result.Errors.Concat(result.Warnings)));
        }

        // ---- 3. Menu Tools/Regenerate Level Index ----
        [MenuItem("Tools/Regenerate Level Index")]
        private static void RegenerateFromMenu()
        {
            var result = Generate();
            if (result.Success)
                Debug.Log(LogPrefix + (result.Written ? "Wrote " : "Unchanged, ") +
                          $"{IndexAssetPath}: {result.Files.Count} level(s) ({string.Join(", ", result.Files)}).");
        }

        /// <summary>
        /// Quét thư mục, đọc id từng file, sắp xếp và ghi index.json (chỉ ghi khi nội dung thay đổi).
        /// Trùng id = lỗi, không ghi index. File không đọc được hoặc thiếu id = cảnh báo, bỏ qua file đó.
        /// </summary>
        public static Result Generate()
        {
            var result = new Result();
            var dir = Path.GetFullPath(LevelsAssetPath);
            if (!Directory.Exists(dir))
            {
                result.Errors.Add($"Folder not found: {LevelsAssetPath}.");
                LogAll(result);
                return result;
            }

            // Đọc id của từng file level_*.json (bỏ qua index.json).
            var entries = new List<(int id, string file)>();
            foreach (var path in Directory.GetFiles(dir, LevelFilePattern))
            {
                var file = Path.GetFileName(path);
                if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(file, LevelLoader.IndexFile, StringComparison.OrdinalIgnoreCase)) continue;

                IdOnly data;
                Core.LevelData level;
                try
                {
                    // TrimStart BOM: JsonUtility không đọc được file "UTF-8 with BOM".
                    var json = File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF');
                    data = JsonUtility.FromJson<IdOnly>(json);
                    level = JsonUtility.FromJson<Core.LevelData>(json);
                }
                catch (Exception e)
                {
                    result.Warnings.Add($"Skipped {file}: invalid JSON ({e.Message}).");
                    continue;
                }

                if (data == null || level == null || data.id == int.MinValue)
                {
                    result.Warnings.Add($"Skipped {file}: missing \"id\" field.");
                    continue;
                }

                // Cùng phép kiểm tra LevelLoader dùng lúc chạy (chữ lạ, garage sai chỗ, xe không có đường ra, màu không chia hết cho 3...).
                // Màn sai thì LevelLoader cũng sẽ bỏ, nên loại luôn khỏi index; khi build, cảnh báo này làm build dừng.
                var dataErrors = level.Validate();
                if (dataErrors.Count > 0)
                {
                    result.Warnings.Add($"Skipped {file}: invalid level data ({string.Join(" | ", dataErrors)}).");
                    continue;
                }
                entries.Add((data.id, file));
            }

            // Hai file cùng id thì không biết màn nào đứng trước: báo lỗi, không ghi index.
            foreach (var group in entries.GroupBy(e => e.id).Where(g => g.Count() > 1))
                result.Errors.Add($"Duplicate id {group.Key}: {string.Join(", ", group.Select(e => e.file))}.");

            WarnAboutMisnamedFiles(dir, result);

            if (result.Success)
            {
                result.Files.AddRange(entries.OrderBy(e => e.id).Select(e => e.file));
                if (result.Files.Count == 0)
                    result.Errors.Add($"No {LevelFilePattern} files in {LevelsAssetPath}.");
                else
                    result.Written = WriteIfChanged(Path.Combine(dir, LevelLoader.IndexFile), BuildJson(result.Files));
            }

            LogAll(result);
            return result;
        }

        /// <summary>
        /// File .json trong thư mục nhưng tên không có dạng level_*.json (ví dụ "bonus.json") sẽ không vào index:
        /// cảnh báo mỗi lần chạy để người thêm màn biết phải đổi tên. Khi build, cảnh báo này làm build dừng.
        /// </summary>
        private static void WarnAboutMisnamedFiles(string dir, Result result)
        {
            foreach (var path in Directory.GetFiles(dir, "*.json"))
            {
                var file = Path.GetFileName(path);
                if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue; // bỏ .json.meta, .jsonc...
                if (string.Equals(file, LevelLoader.IndexFile, StringComparison.OrdinalIgnoreCase)) continue;
                if (file.StartsWith("level_", StringComparison.OrdinalIgnoreCase)) continue;
                result.Warnings.Add($"{file} is not named like {LevelFilePattern}, so it is not in the index. Rename the file.");
            }
        }

        /// <summary>Định dạng giống index.json viết tay: mỗi file một dòng, thụt 4 dấu cách.</summary>
        private static string BuildJson(List<string> files)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"levels\": [\n");
            for (int i = 0; i < files.Count; i++)
            {
                var escaped = files[i].Replace("\\", "\\\\").Replace("\"", "\\\"");
                sb.Append("    \"").Append(escaped).Append('"').Append(i < files.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        /// <summary>Chỉ ghi khi khác nội dung cũ, để không làm Unity import lại và git báo đổi vô cớ.</summary>
        private static bool WriteIfChanged(string fullPath, string json)
        {
            if (File.Exists(fullPath) && File.ReadAllText(fullPath).Replace("\r\n", "\n") == json)
                return false;

            File.WriteAllText(fullPath, json, new UTF8Encoding(false)); // UTF-8 không BOM
            AssetDatabase.ImportAsset(IndexAssetPath);
            return true;
        }

        private static void LogAll(Result result)
        {
            foreach (var w in result.Warnings) Debug.LogWarning(LogPrefix + w);
            foreach (var e in result.Errors) Debug.LogError(LogPrefix + e);
            if (result.Written) Debug.Log(LogPrefix + $"Updated {IndexAssetPath}: {string.Join(", ", result.Files)}.");
        }
    }
}
