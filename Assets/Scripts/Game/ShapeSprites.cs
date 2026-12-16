using System;
using UnityEngine;
using UnityEngine.UI;

namespace CarMatch.Game
{
    /// <summary>Hình nhỏ trên các nút.</summary>
    public enum Icon { Menu, Restart, Sound, SoundOff, Close, Check }

    /// <summary>
    /// Các hình của game, tự vẽ bằng code nên không cần file ảnh: một hình tròn, 6 ký hiệu trên nóc xe và icon của nút.
    /// Hình tròn cắt 9 mảnh ra được mọi khối bo góc: 4 góc là 4 phần tư hình tròn, phần giữa kéo dài bao nhiêu cũng được.
    /// Bán kính góc bằng nửa cạnh thì thành viên thuốc.
    /// Không giữ trong biến static: bấm Play không nạp lại domain, texture tĩnh sẽ thành tham chiếu chết ở lần Play sau.
    /// GameController tạo một bộ và gọi Dispose khi thoát.
    /// </summary>
    public sealed class ShapeSprites : IDisposable
    {
        private const int RoundSize = 256; // đủ nét cho cả nút lớn trên màn hình điện thoại
        private const int IconSize = 64;
        private const int RoundBorder = RoundSize / 2 - 1; // chừa 2 pixel giữa để kéo dài

        /// <summary>Môi lệch xuống bao nhiêu ô so với thân.</summary>
        public const float LipDrop = 0.06f;

        private readonly Material _material;
        private readonly Sprite _round;
        private readonly Sprite[] _symbols = new Sprite[Enum.GetValues(typeof(CarSymbol)).Length];
        private readonly Sprite[] _icons = new Sprite[Enum.GetValues(typeof(Icon)).Length];

        public ShapeSprites(Material material)
        {
            _material = material;
            // RoundBorder pixel = 1 đơn vị: ở cỡ gốc, góc bo đúng 1 đơn vị (xem AddRound).
            _round = Create("Round", RoundSize, RoundBorder, Vector4.one * RoundBorder,
                (x, y) => RoundSize / 2f - 0.5f - new Vector2(x, y).magnitude);
            for (int i = 0; i < _symbols.Length; i++)
            {
                var symbol = (CarSymbol)i;
                _symbols[i] = Create(symbol.ToString(), IconSize, IconSize, Vector4.zero, (x, y) => SymbolAlpha(symbol, x, y));
            }
            for (int i = 0; i < _icons.Length; i++)
            {
                var icon = (Icon)i;
                _icons[i] = Create(icon.ToString(), IconSize, IconSize, Vector4.zero, (x, y) => IconAlpha(icon, x, y));
            }
        }

        public void Dispose()
        {
            Release(_round);
            foreach (var symbol in _symbols) Release(symbol);
            foreach (var icon in _icons) Release(icon);
        }

        // ------------------------------------------------------------- thêm hình vào scene

        /// <summary>Thêm một khối bo góc làm con của parent.</summary>
        /// <param name="radius">Bán kính góc, đơn vị ô. Lớn hơn nửa cạnh ngắn thì thành viên thuốc (hoặc hình tròn).</param>
        public SpriteRenderer AddRound(Transform parent, string name, Vector2 localPosition, float width, float height, float radius, Color color, int order)
        {
            // Góc của sprite 9 mảnh luôn rộng 1 đơn vị, nên muốn góc rộng radius thì thu cả hình lại radius lần
            // và tăng size lên bấy nhiêu để cỡ cuối cùng vẫn là width x height.
            radius = Mathf.Min(radius, Mathf.Min(width, height) / 2f);
            var part = Add(parent, name, _round, localPosition, color, order);
            part.drawMode = SpriteDrawMode.Sliced;
            part.size = new Vector2(width, height) / radius;
            part.transform.localScale = Vector3.one * radius;
            return part;
        }

        /// <summary>Khối hai lớp: môi + thân, không có bóng. Dùng cho những mảng lớn như bãi, đường, khay.</summary>
        public (SpriteRenderer lip, SpriteRenderer body) AddSlab(Transform parent, string name, Vector2 localPosition,
            float width, float height, float radius, BubbleColors colors, int order)
        {
            var lip = AddRound(parent, name + " Lip", localPosition + Vector2.down * LipDrop, width, height, radius, colors.Lip, order);
            var body = AddRound(parent, name, localPosition, width, height, radius, colors.Body, order + 1);
            return (lip, body);
        }

        /// <summary>
        /// Một khối "phồng" = môi + thân + bóng: môi là bản đậm hơn lệch xuống dưới, bóng là vệt sáng ở góc trên trái.
        /// Dùng 3 lớp vẽ liên tiếp từ order. Trả về từng phần để đổi màu sau này.
        /// </summary>
        public (SpriteRenderer lip, SpriteRenderer body, SpriteRenderer gloss) AddBubble(Transform parent, string name, Vector2 localPosition,
            float width, float height, float radius, BubbleColors colors, int order)
        {
            var (lip, body) = AddSlab(parent, name, localPosition, width, height, radius, colors, order);
            var shine = GlossRect(width, height, radius);
            var gloss = AddRound(parent, name + " Gloss", localPosition + shine.center, shine.width, shine.height, shine.height, BubbleTheme.Gloss, order + 2);
            return (lip, body, gloss);
        }

        /// <summary>Chỗ đặt vệt bóng, tính từ tâm khối. Góc càng tròn thì bóng càng ngắn và lùi vào trong, để không lòi ra ngoài mép.</summary>
        public static Rect GlossRect(float width, float height, float radius)
        {
            float length = width * 0.44f - radius * 0.2f;
            float thickness = height * 0.16f;
            return new Rect(radius * 0.5f - width / 2f, height * 0.3f - thickness / 2f, length, thickness);
        }

        public SpriteRenderer AddSymbol(Transform parent, CarSymbol symbol, float size, Color color, int order)
        {
            var part = Add(parent, "Symbol", _symbols[(int)symbol], Vector2.zero, color, order);
            part.transform.localScale = Vector3.one * size;
            return part;
        }

        // ------------------------------------------------------------- dùng cho uGUI

        /// <summary>Biến Image thành khối bo góc.</summary>
        /// <param name="radius">Bán kính góc, đơn vị canvas. Không được quá nửa cạnh ngắn.</param>
        public void MakeRound(Image image, float radius)
        {
            image.sprite = _round;
            image.type = Image.Type.Sliced;
            // Bề rộng viền trên canvas = pixel viền * 100 / (pixelsPerUnit * multiplier); giải ra multiplier để viền = radius.
            const float canvasPixelsPerUnit = 100f;
            image.pixelsPerUnitMultiplier = canvasPixelsPerUnit / radius;
        }

        public Sprite GetSymbol(CarSymbol symbol) => _symbols[(int)symbol];

        public Sprite GetIcon(Icon icon) => _icons[(int)icon];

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

        /// <param name="alphaAt">Số pixel từ điểm (x, y) vào tới rìa hình: dương là trong hình, âm là ngoài. Gốc toạ độ ở tâm hình.</param>
        private static Sprite Create(string name, int size, float pixelsPerUnit, Vector4 border, Func<float, float, float> alphaAt)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear // hình to thu nhỏ nhiều lần (đèn xe) nhờ mipmap mà không bị răng cưa
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Alpha giảm dần trong 1 pixel ở rìa để cạnh không bị răng cưa.
                    float alpha = Mathf.Clamp01(alphaAt(x + 0.5f - size / 2f, y + 0.5f - size / 2f) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        }

        private static float SymbolAlpha(CarSymbol symbol, float x, float y)
        {
            // Mọi ký hiệu nằm trong bán kính 30 pixel.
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

        private static float IconAlpha(Icon icon, float x, float y)
        {
            var p = new Vector2(x, y);
            switch (icon)
            {
                case Icon.Menu: return Mathf.Max(Line(p, -20, 16, 20, 16), Line(p, -20, 0, 20, 0), Line(p, -20, -16, 20, -16));
                case Icon.Close: return Mathf.Max(Line(p, -16, -16, 16, 16), Line(p, -16, 16, 16, -16));
                case Icon.Check: return Mathf.Max(Line(p, -20, 0, -6, -14), Line(p, -6, -14, 20, 14));
                case Icon.Restart:
                    // Vòng tròn hở từ 5 tới 60 độ; đầu mũi tên nằm ở 60 độ và chỉ theo chiều kim đồng hồ.
                    float degrees = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
                    float ring = degrees > 5f && degrees < 60f ? -1f : 4.5f - Mathf.Abs(p.magnitude - 19f);
                    var outward = new Vector2(0.5f, 0.866f); // hướng 60 độ
                    var forward = new Vector2(0.866f, -0.5f);
                    float ahead = Vector2.Dot(p, forward);
                    float aside = Mathf.Abs(Vector2.Dot(p, outward) - 19f);
                    return Mathf.Max(ring, Mathf.Min(ahead + 1f, (12f - aside - ahead * 0.75f) * 0.8f));
                default: // Sound, SoundOff: thân loa, rồi sóng âm hoặc dấu gạch
                    float speaker = Mathf.Max(
                        Mathf.Min(-14f - x, x + 26f, 9f - Mathf.Abs(y)),
                        Mathf.Min(-x, x + 18f, (x + 30f) * 0.75f - Mathf.Abs(y)));
                    if (icon == Icon.SoundOff) return Mathf.Max(speaker, Line(p, 10, -8, 26, 8), Line(p, 10, 8, 26, -8));
                    if (x < 6f || Mathf.Abs(y) > x * 1.1f) return speaker;
                    return Mathf.Max(speaker, 3f - Mathf.Abs(p.magnitude - 14f), 3f - Mathf.Abs(p.magnitude - 25f));
            }
        }

        private const float Stroke = 5f; // nửa bề dày nét của icon

        /// <summary>Một nét thẳng đầu tròn từ (ax, ay) tới (bx, by).</summary>
        private static float Line(Vector2 p, float ax, float ay, float bx, float by)
        {
            var a = new Vector2(ax, ay);
            var along = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / along.sqrMagnitude);
            return Stroke - (p - a - along * t).magnitude;
        }
    }
}
