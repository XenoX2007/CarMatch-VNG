using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Bong bóng trắng mờ trôi chậm lên phía sau bãi xe. Vị trí lưu theo tỉ lệ màn hình (0..1) chứ không theo toạ độ,
    /// vì camera phóng to thu nhỏ theo từng màn và cỡ cửa sổ: cách này thì bong bóng lúc nào cũng rải đều.
    /// </summary>
    public sealed class SkyBubbles : MonoBehaviour
    {
        private const int Count = 10;
        private const int Order = -10; // sau mọi thứ
        private const float RiseSpeed = 0.2f; // ô/giây
        private const float SwayDistance = 0.25f;
        private const float SwaySpeed = 0.6f;

        private readonly Transform[] _bubbles = new Transform[Count];
        private readonly float[] _radius = new float[Count];
        private readonly Vector2[] _place = new Vector2[Count];
        private Camera _camera;

        public void Init(ShapeSprites shapes, Camera viewCamera)
        {
            _camera = viewCamera;
            for (int i = 0; i < Count; i++)
            {
                float size = Random.Range(0.3f, 1.5f);
                var color = BubbleTheme.WithAlpha(Color.white, Random.Range(0.22f, 0.3f));
                _bubbles[i] = shapes.AddRound(transform, "Bubble", Vector2.zero, size, size, size / 2f, color, Order).transform;
                _radius[i] = size / 2f;
                // Chia màn hình thành 10 cột, mỗi bong bóng một cột, để không dồn về một phía.
                _place[i] = new Vector2((i + Random.value) / Count, Random.value);
            }
        }

        // LateUpdate: GameController chỉnh camera trong Update, bong bóng phải tính theo camera đã chỉnh.
        private void LateUpdate()
        {
            float height = _camera.orthographicSize * 2f;
            float width = height * _camera.aspect;
            Vector2 center = _camera.transform.position;
            for (int i = 0; i < Count; i++)
            {
                // Đi từ dưới mép dưới tới trên mép trên, khuất hẳn rồi mới quay lại từ dưới.
                float travel = height + _radius[i] * 2f;
                _place[i].y = Mathf.Repeat(_place[i].y + RiseSpeed * Time.deltaTime / travel, 1f);
                float sway = Mathf.Sin(Time.time * SwaySpeed + i) * SwayDistance;
                _bubbles[i].position = center + new Vector2((_place[i].x - 0.5f) * width + sway, (_place[i].y - 0.5f) * travel);
            }
        }
    }
}
