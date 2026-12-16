using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>Mũi tên nhún dưới một chiếc xe, chỉ cho người mới biết chạm vào đâu. Chỉ dùng ở màn 1.</summary>
    public sealed class TapHint : MonoBehaviour
    {
        private const float BobHeight = 0.22f;
        private const float BobsPerSecond = 1.4f;

        private static readonly Color ArrowColor = new Color32(255, 224, 90, 255);

        private Vector3 _base;

        public void Init(ShapeSprites shapes, Vector3 position)
        {
            _base = position;
            transform.position = position;
            shapes.AddSymbol(transform, CarSymbol.Triangle, 0.6f, ArrowColor, 15);
        }

        private void Update() =>
            transform.position = _base + Vector3.up * (BobHeight * Mathf.Abs(Mathf.Sin(Time.time * BobsPerSecond * Mathf.PI)));
    }
}
