using System;
using System.Collections;
using System.Collections.Generic;
using CarMatch.Core;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Điều phối một ván: nạp màn, nhận chạm, đưa cho GameSession (luật) rồi đưa kết quả cho BoardView (hình)
    /// và GameHud (chữ). Luật được tính xong ngay trong khung hình chạm, hình diễn sau, nên người chơi
    /// chạm liên tục được mà không phải chờ xe chạy xong.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        private const float ResultDelay = 0.35f;
        private const float CelebrateTime = 0.9f;

        [SerializeField] private Camera gameCamera;
        [SerializeField] private GameHud hud;
        [SerializeField] private TapArea tapArea;
        [Tooltip("URP Sprite-Unlit-Default: the scene has no 2D lights.")]
        [SerializeField] private Material spriteMaterial;

        private ShapeSprites _shapes;
        private GameSounds _sounds;
        private IReadOnlyList<LevelData> _levels = Array.Empty<LevelData>();
        private int _levelIndex;
        private GameSession _session;
        private BoardView _board;
        private int _mostSlotsUsed;
        private Coroutine _resultRoutine;

        private async void Start()
        {
            _shapes = new ShapeSprites(spriteMaterial);
            _sounds = gameObject.AddComponent<GameSounds>();
            hud.ButtonClicked += _sounds.Button;
            hud.SoundClicked += OnSoundClicked;
            hud.ShowSound(!_sounds.IsMuted);
            hud.RestartClicked += () => StartLevel(_levelIndex);
            hud.LevelClicked += StartLevel;
            hud.ResultClicked += OnResultClicked;
            tapArea.Pressed += OnPressed;

            hud.ShowStatus("Loading levels...");
            try
            {
                var result = await LevelLoader.LoadAllAsync(destroyCancellationToken);
                string errors = string.Join("\n", result.Errors);
                if (!result.HasLevels)
                {
                    hud.ShowStatus("No playable levels.\n" + errors);
                    return;
                }

                // File màn lỗi: hiện ở góc màn hình để thấy ngay, các màn khác vẫn chơi được.
                hud.ShowStatus(errors);
                _levels = result.Levels;
                hud.BuildLevelButtons(_levels);
                StartLevel(0);
                hud.ShowStart();
            }
            catch (OperationCanceledException)
            {
                // Thoát trong lúc nạp: không làm gì.
            }
            catch (Exception e)
            {
                hud.ShowStatus("Unexpected error: " + e.Message);
                Debug.LogException(e);
            }
        }

        private void OnDestroy() => _shapes?.Dispose();

        private void Update()
        {
            // Mỗi khung hình: trình duyệt có thể đổi cỡ cửa sổ bất cứ lúc nào.
            if (_board != null) FitCamera();
        }

        private void OnPressed(Vector2 screenPosition)
        {
            if (_board == null) return; // chưa nạp xong màn
            var world = gameCamera.ScreenToWorldPoint(screenPosition);
            var cell = _board.WorldToCell(world);
            if (!_board.IsCarLeavingGarage(cell)) Tap(cell);
        }

        /// <summary>Bắt đầu (hoặc chơi lại) một màn: ván mới, hình mới.</summary>
        private void StartLevel(int index)
        {
            // Đang đợi hiện bảng kết quả của ván cũ thì bỏ, nếu không bảng sẽ hiện đè lên ván mới.
            if (_resultRoutine != null) StopCoroutine(_resultRoutine);
            _resultRoutine = null;
            if (_board != null) Destroy(_board.gameObject);

            _levelIndex = index;
            _mostSlotsUsed = 0;
            _session = new GameSession(_levels[index]);
            _board = BoardView.Create(_session, _shapes, _sounds);
            if (index == 0) _board.ShowTapHint();
            hud.ShowLevel(index, _levels[index]);
            FitCamera();
        }

        private void Tap(Cell cell)
        {
            var result = _session.Tap(cell);
            _board.Play(result, _session.Bar);
            _mostSlotsUsed = Mathf.Max(_mostSlotsUsed, _session.Bar.Count);
            if (result.EndedGame) _resultRoutine = StartCoroutine(ShowResultWhenSettled());
        }

        private IEnumerator ShowResultWhenSettled()
        {
            while (_board.IsBusy) yield return null;
            yield return new WaitForSeconds(ResultDelay);

            bool won = _session.State == GameState.Won;
            if (won)
            {
                // Pháo giấy trước, bảng sau: bảng kết quả nằm trên nên sẽ che mất pháo giấy.
                _sounds.Win();
                _board.Celebrate();
                yield return new WaitForSeconds(CelebrateTime);
            }
            _resultRoutine = null;

            if (won)
            {
                bool isLast = _levelIndex == _levels.Count - 1;
                hud.ShowResult(
                    isLast ? "All Levels Cleared!" : "Level Cleared!",
                    $"Most slots used: {_mostSlotsUsed}/{_session.Bar.Capacity}",
                    isLast ? "Play From Start" : "Next Level");
            }
            else
            {
                _sounds.Lose();
                string reason = _session.LoseReason == LoseReason.BarFull ? "The holding bar is full." : "No car can move.";
                hud.ShowResult(
                    "Game Over",
                    $"{reason} Cars left: {_session.Board.CarCount}",
                    "Try Again");
            }
        }

        private void OnSoundClicked()
        {
            _sounds.ToggleMute();
            hud.ShowSound(!_sounds.IsMuted);
        }

        private void OnResultClicked()
        {
            bool won = _session.State == GameState.Won;
            StartLevel(won ? (_levelIndex + 1) % _levels.Count : _levelIndex);
        }

        /// <summary>Chỉnh camera để bãi và thanh chờ vừa phần màn hình dưới thanh tiêu đề, màn hình ngang hay dọc đều được.</summary>
        private void FitCamera()
        {
            var content = _board.ContentRect;
            float headerFraction = hud.HeaderFraction;
            float viewHeight = Mathf.Max(content.height / (1f - headerFraction), content.width / gameCamera.aspect);
            gameCamera.orthographicSize = viewHeight / 2f;

            // Nội dung nằm giữa phần còn lại bên dưới tiêu đề, nên camera lệch lên nửa chiều cao tiêu đề.
            float y = content.center.y + viewHeight * headerFraction / 2f;
            gameCamera.transform.position = new Vector3(content.center.x, y, -10f);
        }
    }
}
