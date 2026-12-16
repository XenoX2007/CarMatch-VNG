using System;
using System.Collections;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Chuyển động từ đầu tới cuối trong một khoảng thời gian, tự viết nên không cần thư viện.
    /// Dùng: StartCoroutine(Tween.Run(0.2f, Ease.Out, k => transform.position = Vector3.LerpUnclamped(a, b, k))).
    /// </summary>
    public static class Tween
    {
        /// <param name="ease">Đường cong: nhận tiến độ thời gian 0..1, trả tiến độ chuyển động.</param>
        /// <param name="apply">Được gọi mỗi khung hình; lần cuối luôn đúng tại ease(1) nên không bị dừng lưng chừng.</param>
        public static IEnumerator Run(float seconds, Func<float, float> ease, Action<float> apply)
        {
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / seconds);
                apply(ease(t));
                yield return null;
            }
        }
    }

    /// <summary>Các đường cong chuyển động.</summary>
    public static class Ease
    {
        /// <summary>Nhanh rồi chậm dần: dùng khi vật tới nơi.</summary>
        public static float Out(float t) => 1f - (1f - t) * (1f - t);

        /// <summary>Chậm rồi nhanh dần: dùng khi vật bị hút đi.</summary>
        public static float In(float t) => t * t;

        /// <summary>Lấy đà rồi chạy tiếp, không phanh ở cuối: dùng cho xe xuất phát.</summary>
        public static float SoftIn(float t) => t * (0.4f + 0.6f * t);

        /// <summary>Vượt quá đích một chút rồi lùi lại: dùng khi vật bật ra.</summary>
        public static float OutBack(float t)
        {
            const float overshoot = 1.7f;
            float u = t - 1f;
            return 1f + u * u * ((overshoot + 1f) * u + overshoot);
        }

        /// <summary>Đi rồi quay về (0 -> 1 -> 0): dùng cho phồng, lún.</summary>
        public static float Bump(float t) => Mathf.Sin(t * Mathf.PI);

        /// <summary>Không uốn gì: tự tính trong hàm apply.</summary>
        public static float Linear(float t) => t;
    }
}
