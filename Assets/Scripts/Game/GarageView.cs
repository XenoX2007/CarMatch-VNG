using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>Hình một garage: khối nhà, cửa quay xuống và số xe còn bên trong. Không cho biết màu xe kế tiếp.</summary>
    public sealed class GarageView : MonoBehaviour
    {
        // Nằm trên xe đang đỗ (10) để xe mới chui ra từ dưới mái, nhưng dưới xe đang chạy (20).
        private const int Order = 12;

        private static readonly Color WallColor = new Color32(112, 66, 46, 255);
        private static readonly Color RoofColor = new Color32(152, 94, 64, 255);
        private static readonly Color OpenDoor = new Color32(30, 32, 44, 255);
        private static readonly Color ClosedDoor = new Color32(150, 156, 172, 255);

        private SpriteRenderer _door;
        private TextMesh _count;

        public void Init(ShapeSprites shapes)
        {
            shapes.AddBox(transform, "Walls", Vector2.zero, 0.98f, 0.98f, WallColor, Order);
            shapes.AddBox(transform, "Roof", new Vector2(0f, 0.12f), 0.84f, 0.62f, RoofColor, Order + 1);
            _door = shapes.AddBox(transform, "Door", new Vector2(0f, -0.36f), 0.7f, 0.2f, OpenDoor, Order + 1);

            _count = new GameObject("Count").AddComponent<TextMesh>();
            _count.transform.SetParent(transform, false);
            _count.transform.localPosition = new Vector3(0f, 0.12f);
            _count.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _count.fontSize = 80; // chữ to rồi thu nhỏ cho nét
            _count.characterSize = 0.07f;
            _count.fontStyle = FontStyle.Bold;
            _count.anchor = TextAnchor.MiddleCenter;
            _count.color = Color.white; // TextMesh không đổi màu sang linear, nên màu khác trắng sẽ bị nhạt
            var textRenderer = _count.GetComponent<MeshRenderer>();
            textRenderer.sharedMaterial = _count.font.material;
            textRenderer.sortingOrder = Order + 2;
        }

        /// <summary>Hết xe thì cửa đóng lại, nhưng garage vẫn chắn ô đó.</summary>
        public void ShowCount(int count)
        {
            _count.text = count.ToString();
            _door.color = count > 0 ? OpenDoor : ClosedDoor;
        }
    }
}
