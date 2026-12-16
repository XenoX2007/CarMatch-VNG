using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>Hình một garage: vòm tròn, cửa quay xuống và huy hiệu ghi số xe còn bên trong. Không cho biết màu xe kế tiếp.</summary>
    public sealed class GarageView : MonoBehaviour
    {
        // Nằm trên xe đang đỗ (10) để xe mới chui ra từ dưới mái, nhưng dưới xe đang chạy (20).
        private const int Order = 12;
        private const float Width = 0.94f;
        private const float Height = 0.9f;
        private const float BounceTime = 0.2f;

        private readonly List<SpriteRenderer> _lips = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _bodies = new List<SpriteRenderer>();
        private Transform _badge;
        private TextMesh _count;

        public void Init(ShapeSprites shapes, Font font)
        {
            // Vòm = khối bo tròn nhiều ở trên + khối bo ít ở dưới, cùng màu nên liền thành một hình.
            AddDome("Dome", 0f, Height, Width * 0.48f);
            AddDome("Base", -Height / 4f, Height / 2f, Width * 0.22f);
            var shine = ShapeSprites.GlossRect(Width, Height, Width * 0.48f);
            shapes.AddRound(transform, "Gloss", shine.center, shine.width, shine.height, shine.height, BubbleTheme.Gloss, Order + 2);
            shapes.AddRound(transform, "Door", new Vector2(0f, -0.33f), 0.6f, 0.2f, 0.08f, BubbleTheme.Ink, Order + 2);

            _badge = new GameObject("Badge").transform;
            _badge.SetParent(transform, false);
            _badge.localPosition = new Vector3(0f, 0.05f);
            shapes.AddRound(_badge, "Pill", Vector2.zero, 0.56f, 0.42f, 0.21f, Color.white, Order + 3);

            _count = new GameObject("Count").AddComponent<TextMesh>();
            _count.transform.SetParent(_badge, false);
            _count.font = font;
            _count.fontSize = 80; // chữ to rồi thu nhỏ cho nét
            _count.characterSize = 0.045f;
            _count.fontStyle = FontStyle.Bold;
            _count.anchor = TextAnchor.MiddleCenter;
            var textRenderer = _count.GetComponent<MeshRenderer>();
            textRenderer.sharedMaterial = font.material;
            textRenderer.sortingOrder = Order + 4;

            void AddDome(string partName, float y, float height, float radius)
            {
                var (lip, body) = shapes.AddSlab(transform, partName, new Vector2(0f, y), Width, height, radius, BubbleTheme.Garage, Order);
                _lips.Add(lip);
                _bodies.Add(body);
            }
        }

        /// <summary>Hết xe thì garage nhạt màu đi, nhưng vẫn chắn ô đó.</summary>
        /// <param name="animate">Vừa nhả một xe: huy hiệu nảy lên một cái.</param>
        public void ShowCount(int count, bool animate)
        {
            bool isEmpty = count == 0;
            var colors = isEmpty ? BubbleTheme.EmptyGarage : BubbleTheme.Garage;
            foreach (var lip in _lips) lip.color = colors.Lip;
            foreach (var body in _bodies) body.color = colors.Body;

            _count.text = count.ToString();
            // TextMesh không tự đổi màu sang linear như SpriteRenderer, nên phải đổi sẵn, nếu không chữ bị nhạt.
            _count.color = (isEmpty ? BubbleTheme.EmptyGarageText : BubbleTheme.Ink).linear;
            if (animate) StartCoroutine(Tween.Run(BounceTime, Ease.OutBack, k => _badge.localScale = Vector3.one * Mathf.LerpUnclamped(1.25f, 1f, k)));
        }
    }
}
