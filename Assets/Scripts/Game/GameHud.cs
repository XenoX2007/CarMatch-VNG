using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CarMatch.Game
{
    /// <summary>
    /// Giao diện uGUI: HUD, bảng thắng, bảng thua, bảng chọn màn và màn hình bắt đầu. Dựng hết bằng code trong Build.
    /// Chỉ hiện chữ và báo nút nào được bấm; quyết định làm gì là việc của GameController.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        // Cạnh tham chiếu của canvas: màn hình dọc luôn rộng 1080 đơn vị, màn hình ngang luôn cao 1400.
        private static readonly Vector2 ReferenceSize = new Vector2(1080f, 1400f);

        private const float Edge = 44f;
        private const float Gap = 28f;
        private const float RoundButton = 132f;
        private const float RoundLip = 16f;
        private const float BigLip = 22f;
        private const float PillWidth = 290f;
        private const float HintHeight = 56f;
        private const float RowHeight = Edge + RoundButton + RoundLip + 20f + HintHeight + 10f;
        private const float CornerWidth = Edge + RoundButton + Gap + PillWidth;

        private const float PanelWidth = 900f;
        private const float PanelRadius = 88f;
        private const float PanelLip = 28f;
        private const float RibbonHeight = 150f;
        private const float PopTime = 0.25f;

        private const int Columns = 3;
        private const float LevelCellHeight = 270f;
        private const float LevelCircle = 176f;

        [SerializeField] private Font font;
        [SerializeField] private CanvasScaler scaler;

        private BubbleUi _ui;

        /// <summary>Font chung của game, để số trên garage dùng cùng kiểu chữ.</summary>
        public Font Font => font;

        private RectTransform _hud;
        private RectTransform _pill;
        private Text _pillText;
        private Text _hintText;
        private BubbleButton _hudSound;

        private GameObject _winPanel;
        private Text _winMessage;
        private BubbleButton _winButton;

        private GameObject _losePanel;
        private Text _loseMessage;
        private Text _carsLeftText;

        private GameObject _levelPanel;
        private RectTransform _levelBox;
        private RectTransform _levelContent;
        private BubbleButton _panelSound;
        private readonly List<(BubbleButton button, GameObject ring)> _levelButtons = new List<(BubbleButton, GameObject)>();

        private GameObject _startPanel;
        private Text _statusText;

        private Vector2Int _arrangedScreen;
        private float _arrangedAspect;
        private Rect _boardArea;

        public event Action RestartClicked;
        public event Action ResultClicked;
        public event Action<int> LevelClicked;
        public event Action SoundClicked;

        /// <summary>Bất kỳ nút nào, để phát tiếng bấm.</summary>
        public event Action ButtonClicked;

        // ------------------------------------------------------------- dựng hình

        /// <summary>Gọi một lần khi mở game. Thêm sau thì nằm trên, nên thứ tự ở đây cũng là thứ tự che nhau.</summary>
        public void Build(ShapeSprites shapes)
        {
            _ui = new BubbleUi(shapes, font);
            BuildHud();
            BuildWinPanel();
            BuildLosePanel();
            BuildLevelPanel();
            BuildStartPanel();

            _statusText = _ui.AddText(transform, "Status", BubbleUi.BottomLeft, new Vector2(Edge, Edge), new Vector2(980f, 300f), "", 36, BubbleTheme.Danger.Outline);
            _statusText.alignment = TextAnchor.LowerLeft;
            _hud.gameObject.SetActive(false);
        }

        private void BuildHud()
        {
            _hud = BubbleUi.AddNode(transform, "Hud", BubbleUi.Center, Vector2.zero, Vector2.zero);
            _hud.anchorMin = Vector2.zero;
            _hud.anchorMax = Vector2.one;

            var white = BubbleTheme.SecondaryOnSky;
            var menu = _ui.AddIconButton(_hud, "Menu", BubbleUi.TopLeft, new Vector2(Edge, -Edge), RoundButton, RoundLip, white, Icon.Menu);
            var restart = _ui.AddIconButton(_hud, "Restart", BubbleUi.TopRight, new Vector2(-Edge, -Edge), RoundButton, RoundLip, white, Icon.Restart);
            _hudSound = _ui.AddIconButton(_hud, "Sound", BubbleUi.TopRight, new Vector2(-Edge - RoundButton - Gap, -Edge), RoundButton, RoundLip, white, Icon.Sound);
            OnClick(menu, ShowLevels);
            OnClick(restart, () => RestartClicked?.Invoke());
            OnClick(_hudSound, () => SoundClicked?.Invoke());

            var pillSize = new Vector2(PillWidth, 120f);
            _pill = BubbleUi.AddNode(_hud, "Level", BubbleUi.Top, Vector2.zero, pillSize);
            var (_, pillFace, _) = _ui.AddBubble(_pill, pillSize, 60f, RoundLip, white);
            _pillText = _ui.AddText(pillFace, "Text", BubbleUi.Center, Vector2.zero, new Vector2(PillWidth - 60f, 90f), "", 48, BubbleTheme.Ink);
            _hintText = _ui.AddText(_hud, "Hint", BubbleUi.Top, Vector2.zero, Vector2.zero, "", 40, BubbleTheme.Ink);
        }

        private void BuildWinPanel()
        {
            var box = AddPanel("WinPanel", 900f, BubbleTheme.Primary, "Level Complete!", out _winPanel);
            var badge = BubbleUi.AddNode(box, "Badge", BubbleUi.Top, new Vector2(0f, -120f), Vector2.one * 200f);
            var yellow = new BubbleColors(BubbleTheme.Hex(0xFFD23F), BubbleTheme.Hex(0xE0A61A));
            var (_, badgeFace, _) = _ui.AddBubble(badge, Vector2.one * 200f, 100f, RoundLip, yellow);
            _ui.AddIcon(badgeFace, Icon.Check, 130f, Color.white);

            _winMessage = _ui.AddText(box, "Message", BubbleUi.Top, new Vector2(0f, -368f), new Vector2(780f, 70f), "", 48, BubbleTheme.Ink);
            _winButton = AddMainButton(box, BubbleTheme.Primary, "Next Level");
            AddLevelsButton(box);
        }

        private void BuildLosePanel()
        {
            var box = AddPanel("LosePanel", 900f, BubbleTheme.Danger, "Game Over", out _losePanel);
            _loseMessage = _ui.AddText(box, "Message", BubbleUi.Top, new Vector2(0f, -112f), new Vector2(780f, 70f), "", 48, BubbleTheme.Ink);

            var counter = _ui.AddRound(box, "CarsLeft", BubbleUi.Top, new Vector2(0f, -206f), new Vector2(360f, 220f), 60f, BubbleTheme.Slot);
            _carsLeftText = _ui.AddText(counter.transform, "Count", BubbleUi.Top, new Vector2(0f, -20f), new Vector2(320f, 120f), "", 100, BubbleTheme.Danger.Body);
            _ui.AddText(counter.transform, "Caption", BubbleUi.Bottom, new Vector2(0f, 22f), new Vector2(320f, 56f), "Cars left", 40, BubbleTheme.InkSoft);

            AddMainButton(box, BubbleTheme.Accent, "Try Again");
            AddLevelsButton(box);
        }

        private void BuildLevelPanel()
        {
            _levelBox = AddPanel("LevelPanel", 900f, BubbleTheme.Info, "Levels", out _levelPanel);

            // Danh sách cuộn được: nhiều màn quá thì phần dư nằm trong khung cuộn, bảng không dài quá màn hình.
            var view = BubbleUi.AddNode(_levelBox, "Scroll", BubbleUi.Center, Vector2.zero, Vector2.zero);
            view.anchorMin = Vector2.zero;
            view.anchorMax = Vector2.one;
            view.offsetMin = new Vector2(48f, 236f); // chừa nút Sound
            view.offsetMax = new Vector2(-48f, -RibbonHeight / 2f - 20f);
            view.gameObject.AddComponent<Image>().color = Color.clear; // để kéo được cả ở chỗ trống
            view.gameObject.AddComponent<RectMask2D>();
            _levelContent = BubbleUi.AddNode(view, "Content", BubbleUi.Top, Vector2.zero, new Vector2(PanelWidth - 96f, 0f));
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = _levelContent;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            _panelSound = _ui.AddButton(_levelBox, "Sound", BubbleUi.Bottom, new Vector2(0f, 66f), new Vector2(600f, 144f), RoundLip, BubbleTheme.SecondaryOnPanel, "", 48);
            OnClick(_panelSound, () => SoundClicked?.Invoke());
            var close = _ui.AddIconButton(_levelBox, "Close", BubbleUi.TopRight, new Vector2(12f, 40f), 120f, RoundLip, BubbleTheme.Danger, Icon.Close);
            OnClick(close, () => _levelPanel.SetActive(false));
        }

        private void BuildStartPanel()
        {
            var sky = BubbleUi.AddFill(transform, "StartPanel", BubbleTheme.Sky);
            _startPanel = sky.gameObject;

            // Bong bóng đứng yên; bong bóng trôi nằm ở lớp dưới, bị màn này che mất.
            foreach (var (x, y, size) in new[] { (-430f, 420f, 190f), (400f, 520f, 120f), (470f, 160f, 230f), (-470f, 20f, 90f), (-300f, 640f, 80f), (760f, 380f, 150f), (-820f, 260f, 240f) })
                _ui.AddRound(sky.transform, "Bubble", BubbleUi.Center, new Vector2(x, y), Vector2.one * size, size / 2f, BubbleTheme.WithAlpha(Color.white, 0.26f));

            // Hai quả đồi là hai hình tròn lớn, chỉ nhô phần trên lên khỏi mép dưới màn hình.
            _ui.AddRound(sky.transform, "Hill", BubbleUi.Bottom, new Vector2(-700f, -1500f), Vector2.one * 1900f, 950f, BubbleTheme.Hill);
            _ui.AddRound(sky.transform, "Hill", BubbleUi.Bottom, new Vector2(650f, -1640f), Vector2.one * 1900f, 950f, BubbleTheme.Hill);

            string gameName = Application.productName.Replace(' ', '\n');
            var title = _ui.AddText(sky.transform, "Title", BubbleUi.Center, new Vector2(0f, 290f), new Vector2(1000f, 320f), gameName, 140, Color.white);
            BubbleUi.AddOutline(title, BubbleTheme.Ink).effectDistance = new Vector2(4f, -4f);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = BubbleTheme.WithAlpha(BubbleTheme.Ink, 0.25f);
            shadow.effectDistance = new Vector2(0f, -8f);

            string[] cars = { "red", "blue", "yellow" };
            for (int i = 0; i < cars.Length; i++) AddCarPicture(sky.transform, cars[i], new Vector2((i - 1) * 190f, 10f));

            // Cả màn hình là một nút; nút xanh chỉ để người chơi biết phải chạm.
            var anywhere = _startPanel.AddComponent<Button>();
            anywhere.transition = Selectable.Transition.None;
            anywhere.onClick.AddListener(StartPlaying);
            var startButton = _ui.AddButton(sky.transform, "Start", BubbleUi.Center, new Vector2(0f, -220f), new Vector2(620f, 176f), BigLip, BubbleTheme.Primary, "Tap to Start", 56);
            startButton.Clicked += StartPlaying;
            _ui.AddText(sky.transform, "HowTo", BubbleUi.Center, new Vector2(0f, -390f), new Vector2(1000f, 60f), "Match 3 cars of one color. Don't fill the bar!", 40, BubbleTheme.Ink);
            _startPanel.SetActive(false);
        }

        private void StartPlaying()
        {
            _startPanel.SetActive(false);
            ButtonClicked?.Invoke();
        }

        private void AddCarPicture(Transform parent, string colorName, Vector2 position)
        {
            const float size = 150f;
            var (colors, symbol) = CarPalette.Get(colorName);
            var car = BubbleUi.AddNode(parent, "Car", BubbleUi.Center, position, Vector2.one * size);
            var (_, face, _) = _ui.AddBubble(car, Vector2.one * size, size * 0.34f, 12f, colors);
            foreach (float x in new[] { -46f, 46f })
            {
                _ui.AddRound(face, "Halo", BubbleUi.Center, new Vector2(x, -50f), Vector2.one * 52f, 26f, BubbleTheme.WithAlpha(BubbleTheme.LightOn, 0.5f));
                _ui.AddRound(face, "Headlight", BubbleUi.Center, new Vector2(x, -50f), Vector2.one * 24f, 12f, BubbleTheme.LightOn);
            }
            _ui.AddSymbol(face, symbol, 94f, colors.Lip); // viền, giống CarView
            _ui.AddSymbol(face, symbol, 74f, Color.white);
        }

        // ------------------------------------------------------------- phần chung của các bảng

        /// <summary>Nền tối + bảng trắng + dải tiêu đề đè lên mép trên. Trả về bảng trắng để thêm nội dung.</summary>
        private RectTransform AddPanel(string panelName, float height, BubbleColors ribbonColors, string title, out GameObject panel)
        {
            var overlay = BubbleUi.AddFill(transform, panelName, BubbleTheme.Overlay);
            panel = overlay.gameObject;
            panel.SetActive(false);

            // Dải tiêu đề nhô lên nửa chiều cao của nó, nên hạ bảng xuống một phần tư để cả khối nằm giữa màn hình.
            var size = new Vector2(PanelWidth, height);
            var box = BubbleUi.AddNode(overlay.transform, "Box", BubbleUi.Center, Vector2.down * (RibbonHeight / 4f), size);
            foreach (var (name, offset, color) in new[] { ("Lip", PanelLip, BubbleTheme.Secondary.Lip), ("Body", 0f, BubbleTheme.Secondary.Body) })
            {
                var layer = _ui.AddRound(box, name, BubbleUi.Center, Vector2.zero, Vector2.zero, PanelRadius, color).rectTransform;
                layer.anchorMin = Vector2.zero; // giãn theo bảng, vì bảng chọn màn đổi chiều cao
                layer.anchorMax = Vector2.one;
                layer.anchoredPosition = Vector2.down * offset;
            }

            var ribbonSize = new Vector2(720f, RibbonHeight);
            var ribbon = BubbleUi.AddNode(box, "Ribbon", BubbleUi.Top, new Vector2(0f, RibbonHeight / 2f), ribbonSize);
            var (_, face, _) = _ui.AddBubble(ribbon, ribbonSize, RibbonHeight / 2f, RoundLip, ribbonColors);
            var text = _ui.AddText(face, "Title", BubbleUi.Center, Vector2.zero, new Vector2(620f, 120f), title, 84, Color.white);
            BubbleUi.AddOutline(text, ribbonColors.Outline);
            return box;
        }

        private BubbleButton AddMainButton(Transform box, BubbleColors colors, string label)
        {
            var button = _ui.AddButton(box, "Main", BubbleUi.Bottom, new Vector2(0f, 252f), new Vector2(680f, 176f), BigLip, colors, label, 56);
            OnClick(button, () => ResultClicked?.Invoke());
            return button;
        }

        private void AddLevelsButton(Transform box) =>
            OnClick(_ui.AddButton(box, "Levels", BubbleUi.Bottom, new Vector2(0f, 66f), new Vector2(680f, 144f), RoundLip, BubbleTheme.SecondaryOnPanel, "Levels", 48), ShowLevels);

        private void OnClick(BubbleButton button, Action action) => button.Clicked += () =>
        {
            action(); // làm trước rồi mới phát tiếng: bật tiếng lại thì nghe được ngay
            ButtonClicked?.Invoke();
        };

        private void Open(GameObject panel)
        {
            panel.SetActive(true);
            var box = panel.transform.GetChild(0);
            StartCoroutine(Tween.Run(PopTime, Ease.OutBack, k => box.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, k)));
        }

        // ------------------------------------------------------------- lệnh của GameController

        /// <summary>Màn hình "Tap to Start". Trình duyệt chỉ cho phát tiếng sau lần chạm đầu tiên của người chơi.</summary>
        public void ShowStart()
        {
            _startPanel.SetActive(true);
            var button = _startPanel.transform.Find("Start");
            StartCoroutine(Breathe());

            System.Collections.IEnumerator Breathe()
            {
                while (_startPanel.activeSelf)
                {
                    button.localScale = Vector3.one * (1f + 0.06f * (0.5f - 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f / 1.8f)));
                    yield return null;
                }
            }
        }

        public void ShowSound(bool isOn)
        {
            _hudSound.Icon.sprite = _ui.GetIcon(isOn ? Icon.Sound : Icon.SoundOff);
            _panelSound.Label.text = isOn ? "Sound: On" : "Sound: Off";
        }

        public void ShowStatus(string message) => _statusText.text = message;

        /// <summary>Tạo mỗi màn một nút, theo số màn đọc được từ JSON.</summary>
        public void BuildLevelButtons(IReadOnlyList<LevelData> levels)
        {
            float cellWidth = _levelContent.sizeDelta.x / Columns;
            for (int i = 0; i < levels.Count; i++)
            {
                int index = i; // biến riêng cho từng vòng lặp; dùng thẳng i thì mọi nút đều gửi i = số màn (vượt mảng)
                var position = new Vector2((i % Columns - 1) * cellWidth, -(i / Columns) * LevelCellHeight);
                var cell = BubbleUi.AddNode(_levelContent, "Level " + (i + 1), BubbleUi.Top, position, new Vector2(cellWidth, LevelCellHeight));
                var ring = _ui.AddRound(cell, "Ring", BubbleUi.Top, new Vector2(0f, 0f), Vector2.one * (LevelCircle + 32f), LevelCircle / 2f + 16f, BubbleTheme.WithAlpha(BubbleTheme.Accent.Body, 0.35f));
                var button = _ui.AddButton(cell, "Button", BubbleUi.Top, new Vector2(0f, -16f), Vector2.one * LevelCircle, RoundLip, BubbleTheme.Info, (i + 1).ToString(), 72);
                _ui.AddText(cell, "Name", BubbleUi.Top, new Vector2(0f, -212f), new Vector2(cellWidth - 16f, 44f), levels[i].name, 34, BubbleTheme.InkSoft);
                OnClick(button, () => LevelClicked?.Invoke(index));
                _levelButtons.Add((button, ring.gameObject));
            }
            int rows = (levels.Count + Columns - 1) / Columns;
            _levelContent.sizeDelta = new Vector2(_levelContent.sizeDelta.x, rows * LevelCellHeight);
        }

        public void ShowLevel(int index, string hint)
        {
            _winPanel.SetActive(false);
            _losePanel.SetActive(false);
            _levelPanel.SetActive(false);
            _hud.gameObject.SetActive(true);
            _pillText.text = "Level " + (index + 1);
            _hintText.text = hint;
            for (int i = 0; i < _levelButtons.Count; i++)
            {
                var (button, ring) = _levelButtons[i];
                button.SetColors(i == index ? BubbleTheme.Accent : BubbleTheme.Info);
                ring.SetActive(i == index);
            }
        }

        public void ShowWin(bool isLastLevel)
        {
            _winMessage.text = isLastLevel ? "You cleared every level!" : "All cars parked!";
            _winButton.Label.text = isLastLevel ? "Play Again" : "Next Level";
            Open(_winPanel);
        }

        public void ShowLose(string reason, int carsLeft)
        {
            _loseMessage.text = reason;
            _carsLeftText.text = carsLeft.ToString();
            Open(_losePanel);
        }

        private void ShowLevels() => Open(_levelPanel);

        // ------------------------------------------------------------- tự vừa màn hình

        /// <summary>
        /// Xếp HUD theo hình dạng màn hình: nằm ở các góc hai bên bãi xe, hoặc thành một hàng phía trên.
        /// Cách nào cho bãi xe to hơn thì chọn. Trả về vùng dành cho bãi xe, theo tỉ lệ màn hình (0..1).
        /// </summary>
        /// <param name="contentAspect">Rộng / cao của phần bãi xe và thanh chờ.</param>
        public Rect Arrange(float contentAspect)
        {
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (screen == _arrangedScreen && Mathf.Approximately(contentAspect, _arrangedAspect)) return _boardArea;
            _arrangedScreen = screen;
            _arrangedAspect = contentAspect;

            // Màn hình ngang thì khớp theo chiều cao, dọc thì khớp theo chiều rộng.
            bool landscape = screen.x > screen.y;
            scaler.referenceResolution = ReferenceSize;
            scaler.matchWidthOrHeight = landscape ? 1f : 0f;
            float scale = landscape ? screen.y / ReferenceSize.y : screen.x / ReferenceSize.x;
            float width = screen.x / scale, height = screen.y / scale;

            // Vùng dành cho bãi xe nếu HUD ở hai bên, và nếu HUD là một hàng phía trên.
            var betweenCorners = new Rect(CornerWidth / width, 0f, 1f - 2f * CornerWidth / width, 1f);
            var belowRow = new Rect(0f, 0f, 1f, 1f - RowHeight / height);
            bool corners = BoardHeight(betweenCorners) >= BoardHeight(belowRow);
            _boardArea = corners ? betweenCorners : belowRow;
            float BoardHeight(Rect area) => Mathf.Min(area.height * height, area.width * width / contentAspect);

            float pillY = -Edge - (RoundButton - 120f) / 2f;
            if (corners)
            {
                BubbleUi.Place(_pill, BubbleUi.TopLeft, new Vector2(Edge + RoundButton + Gap, pillY), _pill.sizeDelta);
                BubbleUi.Place(_hintText.rectTransform, BubbleUi.BottomLeft, new Vector2(Edge, Edge), new Vector2(CornerWidth - Edge, 220f));
                _hintText.alignment = TextAnchor.LowerLeft;
                // Chữ báo lỗi màn nằm trên gợi ý.
                BubbleUi.Place(_statusText.rectTransform, BubbleUi.BottomLeft, new Vector2(Edge, Edge + 240f), new Vector2(CornerWidth - Edge, 600f));
            }
            else
            {
                BubbleUi.Place(_pill, BubbleUi.Top, new Vector2(0f, pillY), _pill.sizeDelta);
                BubbleUi.Place(_hintText.rectTransform, BubbleUi.Top, new Vector2(0f, HintHeight + 10f - RowHeight), new Vector2(1000f, HintHeight));
                _hintText.alignment = TextAnchor.MiddleCenter;
                BubbleUi.Place(_statusText.rectTransform, BubbleUi.BottomLeft, new Vector2(Edge, Edge), new Vector2(980f, 300f));
            }

            // Bảng chọn màn cao theo số hàng, nhưng không quá màn hình.
            float levelsHeight = RibbonHeight / 2f + 20f + _levelContent.sizeDelta.y + 236f;
            _levelBox.sizeDelta = new Vector2(PanelWidth, Mathf.Min(levelsHeight, height - RibbonHeight / 2f - PanelLip - 40f));

            return _boardArea;
        }
    }
}
