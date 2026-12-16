using System;
using System.Collections;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarMatch.Game
{
    /// <summary>
    /// Hình một chiếc xe và các chuyển động của nó. Không biết luật chơi: chỉ làm theo lệnh của BoardView.
    /// Xe được vẽ hướng lên (+Y) rồi xoay cả gốc theo hướng mũi xe.
    /// </summary>
    public sealed class CarView : MonoBehaviour
    {
        // Số chỉnh cảm giác điều khiển. Đơn vị: ô và giây.
        private const float StartSpeed = 5f;
        private const float Acceleration = 45f;
        private const float MaxSpeed = 24f;
        private const float FlyTime = 0.26f;
        private const float BumpOverlap = 0.18f;
        private const float BumpReturnTime = 0.2f;
        private const float ShakeTime = 0.22f;
        private const float PopTime = 0.22f;
        private const float SlideSharpness = 16f;

        private const int RestingOrder = 10;
        private const int MovingOrder = 20;

        private Transform _visual; // con của gốc: rung/phồng ở đây để không đụng vị trí thật của gốc
        private SortingGroup _sorting;
        private Vector3 _home;
        private Vector3 _forward;
        private Coroutine _move;
        private Coroutine _shake;

        public Car Car { get; private set; }

        /// <summary>Đang chạy ra, đang bay, đang húc hoặc đang biến mất.</summary>
        public bool IsAnimating => _move != null;

        /// <summary>Đã bay tới thanh chờ.</summary>
        public bool IsParked { get; private set; }

        /// <summary>Chỗ của xe trên thanh chờ. Đổi được bất cứ lúc nào, kể cả khi xe đang bay.</summary>
        public Vector3 SlotPosition { get; set; }
        public float SlotScale { get; set; } = 1f;

        public void Init(Car car, Vector3 position, ShapeSprites shapes, Material material)
        {
            Car = car;
            name = car.ToString();
            _home = position;
            var step = car.Direction.ToOffset();
            _forward = new Vector3(step.X, step.Y);
            float angle = Mathf.Atan2(step.Y, step.X) * Mathf.Rad2Deg - 90f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));

            // SortingGroup: cả chiếc xe được xếp lớp như một hình, các mảnh không xen vào xe khác.
            _sorting = gameObject.AddComponent<SortingGroup>();
            _sorting.sortingOrder = RestingOrder;
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);

            Draw(shapes, material);
        }

        // ---------------------------------------------------------------- lệnh

        /// <summary>Chạy thẳng ra khỏi bãi rồi bay vào chỗ của mình trên thanh chờ.</summary>
        public void DriveOut(int freeCells)
        {
            // Thêm 1 ô: xe nhô hẳn mũi ra ngoài rồi mới bay, không bay lên từ giữa bãi.
            StartMove(DriveOutRoutine(_home + _forward * (freeCells + 1f)));
        }

        /// <summary>Chạy tới vật chặn, gọi onHit đúng lúc chạm, rồi lùi về chỗ cũ.</summary>
        public void Bump(int freeCells, Action onHit)
        {
            StartMove(BumpRoutine(_home + _forward * (freeCells + BumpOverlap), onHit));
        }

        /// <summary>Rung nhẹ tại chỗ khi bị xe khác húc.</summary>
        public void Shake(Vector3 direction)
        {
            if (_shake != null) StopCoroutine(_shake);
            _shake = StartCoroutine(ShakeRoutine(transform.InverseTransformDirection(direction)));
        }

        /// <summary>Phồng lên rồi biến mất khi ghép đủ 3.</summary>
        public void Pop() => StartMove(PopRoutine());

        // ------------------------------------------------------------- diễn hoạt

        private void Update()
        {
            // Đã vào thanh: luôn trượt về chỗ của mình, thanh dồn hay chèn thế nào cũng tự chạy theo.
            // 1 - e^(-k*dt): tốc độ trượt như nhau dù máy chạy 30 hay 144 khung hình/giây.
            if (IsParked)
                transform.position = Vector3.Lerp(transform.position, SlotPosition, 1f - Mathf.Exp(-SlideSharpness * Time.deltaTime));
        }

        private void StartMove(IEnumerator routine)
        {
            // Chạm lại giữa lúc đang lùi: bỏ chuyển động cũ, chạy tiếp từ đúng vị trí hiện tại nên không giật.
            if (_move != null) StopCoroutine(_move);
            _move = StartCoroutine(RunMove(routine));
        }

        private IEnumerator RunMove(IEnumerator routine)
        {
            _sorting.sortingOrder = MovingOrder;
            while (routine.MoveNext()) yield return null;
            _sorting.sortingOrder = RestingOrder;
            _move = null;
        }

        private IEnumerator DriveOutRoutine(Vector3 exitPoint)
        {
            var drive = DriveTo(exitPoint);
            while (drive.MoveNext()) yield return null;

            var fromPosition = transform.position;
            var fromRotation = transform.rotation;
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / FlyTime);
                float eased = 1f - (1f - t) * (1f - t);
                // Đọc SlotPosition mỗi khung hình: chỗ đến có thể dời khi xe khác chen vào.
                transform.position = Vector3.Lerp(fromPosition, SlotPosition, eased);
                transform.rotation = Quaternion.Slerp(fromRotation, Quaternion.identity, eased);
                transform.localScale = Vector3.one * Mathf.Lerp(1f, SlotScale, eased);
                yield return null;
            }
            IsParked = true;
        }

        private IEnumerator BumpRoutine(Vector3 hitPoint, Action onHit)
        {
            var drive = DriveTo(hitPoint);
            while (drive.MoveNext()) yield return null;
            onHit?.Invoke();

            var from = transform.position;
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / BumpReturnTime);
                transform.position = Vector3.Lerp(from, _home, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }

        private IEnumerator DriveTo(Vector3 goal)
        {
            float speed = StartSpeed;
            while (transform.position != goal)
            {
                transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
                speed = Mathf.Min(MaxSpeed, speed + Acceleration * Time.deltaTime);
                yield return null;
            }
        }

        private IEnumerator ShakeRoutine(Vector3 localDirection)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / ShakeTime)
            {
                _visual.localPosition = localDirection * (Mathf.Sin(t * Mathf.PI * 4f) * (1f - t) * 0.09f);
                yield return null;
            }
            _visual.localPosition = Vector3.zero;
            _shake = null;
        }

        private IEnumerator PopRoutine()
        {
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / PopTime);
                // 0 -> 0.4: phồng tới 1.3 lần; 0.4 -> 1: co về 0.
                float scale = t < 0.4f ? Mathf.Lerp(1f, 1.3f, t / 0.4f) : Mathf.Lerp(1.3f, 0f, (t - 0.4f) / 0.6f);
                _visual.localScale = Vector3.one * scale;
                yield return null;
            }
        }

        // ------------------------------------------------------------- dựng hình

        private void Draw(ShapeSprites shapes, Material material)
        {
            var color = CarPalette.Get(Car.Color);
            var dark = new Color(0.12f, 0.14f, 0.19f);
            var lamp = new Color(1f, 0.97f, 0.8f);
            float front = Car.Length / 2f - 0.08f; // mũi xe; đuôi xe ở -front

            foreach (float x in new[] { -0.38f, 0.38f })
                foreach (float y in new[] { front - 0.4f, -front + 0.4f })
                    Box("Wheel", x, y, 0.14f, 0.34f, dark, 0);
            Box("Edge", 0f, 0f, 0.8f, front * 2f, Color.Lerp(color, Color.black, 0.28f), 1);
            Box("Body", 0f, 0.03f, 0.7f, front * 2f - 0.12f, color, 2);
            foreach (float x in new[] { -0.22f, 0.22f })
                Box("Headlight", x, front - 0.11f, 0.16f, 0.1f, lamp, 3);
            Box("Windshield", 0f, front - 0.42f, 0.56f, 0.28f, dark, 3);
            if (Car.Length > 1)
                Box("RearWindow", 0f, -front + 0.26f, 0.5f, 0.2f, dark, 3);

            var arrowColor = color.grayscale > 0.8f ? dark : Color.white; // xe trắng thì mũi tên phải tối
            var arrow = Part("Arrow", shapes.Triangle, 0f, Car.Length > 1 ? -0.1f : -0.14f, arrowColor, 4);
            arrow.transform.localScale = Vector3.one * (Car.Length > 1 ? 0.5f : 0.36f);

            // Ô 9 mảnh không nhỏ hơn 2 góc bo được, nên mảnh nhỏ thì vẽ ở cỡ gấp 4 rồi thu lại.
            void Box(string partName, float x, float y, float width, float height, Color c, int order)
            {
                float shrink = Mathf.Min(width, height) < 0.4f ? 0.25f : 1f;
                var part = Part(partName, shapes.RoundedBox, x, y, c, order);
                part.drawMode = SpriteDrawMode.Sliced;
                part.size = new Vector2(width, height) / shrink;
                part.transform.localScale = Vector3.one * shrink;
            }

            SpriteRenderer Part(string partName, Sprite sprite, float x, float y, Color c, int order)
            {
                var part = new GameObject(partName).AddComponent<SpriteRenderer>();
                part.transform.SetParent(_visual, false);
                part.transform.localPosition = new Vector3(x, y);
                part.sharedMaterial = material;
                part.sprite = sprite;
                part.color = c;
                part.sortingOrder = order;
                return part;
            }
        }
    }
}
