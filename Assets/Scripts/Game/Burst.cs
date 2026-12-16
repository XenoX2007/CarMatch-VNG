using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>Một chùm mảnh nhỏ bắn ra, rơi xuống, nhỏ dần rồi tự huỷ. Dùng khi ghép 3 và khi thắng màn.</summary>
    public sealed class Burst : MonoBehaviour
    {
        private const int Order = 30; // trên mọi xe

        private readonly List<(Transform piece, Vector2 velocity, float spin, Vector3 scale)> _pieces = new List<(Transform, Vector2, float, Vector3)>();
        private float _seconds;
        private float _gravity;
        private float _age;

        /// <param name="round">Mảnh là bong bóng tròn (ghép 3) hay giấy vuông (thắng màn).</param>
        /// <param name="speed">Tốc độ bắn ra nhanh nhất, ô/giây.</param>
        public static void Play(Transform parent, Vector3 position, ShapeSprites shapes, IReadOnlyList<Color> colors, int count, bool round, float speed, float seconds, float gravity)
        {
            var burst = new GameObject("Burst").AddComponent<Burst>();
            burst.transform.SetParent(parent, false);
            burst.transform.position = position;
            burst._seconds = seconds;
            burst._gravity = gravity;
            for (int i = 0; i < count; i++)
            {
                float size = Random.Range(0.1f, 0.2f);
                var piece = shapes.AddRound(burst.transform, "Piece", Vector2.zero, size, size, round ? size : 0.03f, colors[i % colors.Count], Order).transform;
                // Chia đều quanh vòng tròn rồi lệch ngẫu nhiên một chút, để chùm không bị dồn về một phía.
                float angle = (i + Random.value) / count * Mathf.PI * 2f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                burst._pieces.Add((piece, direction * (speed * Random.Range(0.4f, 1f)), Random.Range(-540f, 540f), piece.localScale));
            }
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = _age / _seconds;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            foreach (var (piece, velocity, spin, _) in _pieces)
            {
                piece.localPosition = velocity * _age + Vector2.down * (0.5f * _gravity * _age * _age);
                piece.localRotation = Quaternion.Euler(0f, 0f, spin * _age);
            }
            // Mảnh nhỏ dần ở nửa sau. Thu cả chùm sẽ kéo mảnh về tâm, nên thu từng mảnh.
            if (t > 0.5f)
                foreach (var (piece, _, _, scale) in _pieces)
                    piece.localScale = scale * ((1f - t) * 2f);
        }
    }
}
