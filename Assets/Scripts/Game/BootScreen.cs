using System;
using System.Text;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Màn khởi động tối giản: nạp toàn bộ màn bằng LevelLoader rồi in kết quả lên một UI Text.
    /// Dùng để kiểm tra bản build (nhất là WebGL) đọc được StreamingAssets/Levels trước khi có giao diện chơi thật.
    /// </summary>
    public sealed class BootScreen : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Text statusText;

        private async void Start()
        {
            SetText("Loading levels...");
            try
            {
                // destroyCancellationToken: rời scene giữa chừng thì huỷ request, không ghi vào Text đã bị huỷ.
                var result = await LevelLoader.LoadAllAsync(destroyCancellationToken);
                SetText(Describe(result));
            }
            catch (OperationCanceledException)
            {
                // Scene bị đóng trong lúc nạp: không làm gì.
            }
            catch (Exception e)
            {
                SetText("<color=#ff6b6b>Unexpected error: " + e.Message + "</color>");
                Debug.LogException(e);
            }
        }

        private static string Describe(LevelLoadResult result)
        {
            var sb = new StringBuilder();
            sb.Append("Loaded ").Append(result.Levels.Count).Append(result.Levels.Count == 1 ? " level" : " levels");
            foreach (var level in result.Levels)
                sb.Append("\n  ").Append(level.id).Append(". ").Append(level.name);

            if (!result.HasLevels)
                sb.Append("\n<color=#ff6b6b>No playable levels.</color>");

            if (result.Errors.Count > 0)
            {
                sb.Append("\n\n<color=#ff6b6b>").Append(result.Errors.Count).Append(result.Errors.Count == 1 ? " error:" : " errors:");
                foreach (var error in result.Errors) sb.Append("\n  ").Append(error);
                sb.Append("</color>");
            }
            return sb.ToString();
        }

        private void SetText(string text)
        {
            if (statusText != null) statusText.text = text;
        }
    }
}
