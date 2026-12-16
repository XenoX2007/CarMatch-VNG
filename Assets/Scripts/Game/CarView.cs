using System;
using System.Collections;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarMatch.Game
{
    /// <summary>
    /// Hình một chiếc xe và các chuyển động của nó. Không biết luật chơi: chỉ làm theo lệnh của BoardView.
    /// Xe được vẽ hướng lên (+Y); trên bãi thì xoay mũi xuống, về phía đường.
    /// </summary>
    public sealed class CarView : MonoBehaviour
    {
        // Số chỉnh cảm giác điều khiển. Đơn vị: ô, giây, độ.
        private const float DriveSpeed = 16f;
        private const float MinDriveTime = 0.14f;
        private const float MaxDriveTime = 0.45f;
        private const float TurnSpeed = 90f / 0.07f;
        private const float FlyTime = 0.2f;
        private const float GarageExitTime = 0.2f;
        private const float ShakeTime = 0.18f;
        private const float ShakeDistance = 0.12f;
        private const float WakeTime = 0.15f;
        private const float SquashTime = 0.16f;
        private const float LiftTime = 0.08f;
        private const float LiftHeight = 0.3f;
        private const float GatherTime = 0.14f;
        private const float PopTime = 0.08f;
        private const float SlideSharpness = 16f;
        private const float BlockedFade = 0.5f;

        private const int RestingOrder = 10;
        private const int MovingOrder = 20;

        private static readonly Color BlockedTint = new Color32(88, 96, 118, 255);
        private static readonly Quaternion FacingRoad = Quaternion.Euler(0f, 0f, 180f);

        private readonly List<(SpriteRenderer part, Color color)> _parts = new List<(SpriteRenderer, Color)>();
        private readonly List<SpriteRenderer> _headlights = new List<SpriteRenderer>();
        private Transform _visual; // con của gốc: rung/phồng ở đây để không đụng vị trí thật của gốc
        private Transform _symbol;
        private SortingGroup _sorting;
        private Coroutine _move;
        private Coroutine _reaction;
        private bool _canExit = true;

        /// <summary>Đang chạy ra, đang bay hoặc đang biến mất.</summary>
        public bool IsAnimating => _move != null;

        public Color BodyColor { get; private set; }

        /// <summary>Đã bay tới thanh chờ.</summary>
        public bool IsParked { get; private set; }

        /// <summary>Đã có chỗ trong khay. Chưa có thì xe ra tới đường phải đứng đợi.</summary>
        public bool HasSlot { get; set; }

        /// <summary>Chỗ của xe trên thanh chờ (hoặc chỗ đợi trên đường). Đổi được bất cứ lúc nào, kể cả khi xe đang bay.</summary>
        public Vector3 SlotPosition { get; set; }

        public void Init(Car car, Vector3 position, ShapeSprites shapes)
        {
            name = car.ToString();
            transform.SetPositionAndRotation(position, FacingRoad);

            // SortingGroup: cả chiếc xe được xếp lớp như một hình, các mảnh không xen vào xe khác.
            _sorting = gameObject.AddComponent<SortingGroup>();
            _sorting.sortingOrder = RestingOrder;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            Draw(car.Color, shapes);
        }

        // ---------------------------------------------------------------- lệnh

        /// <summary>Xe ra được thì sáng và bật đèn, xe bị chặn thì tối và tắt đèn.</summary>
        /// <param name="animate">Vừa được mở lối thì phồng nhẹ một cái để người chơi để ý.</param>
        public void SetCanExit(bool canExit, bool animate)
        {
            if (canExit == _canExit) return;
            _canExit = canExit;
            // Pha với xám thay vì nhân tối đi: nhân tối thì vàng thành ô-liu, cam thành nâu, khó nhận ra màu.
            foreach (var (part, color) in _parts)
                part.color = canExit ? color : Color.Lerp(color, BlockedTint, BlockedFade);
            foreach (var light in _headlights) light.enabled = canExit;
            if (canExit && animate) React(Tween.Run(WakeTime, Ease.Bump, k => _visual.localScale = Vector3.one * (1f + 0.08f * k)));
        }

        /// <summary>Chui từ garage ra ô trước cửa.</summary>
        public void LeaveGarage(Vector3 from)
        {
            var door = transform.position;
            transform.position = from;
            // Giữ lớp của xe đang đỗ để còn nằm dưới mái garage.
            StartMove(MoveTo(door, GarageExitTime, Ease.Out), RestingOrder);
        }

        /// <summary>Chạy qua từng điểm ra tới đường rồi bay vào chỗ của mình trên thanh chờ.</summary>
        /// <param name="onParked">Gọi đúng lúc xe tới thanh chờ.</param>
        public void DriveOut(IReadOnlyList<Vector3> route, Action onParked) => StartMove(DriveOutRoutine(route, onParked), MovingOrder);

        /// <summary>Lắc nhẹ tại chỗ: xe đang bị chặn.</summary>
        public void Shake() => React(Tween.Run(ShakeTime, Ease.Linear,
            t => _visual.localPosition = Vector3.right * (Mathf.Sin(t * Mathf.PI * 4f) * ShakeDistance)));

        /// <summary>Ghép đủ 3: nhấc lên, chụm về giữa bộ ba rồi biến mất.</summary>
        public void Pop(Vector3 center) => StartMove(PopRoutine(center), MovingOrder);

        // ------------------------------------------------------------- diễn hoạt

        private void Update()
        {
            // Đã vào thanh: luôn trượt về chỗ của mình, thanh dồn hay chèn thế nào cũng tự chạy theo.
            // 1 - e^(-k*dt): tốc độ trượt như nhau dù máy chạy 30 hay 144 khung hình/giây.
            if (IsParked && !IsAnimating) SlideToSlot();
        }

        private void SlideToSlot() =>
            transform.position = Vector3.Lerp(transform.position, SlotPosition, 1f - Mathf.Exp(-SlideSharpness * Time.deltaTime));

        // Ký hiệu luôn đứng thẳng cho dễ đọc, dù xe đang quay hướng nào.
        private void LateUpdate() => _symbol.rotation = Quaternion.identity;

        /// <summary>Chuyển động của gốc. Lệnh mới thay lệnh cũ và chạy tiếp từ đúng vị trí hiện tại nên không giật.</summary>
        private void StartMove(IEnumerator routine, int order)
        {
            if (_move != null) StopCoroutine(_move);
            _sorting.sortingOrder = order;
            _move = StartCoroutine(RunMove(routine));
        }

        private IEnumerator RunMove(IEnumerator routine)
        {
            while (routine.MoveNext()) yield return null;
            _sorting.sortingOrder = RestingOrder;
            _move = null;
        }

        /// <summary>Phản ứng tại chỗ (rung, phồng), chạy riêng với chuyển động của gốc.</summary>
        private void React(IEnumerator routine)
        {
            if (_reaction != null) StopCoroutine(_reaction);
            _visual.localPosition = Vector3.zero;
            _visual.localScale = Vector3.one;
            _reaction = StartCoroutine(routine);
        }

        private IEnumerator DriveOutRoutine(IReadOnlyList<Vector3> route, Action onParked)
        {
            var from = transform.position; // có thể còn đang chui ra khỏi garage
            float length = 0f;
            for (int i = 0; i < route.Count; i++) length += Vector3.Distance(i == 0 ? from : route[i - 1], route[i]);

            // Đổi quãng đường đã đi thành vị trí trên đường gấp khúc: from -> route[next] là đoạn đang chạy.
            int next = 0;
            float passed = 0f; // tổng chiều dài các đoạn đã chạy xong
            float seconds = Mathf.Clamp(length / DriveSpeed, MinDriveTime, MaxDriveTime);
            var drive = Tween.Run(seconds, Ease.SoftIn, k =>
            {
                float segment = Vector3.Distance(from, route[next]);
                while (next < route.Count - 1 && k * length >= passed + segment)
                {
                    passed += segment;
                    from = route[next++];
                    segment = Vector3.Distance(from, route[next]);
                }
                transform.position = Vector3.Lerp(from, route[next], (k * length - passed) / segment);
                var heading = Quaternion.LookRotation(Vector3.forward, route[next] - from);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, TurnSpeed * Time.deltaTime);
            });
            while (drive.MoveNext()) yield return null;

            while (!HasSlot)
            {
                SlideToSlot(); // xếp hàng trên đường
                yield return null;
            }

            var flyFrom = transform.position;
            var flyRotation = transform.rotation;
            var fly = Tween.Run(FlyTime, Ease.Out, k =>
            {
                // Đọc SlotPosition mỗi khung hình: chỗ đến có thể dời khi xe khác chen vào.
                transform.position = Vector3.Lerp(flyFrom, SlotPosition, k);
                transform.rotation = Quaternion.Slerp(flyRotation, Quaternion.identity, k);
            });
            while (fly.MoveNext()) yield return null;

            IsParked = true;
            React(Tween.Run(SquashTime, Ease.Bump, k => _visual.localScale = new Vector3(1f + 0.14f * k, 1f - 0.14f * k, 1f)));
            onParked();
        }

        private IEnumerator PopRoutine(Vector3 center)
        {
            // Nhấc lên êm, rồi bị hút nhanh dần vào giữa, rồi co lại.
            var lift = MoveTo(SlotPosition + Vector3.up * LiftHeight, LiftTime, Ease.Out);
            while (lift.MoveNext()) yield return null;
            var gather = MoveTo(center + Vector3.up * LiftHeight, GatherTime, Ease.In);
            while (gather.MoveNext()) yield return null;
            var shrink = Tween.Run(PopTime, Ease.In, k => transform.localScale = Vector3.one * (1f - k));
            while (shrink.MoveNext()) yield return null;
        }

        private IEnumerator MoveTo(Vector3 goal, float seconds, Func<float, float> ease)
        {
            var from = transform.position;
            return Tween.Run(seconds, ease, k => transform.position = Vector3.Lerp(from, goal, k));
        }

        // ------------------------------------------------------------- dựng hình

        private void Draw(string colorName, ShapeSprites shapes)
        {
            var (color, symbol) = CarPalette.Get(colorName);
            BodyColor = color;
            var dark = new Color32(30, 35, 48, 255);

            foreach (float x in new[] { -0.36f, 0.36f })
                foreach (float y in new[] { -0.24f, 0.24f })
                    Box("Wheel", x, y, 0.12f, 0.22f, dark, 0);
            Box("Edge", 0f, 0f, 0.74f, 0.9f, Color.Lerp(color, Color.black, 0.28f), 1);
            Box("Body", 0f, 0.02f, 0.66f, 0.8f, color, 2);
            Box("Windshield", 0f, 0.26f, 0.5f, 0.13f, dark, 3);
            Box("RearWindow", 0f, -0.34f, 0.44f, 0.08f, dark, 3);
            foreach (float x in new[] { -0.22f, 0.22f })
                _headlights.Add(shapes.AddBox(_visual, "Headlight", new Vector2(x, 0.41f), 0.17f, 0.09f, new Color32(255, 250, 200, 255), 3));

            // Nền sáng thì ký hiệu tối và ngược lại, để luôn đọc được.
            var mark = color.grayscale > 0.6f ? (Color)dark : Color.white;
            var symbolPart = shapes.AddSymbol(_visual, symbol, 0.36f, mark, 4);
            symbolPart.transform.localPosition = new Vector3(0f, -0.05f);
            _symbol = symbolPart.transform;
            _parts.Add((symbolPart, mark));

            void Box(string partName, float x, float y, float width, float height, Color c, int order) =>
                _parts.Add((shapes.AddBox(_visual, partName, new Vector2(x, y), width, height, c, order), c));
        }
    }
}
