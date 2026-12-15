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
                Debug.LogError(LogPrefix + "Đã huỷ Play vì dữ liệu màn có lỗi (xem lỗi phía trên).");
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
                Debug.Log(LogPrefix + (result.Written ? "Đã ghi " : "Không đổi, ") +
                          $"{IndexAssetPath}: {result.Files.Count} màn ({string.Join(", ", result.Files)}).");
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
                result.Errors.Add($"Không thấy thư mục {LevelsAssetPath}.");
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
                try
                {
                    // TrimStart BOM: JsonUtility không đọc được file "UTF-8 with BOM".
                    data = JsonUtility.FromJson<IdOnly>(File.ReadAllText(path, Encoding.UTF8).TrimStart('﻿'));
                }
                catch (Exception e)
                {
                    result.Warnings.Add($"Bỏ qua {file}: JSON không hợp lệ ({e.Message}).");
                    continue;
                }

                if (data == null || data.id == int.MinValue)
                {
                    result.Warnings.Add($"Bỏ qua {file}: thiếu trường \"id\".");
                    continue;
                }
                entries.Add((data.id, file));
            }

            // Hai file cùng id thì không biết màn nào đứng trước: báo lỗi, không ghi index.
            foreach (var group in entries.GroupBy(e => e.id).Where(g => g.Count() > 1))
                result.Errors.Add($"Trùng id {group.Key}: {string.Join(", ", group.Select(e => e.file))}.");

            WarnAboutDroppedFiles(dir, result);

            if (result.Success)
            {
                result.Files.AddRange(entries.OrderBy(e => e.id).Select(e => e.file));
                if (result.Files.Count == 0)
                    result.Errors.Add($"Không có file {LevelFilePattern} nào trong {LevelsAssetPath}.");
                else
                    result.Written = WriteIfChanged(Path.Combine(dir, LevelLoader.IndexFile), BuildJson(result.Files));
            }

            LogAll(result);
            return result;
        }

        /// <summary>
        /// File có trong index cũ, vẫn còn trên đĩa nhưng không đặt tên level_*.json (ví dụ "bonus.json")
        /// sẽ bị loại khỏi index mới: cảnh báo để người thêm màn biết phải đổi tên.
        /// </summary>
        private static void WarnAboutDroppedFiles(string dir, Result result)
        {
            var indexPath = Path.Combine(dir, LevelLoader.IndexFile);
            if (!File.Exists(indexPath)) return;

            string[] oldFiles;
            try { oldFiles = JsonUtility.FromJson<Core.LevelIndex>(File.ReadAllText(indexPath).TrimStart('﻿'))?.levels; }
            catch (ArgumentException) { return; } // index cũ hỏng: sẽ được ghi đè, không cần cảnh báo

            if (oldFiles == null) return;
            foreach (var file in oldFiles)
            {
                if (string.IsNullOrWhiteSpace(file) || !File.Exists(Path.Combine(dir, file))) continue;
                bool matchesPattern = file.StartsWith("level_", StringComparison.OrdinalIgnoreCase) &&
                                      file.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
                if (!matchesPattern)
                    result.Warnings.Add($"{file} có trong index cũ nhưng sẽ bị bỏ vì tên không có dạng {LevelFilePattern}. Hãy đổi tên file.");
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
            if (result.Written) Debug.Log(LogPrefix + $"Đã cập nhật {IndexAssetPath}: {string.Join(", ", result.Files)}.");
        }
    }
}
