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
        [Header("Header")]
        [SerializeField] private RectTransform header;
        [SerializeField] private Text titleText;
        [SerializeField] private Text hintText;
        [SerializeField] private Button levelsButton;
        [SerializeField] private Button restartButton;

        [Header("Result panel")]
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultTitle;
        [SerializeField] private Text resultMessage;
        [SerializeField] private Button resultButton;
        [SerializeField] private Text resultButtonLabel;
        [SerializeField] private Button resultLevelsButton;

        [Header("Level select")]
        [SerializeField] private GameObject levelPanel;
        [SerializeField] private Button levelButtonTemplate;
        [SerializeField] private Button closeLevelsButton;

        [Header("Loading / errors")]
        [SerializeField] private Text statusText;

        private readonly Vector3[] _corners = new Vector3[4];

        public event Action RestartClicked;
        public event Action ResultClicked;
        public event Action<int> LevelClicked;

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
            restartButton.onClick.AddListener(() => RestartClicked?.Invoke());
            resultButton.onClick.AddListener(() => ResultClicked?.Invoke());
            levelsButton.onClick.AddListener(() => levelPanel.SetActive(true));
            resultLevelsButton.onClick.AddListener(() => levelPanel.SetActive(true));
            closeLevelsButton.onClick.AddListener(() => levelPanel.SetActive(false));
            levelButtonTemplate.gameObject.SetActive(false);
            header.gameObject.SetActive(false);
            HidePanels();
        }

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
                button.onClick.AddListener(() => LevelClicked?.Invoke(index));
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
        }

        private static string LevelTitle(int index, LevelData level) => $"{index + 1}. {level.name}";

        private void HidePanels()
        {
            resultPanel.SetActive(false);
            levelPanel.SetActive(false);
        }
    }
}
