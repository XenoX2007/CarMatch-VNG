using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Vẽ một ván: bãi, tường, garage, xe, đường và thanh chờ. Nhận TapResult từ GameSession rồi diễn lại,
    /// không tự tính luật. Mỗi lần vào màn hoặc chơi lại thì tạo một BoardView mới và huỷ cái cũ,
    /// nên không còn sót chuyển động nào của ván trước.
    /// Toạ độ: tâm bãi ở gốc (0,0), mỗi ô 1 đơn vị, y = 0 là hàng sát đường, đường nằm ở hàng y = -1.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const float BarGap = 0.35f;
        private const float Margin = 0.5f;

        private static readonly Color LotColor = new Color32(44, 50, 68, 255);
        private static readonly Color CellColor = new Color32(58, 66, 88, 255);
        private static readonly Color WallColor = new Color32(98, 108, 132, 255);
        private static readonly Color WallTop = new Color32(124, 135, 160, 255);
        private static readonly Color RoadColor = new Color32(34, 37, 48, 255);
        private static readonly Color RoadLine = new Color32(214, 190, 110, 255);

        private readonly Dictionary<int, CarView> _cars = new Dictionary<int, CarView>();
        private readonly Dictionary<Garage, GarageView> _garages = new Dictionary<Garage, GarageView>();
        private GridBoard _board;
        private ShapeSprites _shapes;
        private GameSounds _sounds;
        private HoldingBarView _bar;
        private TapHint _tapHint;

        /// <summary>Vùng phải nhìn thấy: bãi, đường, thanh chờ và lề.</summary>
        public Rect ContentRect { get; private set; }

        /// <summary>Thanh chờ còn chuyển động chưa xong (đợi xong mới hiện bảng thắng/thua).</summary>
        public bool IsBusy => _bar.IsBusy;

        public static BoardView Create(GameSession session, ShapeSprites shapes, GameSounds sounds)
        {
            var view = new GameObject("Board").AddComponent<BoardView>();
            view._sounds = sounds;
            view.Build(session, shapes);
            return view;
        }

        private void Build(GameSession session, ShapeSprites shapes)
        {
            _board = session.Board;
            _shapes = shapes;

            shapes.AddBox(transform, "Lot", Vector2.zero, _board.Width + 0.3f, _board.Height + 0.3f, LotColor, 0);
            for (int x = 0; x < _board.Width; x++)
                for (int y = 0; y < _board.Height; y++)
                    shapes.AddBox(transform, "Cell", CellToWorld(new Cell(x, y)), 0.94f, 0.94f, CellColor, 1);

            foreach (var cell in _board.Walls)
            {
                shapes.AddBox(transform, "Wall", CellToWorld(cell), 1f, 1f, WallColor, 2);
                shapes.AddBox(transform, "WallTop", CellToWorld(cell) + Vector3.up * 0.05f, 0.82f, 0.78f, WallTop, 3);
            }

            foreach (var garage in _board.Garages)
            {
                var view = new GameObject("Garage").AddComponent<GarageView>();
                view.transform.SetParent(transform, false);
                view.transform.localPosition = CellToWorld(garage.Cell);
                view.Init(shapes);
                view.ShowCount(garage.Count);
                _garages.Add(garage, view);
            }

            foreach (var car in _board.Cars) AddCar(car);
            RefreshCars(animate: false);
            BuildRoadAndBar(session.Bar.Capacity);
        }

        private void BuildRoadAndBar(int capacity)
        {
            float barWidth = capacity * HoldingBarView.SlotWidth;
            float width = Mathf.Max(_board.Width, barWidth) + 0.3f;
            float roadY = CellToWorld(new Cell(0, -1)).y - 0.15f;
            _shapes.AddBox(transform, "Road", new Vector2(0f, roadY), width, 0.9f, RoadColor, 0);
            for (float x = 0.5f - width / 2f; x < width / 2f - 0.3f; x += 0.8f)
                _shapes.AddBox(transform, "Line", new Vector2(x, roadY), 0.4f, 0.06f, RoadLine, 1);

            float centerY = roadY - 0.45f - BarGap - HoldingBarView.SlotHeight / 2f;
            _bar = new GameObject("HoldingBar").AddComponent<HoldingBarView>();
            _bar.transform.SetParent(transform, false);
            _bar.TrioPopped += OnTrioPopped;
            _bar.RoadY = roadY;
            _bar.transform.localPosition = new Vector3(0f, centerY);
            _shapes.AddBox(_bar.transform, "Tray", Vector2.zero, barWidth + 0.2f, HoldingBarView.SlotHeight + 0.2f, LotColor, 0);
            for (int i = 0; i < capacity; i++)
            {
                var position = new Vector2((i - (capacity - 1) / 2f) * HoldingBarView.SlotWidth, 0f);
                _bar.AddSlot(_shapes.AddBox(_bar.transform, "Slot", position, HoldingBarView.SlotWidth - 0.1f, HoldingBarView.SlotHeight, CellColor, 1));
            }

            float bottom = centerY - HoldingBarView.SlotHeight / 2f - Margin;
            ContentRect = Rect.MinMaxRect(-width / 2f - Margin, bottom, width / 2f + Margin, _board.Height / 2f + Margin);
        }

        /// <summary>Ô lưới tại một điểm; có thể nằm ngoài bãi (khi đó GameSession.Tap trả NoCar).</summary>
        public Cell WorldToCell(Vector3 world) =>
            new Cell(Mathf.FloorToInt(world.x + _board.Width / 2f), Mathf.FloorToInt(world.y + _board.Height / 2f));

        /// <summary>Xe ở ô này vừa chui ra và chưa tới chỗ: chạm đúp lỡ tay không được lấy nó khi chưa kịp thấy màu.</summary>
        public bool IsCarLeavingGarage(Cell cell)
        {
            var car = _board.GetCarAt(cell);
            return car != null && _cars[car.Id].IsAnimating; // xe còn trên bãi thì chỉ có một chuyển động này
        }

        /// <summary>Chỉ vào một xe ra được, cho tới khi người chơi lấy xe đầu tiên.</summary>
        public void ShowTapHint()
        {
            var cell = _board.GetMovableCars()[0].Cell;
            _tapHint = new GameObject("TapHint").AddComponent<TapHint>();
            _tapHint.transform.SetParent(transform, false);
            _tapHint.Init(_shapes, CellToWorld(new Cell(cell.X, -1)));
        }

        private Vector3 CellToWorld(Cell c) => new Vector3(c.X - (_board.Width - 1) / 2f, c.Y - (_board.Height - 1) / 2f);

        /// <summary>Diễn lại một lần chạm.</summary>
        /// <param name="bar">Thanh chờ của logic, sau lần chạm.</param>
        public void Play(TapResult result, HoldingBar bar)
        {
            if (result.Outcome == TapOutcome.Blocked)
            {
                _cars[result.Car.Id].Shake();
                _sounds.Blocked();
            }
            if (result.Outcome != TapOutcome.Exited) return;
            _sounds.Drive();
            if (_tapHint != null) Destroy(_tapHint.gameObject);

            // Bắt đầu từ chính ô của xe: nếu xe còn đang chui khỏi garage thì phải ra hết cửa rồi mới rẽ.
            // Lối của logic dừng ở hàng sát đường; thêm ô dưới nó là mặt đường.
            var route = new List<Vector3> { CellToWorld(result.Car.Cell) };
            var last = result.Car.Cell;
            foreach (var cell in result.Path)
            {
                route.Add(CellToWorld(cell));
                last = cell;
            }
            route.Add(CellToWorld(new Cell(last.X, -1)));
            var car = _cars[result.Car.Id];
            car.DriveOut(route, ParkSound(result, bar));

            if (result.Released != null)
            {
                var garage = _garages[result.Garage];
                garage.ShowCount(result.Garage.Count);
                AddCar(result.Released).LeaveGarage(garage.transform.position);
            }
            RefreshCars(animate: true);

            var matched = result.IsMatch ? new CarView[result.Matched.Count] : Array.Empty<CarView>();
            for (int i = 0; i < matched.Length; i++) matched[i] = _cars[result.Matched[i].Id];
            _bar.Receive(car, result.InsertIndex, matched, bar.Count);
        }

        /// <summary>Tiếng phát khi xe tới thanh chờ. Tính ngay lúc chạm, vì khi xe tới nơi thì thanh của logic có thể đã đổi.</summary>
        private Action ParkSound(TapResult result, HoldingBar bar)
        {
            if (result.IsMatch || result.EndedGame) return () => { }; // đã có tiếng ghép 3 hoặc tiếng thua
            if (bar.Count == bar.Capacity - 1) return _sounds.Warning;

            int sameColor = bar.CountOf(result.Car.Color);
            return () => _sounds.Park(sameColor);
        }

        private void OnTrioPopped(Vector3 position, Color color)
        {
            _sounds.Match();
            Burst.Play(transform, position, _shapes, new[] { color, Color.white }, 12, 3.5f, 0.4f, 4f);
        }

        /// <summary>Pháo giấy khi thắng màn, bắn từ giữa bãi.</summary>
        public void Celebrate()
        {
            var colors = new List<Color>();
            foreach (string name in new[] { "red", "blue", "green", "yellow", "purple", "orange" }) colors.Add(CarPalette.Get(name).color);
            Burst.Play(transform, Vector3.zero, _shapes, colors, 60, 9f, 1.4f, 9f);
        }

        private CarView AddCar(Car car)
        {
            var view = new GameObject().AddComponent<CarView>();
            view.transform.SetParent(transform, false);
            view.Init(car, CellToWorld(car.Cell), _shapes);
            _cars.Add(car.Id, view);
            return view;
        }

        /// <summary>Sau mỗi nước đi có thể có thêm xe ra được.</summary>
        private void RefreshCars(bool animate)
        {
            foreach (var car in _board.Cars) _cars[car.Id].SetCanExit(_board.CanExit(car), animate);
        }
    }
}
