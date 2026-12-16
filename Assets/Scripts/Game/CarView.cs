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
        private const float LiftScale = 1.2f;
        private const float TrayScale = 0.8f;
        private const float BlockedFade = 0.45f;
        private const float BlinkTime = 0.8f;

        private const int RestingOrder = 10;
        private const int MovingOrder = 20;

        private static readonly Quaternion FacingRoad = Quaternion.Euler(0f, 0f, 180f);

        private readonly List<(SpriteRenderer part, Color color)> _parts = new List<(SpriteRenderer, Color)>();
        private readonly List<SpriteRenderer> _headlights = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _halos = new List<SpriteRenderer>();
        private Transform _visual; // con của gốc: rung/phồng ở đây để không đụng vị trí thật của gốc
        private Transform _lip;
        private Transform _upright; // ký hiệu và vệt bóng: luôn đứng thẳng dù xe quay hướng nào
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

        /// <summary>Xe ra được thì rõ màu và bật đèn, xe bị chặn thì nhạt đi và tắt đèn.</summary>
        /// <param name="animate">Vừa được mở lối thì phồng nhẹ một cái để người chơi để ý.</param>
        public void SetCanExit(bool canExit, bool animate)
        {
            if (canExit == _canExit) return;
            _canExit = canExit;
            // Pha về màu ô trống: xe như chìm vào nền, mà vẫn nhận ra màu của nó.
            foreach (var (part, color) in _parts)
                part.color = canExit ? color : BubbleTheme.WithAlpha(Color.Lerp(color, BubbleTheme.Cell, BlockedFade), color.a);
            foreach (var light in _headlights) light.color = canExit ? BubbleTheme.LightOn : BubbleTheme.LightOff;
            foreach (var halo in _halos) halo.enabled = canExit;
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

            // Quầng đèn sáng tối đều đều, mọi xe cùng nhịp vì cùng dùng Time.time.
            if (!_canExit) return;
            float glow = Mathf.Lerp(0.35f, 0.6f, 0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f / BlinkTime));
            foreach (var halo in _halos) halo.color = BubbleTheme.WithAlpha(BubbleTheme.LightOn, glow);
        }

        private void SlideToSlot() =>
            transform.position = Vector3.Lerp(transform.position, SlotPosition, 1f - Mathf.Exp(-SlideSharpness * Time.deltaTime));

        // Xe quay nhưng ánh sáng thì không: môi luôn ở phía dưới màn hình, bóng luôn ở góc trên trái, ký hiệu luôn đứng thẳng.
        private void LateUpdate()
        {
            _lip.localPosition = _visual.InverseTransformDirection(Vector3.down) * ShapeSprites.LipDrop;
            _upright.rotation = Quaternion.identity;
        }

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
                transform.localScale = Vector3.one * Mathf.Lerp(1f, TrayScale, k);
            });
            while (fly.MoveNext()) yield return null;

            IsParked = true;
            foreach (var halo in _halos) halo.enabled = false;
            React(Tween.Run(SquashTime, Ease.Bump, k => _visual.localScale = new Vector3(1f + 0.14f * k, 1f - 0.14f * k, 1f)));
            onParked();
        }

        private IEnumerator PopRoutine(Vector3 center)
        {
            // Nhấc lên êm và to ra, rồi bị hút nhanh dần vào giữa, rồi co lại.
            var from = transform.position;
            var lift = Tween.Run(LiftTime, Ease.Out, k =>
            {
                transform.position = Vector3.Lerp(from, SlotPosition + Vector3.up * LiftHeight, k);
                transform.localScale = Vector3.one * (TrayScale * Mathf.Lerp(1f, LiftScale, k));
            });
            while (lift.MoveNext()) yield return null;
            var gather = MoveTo(center + Vector3.up * LiftHeight, GatherTime, Ease.In);
            while (gather.MoveNext()) yield return null;
            var shrink = Tween.Run(PopTime, Ease.In, k => transform.localScale = Vector3.one * (TrayScale * LiftScale * (1f - k)));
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
            const float width = 0.86f, length = 0.8f, radius = width * 0.34f;
            var (colors, symbol) = CarPalette.Get(colorName);
            BodyColor = colors.Body;

            _upright = new GameObject("Upright").transform;
            _upright.SetParent(_visual, false);

            _lip = Keep(shapes.AddRound(_visual, "Lip", Vector2.zero, width, width, radius, colors.Lip, 0)).transform;
            Keep(shapes.AddRound(_visual, "Body", Vector2.zero, width, length, radius, colors.Body, 1));
            Keep(shapes.AddRound(_visual, "Window", new Vector2(0f, -0.26f), 0.5f, 0.1f, 0.05f, BubbleTheme.WithAlpha(BubbleTheme.Ink, 0.5f), 2));
            // Bóng mảnh hơn các khối khác và nằm sát mép, để không đè lên kính.
            Keep(shapes.AddRound(_upright, "Gloss", new Vector2(-0.08f, 0.355f), 0.36f, 0.06f, 0.03f, BubbleTheme.Gloss, 3));

            foreach (float x in new[] { -0.26f, 0.26f })
            {
                var position = new Vector2(x, 0.31f);
                _halos.Add(shapes.AddRound(_visual, "Halo", position, 0.31f, 0.31f, 0.155f, BubbleTheme.LightOn, 4));
                _headlights.Add(shapes.AddRound(_visual, "Headlight", position, 0.14f, 0.14f, 0.07f, BubbleTheme.LightOn, 5));
            }

            // Ký hiệu trắng có viền màu môi, để đọc được cả trên xe vàng.
            Keep(shapes.AddSymbol(_upright, symbol, 0.54f, colors.Lip, 6));
            Keep(shapes.AddSymbol(_upright, symbol, 0.42f, Color.white, 7));
        }

        /// <summary>Nhớ màu gốc của một mảnh, để làm nhạt rồi trả lại được.</summary>
        private SpriteRenderer Keep(SpriteRenderer part)
        {
            _parts.Add((part, part.color));
            return part;
        }
    }
}
