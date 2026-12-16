using UnityEngine;
using UnityEngine.UI;

namespace CarMatch.Game
{
    /// <summary>
    /// Các viên gạch để GameHud dựng giao diện uGUI: khối bo góc, chữ, nút, bảng. Chỉ lo hình dáng, không biết gì về game.
    /// Kích thước tính bằng đơn vị canvas (xem GameHud.Arrange). Mỗi khối có anchor và pivot cùng một điểm:
    /// anchor (0, 1) nghĩa là góc trên trái của khối bám góc trên trái của khối cha, rồi dời đi position.
    /// </summary>
    public sealed class BubbleUi
    {
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 Top = new Vector2(0.5f, 1f);
        public static readonly Vector2 Bottom = new Vector2(0.5f, 0f);
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);

        private static readonly Vector2 OutlineSize = new Vector2(3f, -3f);

        private readonly ShapeSprites _shapes;
        private readonly Font _font;

        public BubbleUi(ShapeSprites shapes, Font font)
        {
            _shapes = shapes;
            _font = font;
        }

        // ------------------------------------------------------------- khối

        public static RectTransform AddNode(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var node = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            node.SetParent(parent, false);
            Place(node, anchor, position, size);
            return node;
        }

        public static void Place(RectTransform node, Vector2 anchor, Vector2 position, Vector2 size)
        {
            node.anchorMin = node.anchorMax = node.pivot = anchor;
            node.anchoredPosition = position;
            node.sizeDelta = size;
        }

        /// <summary>Một lớp màu phủ kín khối cha. Chặn chạm xuống những gì nằm dưới nó.</summary>
        public static Image AddFill(Transform parent, string name, Color color)
        {
            var node = AddNode(parent, name, Center, Vector2.zero, Vector2.zero);
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            var image = node.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public Image AddRound(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float radius, Color color)
        {
            var image = AddNode(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
            _shapes.MakeRound(image, radius);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public Image AddSprite(Transform parent, string name, Sprite sprite, Vector2 position, float size, Color color)
        {
            var image = AddNode(parent, name, Center, position, Vector2.one * size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public Image AddSymbol(Transform parent, CarSymbol symbol, float size, Color color) =>
            AddSprite(parent, "Symbol", _shapes.GetSymbol(symbol), Vector2.zero, size, color);

        public Image AddIcon(Transform parent, Icon icon, float size, Color color) =>
            AddSprite(parent, "Icon", _shapes.GetIcon(icon), Vector2.zero, size, color);

        public Sprite GetIcon(Icon icon) => _shapes.GetIcon(icon);

        /// <summary>Khối phồng: môi + thân + bóng. Phần con thêm vào "face" sẽ nằm trên thân.</summary>
        public (Image lip, RectTransform face, Image body) AddBubble(Transform parent, Vector2 size, float radius, float lipHeight, BubbleColors colors)
        {
            var lip = AddRound(parent, "Lip", Center, Vector2.down * lipHeight, size, radius, colors.Lip);
            var face = AddNode(parent, "Face", Center, Vector2.zero, size);
            var body = AddRound(face, "Body", Center, Vector2.zero, size, radius, colors.Body);
            var shine = ShapeSprites.GlossRect(size.x, size.y, radius);
            AddRound(face, "Gloss", Center, shine.center, shine.size, shine.height / 2f, BubbleTheme.Gloss);
            return (lip, face, body);
        }

        // ------------------------------------------------------------- chữ

        public Text AddText(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string content, int fontSize, Color color)
        {
            var text = AddNode(parent, name, anchor, position, size).gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            // Chữ dài hơn khung thì tự nhỏ lại, vì tên màn và gợi ý đến từ file JSON.
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = fontSize / 2;
            text.resizeTextMaxSize = fontSize;
            return text;
        }

        /// <summary>Viền quanh chữ trắng để đọc được trên nền màu.</summary>
        public static Outline AddOutline(Text text, Color color)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = OutlineSize;
            return outline;
        }

        // ------------------------------------------------------------- nút và bảng

        /// <summary>Nút có chữ.</summary>
        public BubbleButton AddButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float lipHeight, BubbleColors colors, string label, int fontSize)
        {
            var button = AddBlankButton(parent, name, anchor, position, size, lipHeight, colors);
            var text = AddText(button.Face, "Label", Center, Vector2.zero, new Vector2(size.x - size.y * 0.5f, size.y * 0.8f), label, fontSize, Color.white);
            AddOutline(text, colors.Outline);
            button.SetContent(text, null);
            return button;
        }

        /// <summary>Nút tròn có icon.</summary>
        public BubbleButton AddIconButton(Transform parent, string name, Vector2 anchor, Vector2 position, float size, float lipHeight, BubbleColors colors, Icon icon)
        {
            var button = AddBlankButton(parent, name, anchor, position, Vector2.one * size, lipHeight, colors);
            button.SetContent(null, AddIcon(button.Face, icon, size * 0.56f, Color.white));
            return button;
        }

        private BubbleButton AddBlankButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, float lipHeight, BubbleColors colors)
        {
            var root = AddNode(parent, name, anchor, position, size);
            root.gameObject.AddComponent<Image>().color = Color.clear; // trong suốt, chỉ để nhận chạm
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None; // BubbleButton tự đổi hình
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            var (lip, face, body) = AddBubble(root, size, Mathf.Min(size.x, size.y) / 2f, lipHeight, colors);
            var bubble = root.gameObject.AddComponent<BubbleButton>();
            bubble.Init(button, lip, face, body, lipHeight, colors);
            return bubble;
        }
    }
}
