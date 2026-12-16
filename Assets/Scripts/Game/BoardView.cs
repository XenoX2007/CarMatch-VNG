using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Vẽ một ván: nền, vật cản, xe và thanh chờ. Nhận TapResult từ GameSession rồi diễn lại,
    /// không tự tính luật. Mỗi lần vào màn hoặc chơi lại thì tạo một BoardView mới và huỷ cái cũ,
    /// nên không còn sót chuyển động nào của ván trước.
    /// Toạ độ: tâm bãi ở gốc (0,0), mỗi ô 1 đơn vị, y = 0 là hàng dưới cùng.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const float BarGap = 0.5f;
        private const float Margin = 0.5f;

        private static readonly Color LotColor = new Color32(44, 50, 68, 255);
        private static readonly Color CellColor = new Color32(58, 66, 88, 255);
        private static readonly Color ObstacleColor = new Color32(132, 140, 160, 255);
        private static readonly Color ObstacleMark = new Color32(78, 85, 104, 255);

        private readonly Dictionary<int, CarView> _cars = new Dictionary<int, CarView>();
        private ShapeSprites _shapes;
        private Material _material;
        private HoldingBarView _bar;
        private int _width;
        private int _height;

        /// <summary>Vùng phải nhìn thấy: bãi, thanh chờ và lề.</summary>
        public Rect ContentRect { get; private set; }

        /// <summary>Thanh chờ còn chuyển động chưa xong (đợi xong mới hiện bảng thắng/thua).</summary>
        public bool IsBusy => _bar.IsBusy;

        public static BoardView Create(GameSession session, ShapeSprites shapes, Material material)
        {
            var view = new GameObject("Board").AddComponent<BoardView>();
            view.Build(session, shapes, material);
            return view;
        }

        private void Build(GameSession session, ShapeSprites shapes, Material material)
        {
            _shapes = shapes;
            _material = material;
            var board = session.Board;
            _width = board.Width;
            _height = board.Height;

            Box("Lot", transform, Vector3.zero, _width + 0.3f, _height + 0.3f, LotColor, 0);
            for (int x = 0; x < _width; x++)
                for (int y = 0; y < _height; y++)
                    Box("Cell", transform, CellToWorld(new Cell(x, y)), 0.94f, 0.94f, CellColor, 1);

            foreach (var cell in board.Obstacles)
            {
                // Khối bê tông có dấu X.
                var position = CellToWorld(cell);
                Box("Obstacle", transform, position, 0.86f, 0.86f, ObstacleColor, 2);
                foreach (float angle in new[] { 45f, -45f })
                {
                    var mark = Box("Mark", transform, position, 1.6f, 0.4f, ObstacleMark, 3).transform;
                    mark.localRotation = Quaternion.Euler(0f, 0f, angle);
                    mark.localScale = Vector3.one * 0.4f;
                }
            }

            foreach (var car in board.Cars)
            {
                var view = new GameObject().AddComponent<CarView>();
                view.transform.SetParent(transform, false);
                view.Init(car, (CellToWorld(car.Origin) + CellToWorld(car.Head)) / 2f, shapes, material);
                _cars.Add(car.Id, view);
            }

            BuildBar(session.Bar.Capacity);
        }

        private void BuildBar(int capacity)
        {
            float centerY = -_height / 2f - BarGap - HoldingBarView.SlotHeight / 2f;
            float barWidth = capacity * HoldingBarView.SlotWidth;

            _bar = new GameObject("HoldingBar").AddComponent<HoldingBarView>();
            _bar.transform.SetParent(transform, false);
            _bar.transform.localPosition = new Vector3(0f, centerY);
            Box("Tray", _bar.transform, _bar.transform.position, barWidth + 0.2f, HoldingBarView.SlotHeight + 0.3f, LotColor, 0);
            for (int i = 0; i < capacity; i++)
            {
                var position = new Vector3((i - (capacity - 1) / 2f) * HoldingBarView.SlotWidth, centerY);
                _bar.AddSlot(Box("Slot", _bar.transform, position, HoldingBarView.SlotWidth - 0.1f, HoldingBarView.SlotHeight, CellColor, 1));
            }

            float halfWidth = Mathf.Max(_width, barWidth) / 2f + Margin;
            float bottom = centerY - HoldingBarView.SlotHeight / 2f - Margin;
            ContentRect = Rect.MinMaxRect(-halfWidth, bottom, halfWidth, _height / 2f + Margin);
        }

        /// <summary>Ô lưới tại một điểm; có thể nằm ngoài bãi (khi đó GridBoard.GetCarAt trả null).</summary>
        public Cell WorldToCell(Vector3 world) =>
            new Cell(Mathf.FloorToInt(world.x + _width / 2f), Mathf.FloorToInt(world.y + _height / 2f));

        private Vector3 CellToWorld(Cell c) => new Vector3(c.X - (_width - 1) / 2f, c.Y - (_height - 1) / 2f);

        /// <summary>Diễn lại một lần chạm.</summary>
        /// <param name="barCount">Số xe trên thanh chờ (của logic) sau lần chạm.</param>
        public void Play(TapResult result, int barCount)
        {
            if (result.Outcome == TapOutcome.Exited)
            {
                var car = _cars[result.Car.Id];
                var matched = result.IsMatch ? new CarView[result.Matched.Count] : Array.Empty<CarView>();
                for (int i = 0; i < matched.Length; i++) matched[i] = _cars[result.Matched[i].Id];

                car.DriveOut(result.Path.Count);
                _bar.Receive(car, result.InsertIndex, matched, barCount);
            }
            else if (result.Outcome == TapOutcome.Blocked)
            {
                var blocker = result.BlockingCar != null ? _cars[result.BlockingCar.Id] : null;
                var step = result.Car.Direction.ToOffset();
                _cars[result.Car.Id].Bump(result.Path.Count, () =>
                {
                    // Trong lúc xe lao tới, xe chặn có thể đã được chạm và chạy đi, thậm chí đã ghép và bị huỷ.
                    if (blocker != null && !blocker.IsAnimating && !blocker.IsParked)
                        blocker.Shake(new Vector3(step.X, step.Y));
                });
            }
        }

        private SpriteRenderer Box(string partName, Transform parent, Vector3 position, float width, float height, Color color, int order)
        {
            var part = new GameObject(partName).AddComponent<SpriteRenderer>();
            part.transform.SetParent(parent, false);
            part.transform.position = position;
            part.sharedMaterial = _material;
            part.sprite = _shapes.RoundedBox;
            part.drawMode = SpriteDrawMode.Sliced;
            part.size = new Vector2(width, height);
            part.color = color;
            part.sortingOrder = order;
            return part;
        }
    }
}
