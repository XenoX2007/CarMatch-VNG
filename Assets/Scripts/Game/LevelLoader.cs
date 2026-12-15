using System;
using System.Collections.Generic;
using System.Threading;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace CarMatch.Game
{
    /// <summary>Kết quả nạp màn: các màn hợp lệ theo thứ tự trong index.json, và lỗi của các file bị bỏ qua.</summary>
    public sealed class LevelLoadResult
    {
        public readonly List<LevelData> Levels = new List<LevelData>();
        public readonly List<string> Errors = new List<string>();
        public bool HasLevels => Levels.Count > 0;
    }

    /// <summary>
    /// Đọc StreamingAssets/Levels/index.json rồi đọc từng file màn trong đó bằng UnityWebRequest
    /// (bắt buộc trên WebGL, vì ở đó StreamingAssets là URL chứ không phải thư mục).
    /// Thêm màn mới: đặt file tên level_XX.json (id không trùng) vào thư mục Levels; không sửa code.
    /// index.json được Editor/LevelIndexGenerator sinh tự động khi bấm Play hoặc build, đừng sửa tay.
    /// </summary>
    public static class LevelLoader
    {
        public const string LevelsFolder = "Levels";
        public const string IndexFile = "index.json";

        /// <summary>Nạp toàn bộ màn trong index.json. File nào lỗi thì ghi vào Errors và bỏ qua, các màn khác vẫn nạp.</summary>
        public static async Awaitable<LevelLoadResult> LoadAllAsync(CancellationToken ct = default)
        {
            var result = new LevelLoadResult();

            LevelIndex index;
            try
            {
                var indexText = await GetTextAsync(GetUrl(IndexFile), ct);
                index = JsonUtility.FromJson<LevelIndex>(indexText);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e)
            {
                Fail(result, $"Không đọc được {LevelsFolder}/{IndexFile}: {e.Message}");
                return result;
            }

            if (index?.levels == null || index.levels.Length == 0)
            {
                Fail(result, $"{LevelsFolder}/{IndexFile} không có màn nào trong \"levels\".");
                return result;
            }

            // Gửi mọi request cùng lúc rồi chờ lần lượt theo thứ tự trong index.
            var requests = new List<(string file, UnityWebRequest req, UnityWebRequestAsyncOperation op)>();
            try
            {
                foreach (var file in index.levels)
                {
                    if (string.IsNullOrWhiteSpace(file)) continue;
                    UnityWebRequest req = null;
                    try
                    {
                        req = UnityWebRequest.Get(GetUrl(file));
                        requests.Add((file, req, req.SendWebRequest()));
                    }
                    catch (Exception e)
                    {
                        req?.Dispose();
                        Fail(result, $"Bỏ qua {file}: {e.Message}");
                    }
                }

                foreach (var (file, req, op) in requests)
                {
                    try
                    {
                        var text = await AwaitRequest(req, op, ct);
                        var level = Parse(file, text);
                        result.Levels.Add(level);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception e)
                    {
                        Fail(result, $"Bỏ qua {file}: {e.Message}");
                    }
                }
            }
            finally
            {
                foreach (var r in requests) r.req.Dispose();
            }

            return result;
        }

        /// <summary>Nạp một file màn (ví dụ "level_01.json"). Ném lỗi nếu không đọc được hoặc dữ liệu sai.</summary>
        public static async Awaitable<LevelData> LoadLevelAsync(string fileName, CancellationToken ct = default)
        {
            var text = await GetTextAsync(GetUrl(fileName), ct);
            return Parse(fileName, text);
        }

        /// <summary>URL tới một file trong StreamingAssets/Levels, dùng được cho UnityWebRequest trên mọi nền tảng.</summary>
        public static string GetUrl(string fileName)
        {
            var path = Application.streamingAssetsPath + "/" + LevelsFolder + "/" + fileName;
            // WebGL/Android đã là URL (http://, jar:file://); Editor/Windows là đường dẫn file thường.
            return path.Contains("://") ? path : new Uri(path).AbsoluteUri;
        }

        private static LevelData Parse(string fileName, string text)
        {
            LevelData level;
            try
            {
                level = JsonUtility.FromJson<LevelData>(text);
            }
            catch (ArgumentException e)
            {
                throw new FormatException($"JSON không hợp lệ: {e.Message}", e);
            }
            if (level == null) throw new FormatException("File rỗng.");

            var errors = level.Validate();
            if (errors.Count > 0) throw new FormatException(string.Join(" | ", errors));

            if (string.IsNullOrWhiteSpace(level.name)) level.name = $"Màn {level.id}";
            return level;
        }

        private static async Awaitable<string> GetTextAsync(string url, CancellationToken ct)
        {
            using (var req = UnityWebRequest.Get(url))
                return await AwaitRequest(req, req.SendWebRequest(), ct);
        }

        private static async Awaitable<string> AwaitRequest(UnityWebRequest req, UnityWebRequestAsyncOperation op, CancellationToken ct)
        {
            // useSynchronizationContext: token từ CancelAfter hủy trên thread pool, còn Abort phải chạy trên main thread.
            using (ct.Register(req.Abort, useSynchronizationContext: true))
                await op;

            ct.ThrowIfCancellationRequested();
            if (req.result != UnityWebRequest.Result.Success)
                throw new Exception($"{req.error} ({req.url})");

            // Bỏ BOM nếu file được lưu dạng "UTF-8 with BOM", JsonUtility không đọc được ký tự này.
            return req.downloadHandler.text.TrimStart('\uFEFF');
        }

        private static void Fail(LevelLoadResult result, string message)
        {
            result.Errors.Add(message);
            Debug.LogError("[LevelLoader] " + message);
        }
    }
}
