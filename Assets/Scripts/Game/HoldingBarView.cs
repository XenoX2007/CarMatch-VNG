using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Thanh chờ trên màn hình. Logic (HoldingBar) xoá bộ ba ngay khi chạm, còn hình phải đợi xe bay tới
    /// rồi mới nổ; vì vậy danh sách ở đây có thể tạm chứa thêm các xe "đã ghép, chờ nổ" (_matched).
    /// Khay không bao giờ có nhiều xe hơn số chỗ: chạm quá nhanh thì xe mới xếp hàng trên đường (_queue),
    /// bộ ba nổ xong mới được vào.
    /// </summary>
    public sealed class HoldingBarView : MonoBehaviour
    {
        public const float SlotWidth = 1f;
        public const float SlotHeight = 1.1f;

        private const float WarningPulseTime = 0.3f;

        private readonly List<CarView> _cars = new List<CarView>();
        private readonly HashSet<CarView> _matched = new HashSet<CarView>();
        private readonly Queue<CarView> _queue = new Queue<CarView>();
        private readonly List<SpriteRenderer> _slots = new List<SpriteRenderer>();
        private bool _inDanger;

        /// <summary>Một bộ ba vừa nổ: ở đâu và màu gì.</summary>
        public event Action<Vector3, Color> TrioPopped;

        /// <summary>Còn xe đang bay tới, hoặc còn bộ ba chưa nổ xong.</summary>
        public bool IsBusy => _matched.Count > 0 || !AllParked(_cars);

        /// <summary>Độ cao của đường, nơi xe xếp hàng khi khay còn kín.</summary>
        public float RoadY { get; set; }

        public void AddSlot(SpriteRenderer slot) => _slots.Add(slot);

        /// <summary>Viền đỏ quanh khay, chỉ hiện khi sắp đầy.</summary>
        public SpriteRenderer WarningBorder { get; set; }

        private void Start() => WarningBorder.enabled = _inDanger;

        /// <summary>Nhận xe vừa ra khỏi bãi.</summary>
        /// <param name="insertIndex">TapResult.InsertIndex: vị trí trên thanh của logic.</param>
        /// <param name="matched">3 xe vừa ghép (rỗng nếu chưa ghép).</param>
        /// <param name="countAfter">Số xe trên thanh của logic sau lần chạm.</param>
        public void Receive(CarView car, int insertIndex, IReadOnlyList<CarView> matched, int countAfter)
        {
            _cars.Insert(ToVisualIndex(insertIndex), car);
            _queue.Enqueue(car);
            if (matched.Count > 0)
            {
                foreach (var m in matched) _matched.Add(m);
                StartCoroutine(PopWhenReady(matched));
            }
            Layout();

            // Chỉ còn 1 chỗ trống (hoặc đã đầy): đổi màu, và phồng nhẹ một cái lúc vừa vào vùng nguy hiểm.
            bool danger = countAfter >= _slots.Count - 1;
            if (danger == _inDanger) return;
            _inDanger = danger;
            WarningBorder.enabled = danger;
            foreach (var slot in _slots) slot.color = danger ? BubbleTheme.DangerSlot : BubbleTheme.Slot;
            if (danger) StartCoroutine(Tween.Run(WarningPulseTime, Ease.Bump, k => transform.localScale = Vector3.one * (1f + 0.05f * k)));
        }

        /// <summary>Vị trí trên thanh của logic -> vị trí trong danh sách hình (không đếm các xe đang chờ nổ).
        /// Xe mới đứng sau bộ ba đang chờ nổ, để bộ ba không bị đẩy đi ngay trước khi nổ.</summary>
        private int ToVisualIndex(int logicIndex)
        {
            int alive = 0;
            for (int i = 0; i < _cars.Count; i++)
            {
                if (_matched.Contains(_cars[i])) continue;
                if (alive == logicIndex) return i;
                alive++;
            }
            return _cars.Count;
        }

        private IEnumerator PopWhenReady(IReadOnlyList<CarView> trio)
        {
            // Chạm nhanh 3 xe liên tiếp thì xe cuối có thể tới trước: đợi đủ cả 3.
            while (!AllParked(trio)) yield return null;

            var center = (trio[0].SlotPosition + trio[1].SlotPosition + trio[2].SlotPosition) / 3f;
            foreach (var car in trio) car.Pop(center);
            while (!AllParked(trio)) yield return null;
            TrioPopped?.Invoke(trio[0].transform.position, trio[0].BodyColor);

            foreach (var car in trio)
            {
                _cars.Remove(car);
                _matched.Remove(car);
                Destroy(car.gameObject);
            }
            Layout();
        }

        /// <summary>Mọi xe đã nằm yên trên thanh (không đang bay, không đang nổ).</summary>
        private static bool AllParked(IReadOnlyList<CarView> cars)
        {
            foreach (var car in cars)
                if (!car.IsParked || car.IsAnimating) return false;
            return true;
        }

        /// <summary>Cho xe đầu hàng vào khay khi còn chỗ, rồi chia lại chỗ cho mọi xe.</summary>
        private void Layout()
        {
            // Ai chạm trước vào trước, đúng thứ tự của logic. Nhờ vậy không thể kẹt: khay kín mà ván chưa thua
            // thì trong khay chắc chắn có một bộ ba sắp nổ.
            while (_queue.Count > 0 && _cars.Count - _queue.Count < _slots.Count) _queue.Dequeue().HasSlot = true;

            float left = transform.position.x - (_slots.Count - 1) * SlotWidth / 2f;
            int slot = 0;
            foreach (var car in _cars)
                if (car.HasSlot) car.SlotPosition = new Vector3(left + slot++ * SlotWidth, transform.position.y);

            // Hàng chờ dài hơn mặt đường thì đứng sát lại.
            float gap = SlotWidth * Mathf.Min(1f, (_slots.Count - 1f) / Mathf.Max(1, _queue.Count - 1));
            int place = 0;
            foreach (var car in _queue) car.SlotPosition = new Vector3(left + place++ * gap, RoadY);
        }
    }
}
