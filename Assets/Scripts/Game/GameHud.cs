using System;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CarMatch.Game
{
    /// <summary>
    /// Giao diện uGUI: thanh tiêu đề, bảng kết quả và bảng chọn màn. Chỉ hiện chữ và báo nút nào được bấm;
    /// quyết định làm gì là việc của GameController.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        private const float ResultPopTime = 0.25f;

        [Header("Header")]
        [SerializeField] private RectTransform header;
        [SerializeField] private Text titleText;
        [SerializeField] private Text hintText;
        [SerializeField] private Button levelsButton;
        [SerializeField] private Button restartButton;

        [Header("Result panel")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private RectTransform resultBox;
        [SerializeField] private Text resultTitle;
        [SerializeField] private Text resultMessage;
        [SerializeField] private Button resultButton;
        [SerializeField] private Text resultButtonLabel;
        [SerializeField] private Button resultLevelsButton;

        [Header("Level select")]
        [SerializeField] private GameObject levelPanel;
        [SerializeField] private Button levelButtonTemplate;
        [SerializeField] private Button closeLevelsButton;
        [SerializeField] private Button soundButton;
        [SerializeField] private Text soundButtonLabel;

        [Header("Start screen")]
        [SerializeField] private Button startPanel;
        [SerializeField] private Text gameTitle;

        [Header("Loading / errors")]
        [SerializeField] private Text statusText;

        private readonly Vector3[] _corners = new Vector3[4];

        public event Action RestartClicked;
        public event Action ResultClicked;
        public event Action<int> LevelClicked;
        public event Action SoundClicked;

        /// <summary>Bất kỳ nút nào, để phát tiếng bấm.</summary>
        public event Action ButtonClicked;

        /// <summary>Phần chiều cao màn hình bị thanh tiêu đề che (0..0.5), để camera chừa chỗ.</summary>
        public float HeaderFraction
        {
            get
            {
                header.GetWorldCorners(_corners); // Canvas overlay: toạ độ là pixel màn hình
                return Mathf.Clamp(1f - _corners[0].y / Screen.height, 0f, 0.5f);
            }
        }

        private void Awake()
        {
            OnClick(restartButton, () => RestartClicked?.Invoke());
            OnClick(resultButton, () => ResultClicked?.Invoke());
            OnClick(levelsButton, () => levelPanel.SetActive(true));
            OnClick(resultLevelsButton, () => levelPanel.SetActive(true));
            OnClick(closeLevelsButton, () => levelPanel.SetActive(false));
            OnClick(soundButton, () => SoundClicked?.Invoke());
            OnClick(startPanel, () => startPanel.gameObject.SetActive(false));
            gameTitle.text = Application.productName;
            startPanel.gameObject.SetActive(false);
            levelButtonTemplate.gameObject.SetActive(false);
            header.gameObject.SetActive(false);
            HidePanels();
        }

        private void OnClick(Button button, Action action) => button.onClick.AddListener(() =>
        {
            action(); // làm trước rồi mới phát tiếng: bật tiếng lại thì nghe được ngay
            ButtonClicked?.Invoke();
        });

        /// <summary>Màn hình "Tap to Start". Trình duyệt chỉ cho phát tiếng sau lần chạm đầu tiên của người chơi.</summary>
        public void ShowStart() => startPanel.gameObject.SetActive(true);

        public void ShowSound(bool isOn) => soundButtonLabel.text = isOn ? "Sound: On" : "Sound: Off";

        public void ShowStatus(string message) => statusText.text = message;

        /// <summary>Tạo mỗi màn một nút, theo số màn đọc được từ JSON.</summary>
        public void BuildLevelButtons(IReadOnlyList<LevelData> levels)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                int index = i; // biến riêng cho từng vòng lặp; dùng thẳng i thì mọi nút đều gửi i = số màn (vượt mảng)
                var button = Instantiate(levelButtonTemplate, levelButtonTemplate.transform.parent);
                button.gameObject.SetActive(true);
                button.name = "Level " + (i + 1);
                button.GetComponentInChildren<Text>().text = LevelTitle(i, levels[i]);
                OnClick(button, () => LevelClicked?.Invoke(index));
            }
        }

        public void ShowLevel(int index, LevelData level)
        {
            HidePanels();
            header.gameObject.SetActive(true);
            titleText.text = LevelTitle(index, level);
            hintText.text = level.hint;
        }

        public void ShowResult(string title, string message, string buttonLabel)
        {
            resultTitle.text = title;
            resultMessage.text = message;
            resultButtonLabel.text = buttonLabel;
            resultPanel.SetActive(true);
            StartCoroutine(Tween.Run(ResultPopTime, Ease.OutBack, k => resultBox.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, k)));
        }

        private static string LevelTitle(int index, LevelData level) => $"{index + 1}. {level.name}";

        private void HidePanels()
        {
            resultPanel.SetActive(false);
            levelPanel.SetActive(false);
        }
    }
}
