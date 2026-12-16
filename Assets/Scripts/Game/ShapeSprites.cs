using System;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Các hình của game, tự vẽ bằng code nên không cần file ảnh: ô vuông bo góc và 6 ký hiệu trên nóc xe.
    /// Không giữ trong biến static: bấm Play không nạp lại domain, texture tĩnh sẽ thành tham chiếu chết ở lần Play sau.
    /// GameController tạo một bộ và gọi Dispose khi thoát.
    /// </summary>
    public sealed class ShapeSprites : IDisposable
    {
        private const int Size = 64;
        private const float CornerPixels = 20f;
        /// <summary>Ô nhỏ được vẽ to gấp 4 rồi thu lại, xem AddBox.</summary>
        public const float SmallBoxScale = 0.25f;

        private const float BoxPixelsPerUnit = 125f; // 20 px / 125 = góc bo 0.16 ô

        private readonly Material _material;
        private readonly Sprite _roundedBox; // cắt 9 mảnh: kéo dài bao nhiêu thì góc vẫn tròn đều
        private readonly Sprite[] _symbols = new Sprite[Enum.GetValues(typeof(CarSymbol)).Length];

        public ShapeSprites(Material material)
        {
            _material = material;
            _roundedBox = Create("RoundedBox", BoxPixelsPerUnit, Vector4.one * (CornerPixels + 2f), RoundedBoxAlpha);
            for (int i = 0; i < _symbols.Length; i++)
            {
                var symbol = (CarSymbol)i;
                _symbols[i] = Create(symbol.ToString(), Size, Vector4.zero, (x, y) => SymbolAlpha(symbol, x, y));
            }
        }

        public void Dispose()
        {
            Release(_roundedBox);
            foreach (var symbol in _symbols) Release(symbol);
        }

        // ------------------------------------------------------------- thêm hình vào scene

        /// <summary>Thêm một ô vuông bo góc làm con của parent.</summary>
        public SpriteRenderer AddBox(Transform parent, string name, Vector2 localPosition, float width, float height, Color color, int order)
        {
            // Ô 9 mảnh không nhỏ hơn 2 góc bo được, nên mảnh nhỏ thì vẽ ở cỡ gấp 4 rồi thu lại.
            float shrink = Mathf.Min(width, height) < 0.4f ? SmallBoxScale : 1f;
            var part = Add(parent, name, _roundedBox, localPosition, color, order);
            part.drawMode = SpriteDrawMode.Sliced;
            part.size = new Vector2(width, height) / shrink;
            part.transform.localScale = Vector3.one * shrink;
            return part;
        }

        public SpriteRenderer AddSymbol(Transform parent, CarSymbol symbol, float size, Color color, int order)
        {
            var part = Add(parent, "Symbol", _symbols[(int)symbol], Vector2.zero, color, order);
            part.transform.localScale = Vector3.one * size;
            return part;
        }

        private SpriteRenderer Add(Transform parent, string name, Sprite sprite, Vector2 localPosition, Color color, int order)
        {
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.sharedMaterial = _material;
            part.sprite = sprite;
            part.color = color;
            part.sortingOrder = order;
            return part;
        }

        // ------------------------------------------------------------- vẽ texture

        private static void Release(Sprite sprite)
        {
            if (sprite == null) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }

        /// <param name="alphaAt">Số pixel từ điểm (x, y) vào tới rìa hình: dương là trong hình, âm là ngoài.</param>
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
                    float alpha = Mathf.Clamp01(alphaAt(x + 0.5f, y + 0.5f) + 0.5f);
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
            return CornerPixels - Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float SymbolAlpha(CarSymbol symbol, float x, float y)
        {
            // Đưa gốc toạ độ về tâm hình; mọi ký hiệu nằm trong bán kính 30 pixel.
            x -= Size / 2f;
            y -= Size / 2f;
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            switch (symbol)
            {
                case CarSymbol.Square: return 24f - Mathf.Max(ax, ay);
                case CarSymbol.Diamond: return (30f - ax - ay) * 0.7f;
                case CarSymbol.Plus: return Mathf.Max(Mathf.Min(28f - ax, 10f - ay), Mathf.Min(10f - ax, 28f - ay));
                case CarSymbol.Triangle: return Mathf.Min((28f - y) * 0.5f - ax, y + 24f);
                case CarSymbol.Star:
                    // Gập 5 cánh về một cánh, rồi xét điểm nằm bên nào của cạnh nối đỉnh cánh với góc lõm.
                    float wedge = Mathf.PI * 2f / 5f;
                    float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + wedge / 2f, wedge) - wedge / 2f);
                    float radius = Mathf.Sqrt(x * x + y * y);
                    var point = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                    var tip = new Vector2(0f, 30f);
                    var edge = (new Vector2(Mathf.Sin(wedge / 2f), Mathf.Cos(wedge / 2f)) * 14f - tip).normalized;
                    return edge.y * (point.x - tip.x) - edge.x * (point.y - tip.y);
                default: return 26f - Mathf.Sqrt(x * x + y * y); // Circle
            }
        }
    }
}
