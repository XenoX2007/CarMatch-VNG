using System;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Mọi âm thanh của game, sinh bằng công thức nên không cần file. Mỗi tiếng là vài nốt sin tắt dần;
    /// các tiếng có giai điệu lấy nốt của hợp âm Đô trưởng (Đô, Mi, Sol) nên chồng lên nhau vẫn thuận tai.
    /// </summary>
    public sealed class GameSounds : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const int SourceCount = 6;       // số tiếng được chồng nhau
        private const float ComboSeconds = 2.5f; // ghép tiếp trong khoảng này thì tiếng cao dần
        private const string MuteKey = "muted";

        private const float G4 = 392f, C5 = 523.25f, E5 = 659.25f, G5 = 783.99f;

        private readonly AudioSource[] _sources = new AudioSource[SourceCount];
        private int _next;
        private int _combo;
        private float _lastMatchTime = float.NegativeInfinity;

        private AudioClip _button, _drive, _blocked, _firstCar, _secondCar, _match, _warning, _win, _lose;

        public bool IsMuted { get; private set; }

        private void Awake()
        {
            for (int i = 0; i < SourceCount; i++)
            {
                _sources[i] = gameObject.AddComponent<AudioSource>();
                _sources[i].playOnAwake = false;
            }
            SetMuted(PlayerPrefs.GetInt(MuteKey, 0) == 1);

            _button = Make("Button", new Note(G5, 0.06f, 0.25f));
            _drive = Make("Drive", new Note(180f, 0.09f, 0.4f, slideTo: 320f));
            _blocked = Make("Blocked", new Note(110f, 0.13f, 0.55f, slideTo: 80f));
            _firstCar = Make("First car", new Note(C5, 0.1f, 0.3f));
            _secondCar = Make("Second car", new Note(E5, 0.1f, 0.3f));
            _match = Make("Match", new Note(C5, 0.14f, 0.35f), new Note(E5, 0.14f, 0.35f, 0.06f), new Note(G5, 0.3f, 0.4f, 0.12f));
            _warning = Make("Warning", new Note(G4, 0.12f, 0.4f), new Note(330f, 0.2f, 0.4f, 0.12f));
            // Không lên quá G5: nốt cao hơn nghe chói.
            _win = Make("Win", new Note(G4, 0.22f, 0.26f), new Note(C5, 0.22f, 0.26f, 0.11f), new Note(E5, 0.22f, 0.24f, 0.22f), new Note(G5, 0.7f, 0.22f, 0.33f), new Note(C5, 0.7f, 0.16f, 0.33f));
            _lose = Make("Lose", new Note(G4, 0.25f, 0.4f), new Note(330f, 0.25f, 0.4f, 0.16f), new Note(261.63f, 0.6f, 0.45f, 0.32f));
        }

        private void OnDestroy()
        {
            // Clip tạo bằng code không tự mất khi đổi scene.
            foreach (var clip in new[] { _button, _drive, _blocked, _firstCar, _secondCar, _match, _warning, _win, _lose }) Destroy(clip);
        }

        public void Button() => Play(_button);
        public void Drive() => Play(_drive);
        public void Blocked() => Play(_blocked);
        public void Warning() => Play(_warning);
        public void Win() => Play(_win);
        public void Lose() => Play(_lose);

        /// <param name="sameColor">Trên thanh đang có mấy xe cùng màu, tính cả xe này (1 hoặc 2).</param>
        public void Park(int sameColor) => Play(sameColor == 1 ? _firstCar : _secondCar);

        public void Match()
        {
            _combo = Time.time - _lastMatchTime < ComboSeconds ? Mathf.Min(_combo + 1, 4) : 0;
            _lastMatchTime = Time.time;
            Play(_match, Mathf.Pow(2f, _combo / 12f)); // mỗi lần lên nửa cung, cao nhất vẫn dưới 1000 Hz để không chói
        }

        public void ToggleMute()
        {
            SetMuted(!IsMuted);
            PlayerPrefs.SetInt(MuteKey, IsMuted ? 1 : 0);
            PlayerPrefs.Save(); // trên web: ghi vào bộ nhớ của trình duyệt
        }

        private void SetMuted(bool muted)
        {
            IsMuted = muted;
            foreach (var source in _sources) source.mute = muted;
        }

        private void Play(AudioClip clip, float pitch = 1f)
        {
            // Xoay vòng các nguồn: mỗi tiếng có pitch riêng, và tiếng mới không cắt tiếng vừa phát.
            var source = _sources[_next];
            _next = (_next + 1) % SourceCount;
            source.clip = clip;
            source.pitch = pitch;
            source.Play();
        }

        // ------------------------------------------------------------- tạo tiếng

        private readonly struct Note
        {
            public readonly float Frequency, EndFrequency, Seconds, Volume, Start;

            public Note(float frequency, float seconds, float volume, float start = 0f, float slideTo = 0f)
            {
                Frequency = frequency;
                EndFrequency = slideTo > 0f ? slideTo : frequency;
                Seconds = seconds;
                Volume = volume;
                Start = start;
            }
        }

        private static AudioClip Make(string name, params Note[] notes)
        {
            float length = 0f;
            foreach (var note in notes) length = Mathf.Max(length, note.Start + note.Seconds);
            var samples = new float[Mathf.CeilToInt(length * SampleRate)];

            foreach (var note in notes)
            {
                int start = (int)(note.Start * SampleRate);
                int count = Math.Min((int)(note.Seconds * SampleRate), samples.Length - start);
                float phase = 0f;
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / count;
                    // Cộng dồn pha, không tính sin(tần số * thời gian): tần số trượt mà tính thẳng thì nghe bị rè.
                    phase += Mathf.Lerp(note.Frequency, note.EndFrequency, t) / SampleRate;
                    float wave = Mathf.Sin(phase * 2f * Mathf.PI) + 0.25f * Mathf.Sin(phase * 4f * Mathf.PI);
                    // Vào trong 5 ms rồi tắt dần về 0: bắt đầu hay dừng đột ngột sẽ nghe tiếng "tách".
                    float attack = Mathf.Min(1f, i / (0.005f * SampleRate));
                    samples[start + i] += wave * note.Volume * attack * (1f - t) * (1f - t);
                }
            }
            for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Clamp(samples[i], -1f, 1f);

            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, stream: false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
