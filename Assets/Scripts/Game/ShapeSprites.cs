using System;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Hai hình duy nhất của game, tự vẽ bằng code nên không cần file ảnh: ô vuông bo góc và tam giác (mũi tên).
    /// Không giữ trong biến static: bấm Play không nạp lại domain, texture tĩnh sẽ thành tham chiếu chết ở lần Play sau.
    /// GameController tạo một bộ và gọi Dispose khi thoát.
    /// </summary>
    public sealed class ShapeSprites : IDisposable
    {
        private const int Size = 64;
        private const float CornerPixels = 20f;
        private const float BoxPixelsPerUnit = 125f; // 20 px / 125 = góc bo 0.16 ô

        /// <summary>Ô vuông bo góc, cắt 9 mảnh: kéo dài bao nhiêu thì góc vẫn tròn đều.</summary>
        public Sprite RoundedBox { get; }

        /// <summary>Tam giác chỉ lên trên, cạnh 1 đơn vị.</summary>
        public Sprite Triangle { get; }

        public ShapeSprites()
        {
            RoundedBox = Create("RoundedBox", BoxPixelsPerUnit, Vector4.one * (CornerPixels + 2f), RoundedBoxAlpha);
            Triangle = Create("Triangle", Size, Vector4.zero, TriangleAlpha);
        }

        public void Dispose()
        {
            Release(RoundedBox);
            Release(Triangle);
        }

        private static void Release(Sprite sprite)
        {
            if (sprite == null) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        private static Sprite Create(string name, float pixelsPerUnit, Vector4 border, Func<float, float, float> alphaAt)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    // Alpha giảm dần trong 1 pixel ở rìa để cạnh không bị răng cưa.
                    float alpha = Mathf.Clamp01(alphaAt(x + 0.5f, y + 0.5f));
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), Vector2.one * 0.5f, pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        }

        private static float RoundedBoxAlpha(float x, float y)
        {
            // Khoảng cách từ điểm tới phần lõi của hình; vượt bán kính góc là ra ngoài.
            const float half = Size / 2f;
            const float core = half - 1f - CornerPixels;
            float dx = Mathf.Max(Mathf.Abs(x - half) - core, 0f);
            float dy = Mathf.Max(Mathf.Abs(y - half) - core, 0f);
            return CornerPixels - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f;
        }

        private static float TriangleAlpha(float x, float y)
        {
            const float margin = 4f;
            float halfWidthHere = (Size - margin - y) * 0.5f; // hẹp dần về đỉnh
            float side = halfWidthHere - Mathf.Abs(x - Size / 2f);
            return Mathf.Min(side, y - margin) + 0.5f;
        }
    }
}
