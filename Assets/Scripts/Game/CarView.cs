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
        private const float MaxDriveTime = 0.45f;
        private const float TurnSpeed = 90f / 0.07f;
        private const float FlyTime = 0.2f;
        private const float GarageExitTime = 0.15f;
        private const float ShakeTime = 0.18f;
        private const float ShakeDistance = 0.06f;
        private const float WakeTime = 0.15f;
        private const float PopTime = 0.22f;
        private const float SlideSharpness = 16f;
        private const float BlockedBrightness = 0.62f;

        private const int RestingOrder = 10;
        private const int MovingOrder = 20;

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

        /// <summary>Đã bay tới thanh chờ.</summary>
        public bool IsParked { get; private set; }

        /// <summary>Chỗ của xe trên thanh chờ. Đổi được bất cứ lúc nào, kể cả khi xe đang bay.</summary>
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
            float brightness = canExit ? 1f : BlockedBrightness;
            foreach (var (part, color) in _parts)
                part.color = new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a);
            foreach (var light in _headlights) light.enabled = canExit;
            if (canExit && animate) React(WakeRoutine());
        }

        /// <summary>Chui từ garage ra ô trước cửa.</summary>
        public void LeaveGarage(Vector3 from)
        {
            var door = transform.position;
            transform.position = from;
            // Giữ lớp của xe đang đỗ để còn nằm dưới mái garage.
            StartMove(MoveTo(door, GarageExitTime), RestingOrder);
        }

        /// <summary>Chạy qua từng điểm ra tới đường rồi bay vào chỗ của mình trên thanh chờ.</summary>
        public void DriveOut(IReadOnlyList<Vector3> route) => StartMove(DriveOutRoutine(route), MovingOrder);

        /// <summary>Lắc nhẹ tại chỗ: xe đang bị chặn.</summary>
        public void Shake() => React(ShakeRoutine());

        /// <summary>Phồng lên rồi biến mất khi ghép đủ 3.</summary>
        public void Pop() => StartMove(PopRoutine(), MovingOrder);

        // ------------------------------------------------------------- diễn hoạt

        private void Update()
        {
            // Đã vào thanh: luôn trượt về chỗ của mình, thanh dồn hay chèn thế nào cũng tự chạy theo.
            // 1 - e^(-k*dt): tốc độ trượt như nhau dù máy chạy 30 hay 144 khung hình/giây.
            if (IsParked)
                transform.position = Vector3.Lerp(transform.position, SlotPosition, 1f - Mathf.Exp(-SlideSharpness * Time.deltaTime));
        }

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

        private IEnumerator DriveOutRoutine(IReadOnlyList<Vector3> route)
        {
            var start = transform.position; // có thể còn đang chui ra khỏi garage
            float length = 0f;
            for (int i = 0; i < route.Count; i++) length += Vector3.Distance(i == 0 ? start : route[i - 1], route[i]);
            // Lối dài thì chạy nhanh hơn, để người chơi không phải chờ.
            float speed = Mathf.Max(DriveSpeed, length / MaxDriveTime);

            foreach (var point in route)
                while (transform.position != point)
                {
                    var heading = Quaternion.LookRotation(Vector3.forward, point - transform.position);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, heading, TurnSpeed * Time.deltaTime);
                    transform.position = Vector3.MoveTowards(transform.position, point, speed * Time.deltaTime);
                    yield return null;
                }

            var fromPosition = transform.position;
            var fromRotation = transform.rotation;
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / FlyTime);
                float eased = 1f - (1f - t) * (1f - t);
                // Đọc SlotPosition mỗi khung hình: chỗ đến có thể dời khi xe khác chen vào.
                transform.position = Vector3.Lerp(fromPosition, SlotPosition, eased);
                transform.rotation = Quaternion.Slerp(fromRotation, Quaternion.identity, eased);
                yield return null;
            }
            IsParked = true;
        }

        private IEnumerator MoveTo(Vector3 goal, float time)
        {
            var from = transform.position;
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / time);
                transform.position = Vector3.Lerp(from, goal, t);
                yield return null;
            }
        }

        private IEnumerator ShakeRoutine()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / ShakeTime)
            {
                _visual.localPosition = Vector3.right * (Mathf.Sin(t * Mathf.PI * 4f) * ShakeDistance);
                yield return null;
            }
            _visual.localPosition = Vector3.zero;
        }

        private IEnumerator WakeRoutine()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / WakeTime)
            {
                _visual.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
            _visual.localScale = Vector3.one;
        }

        private IEnumerator PopRoutine()
        {
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / PopTime);
                // 0 -> 0.4: phồng tới 1.3 lần; 0.4 -> 1: co về 0.
                float scale = t < 0.4f ? Mathf.Lerp(1f, 1.3f, t / 0.4f) : Mathf.Lerp(1.3f, 0f, (t - 0.4f) / 0.6f);
                transform.localScale = Vector3.one * scale;
                yield return null;
            }
        }

        // ------------------------------------------------------------- dựng hình

        private void Draw(string colorName, ShapeSprites shapes)
        {
            var (color, symbol) = CarPalette.Get(colorName);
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
