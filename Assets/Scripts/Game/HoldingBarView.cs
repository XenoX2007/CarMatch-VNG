using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CarMatch.Game
{
    /// <summary>
    /// Thanh chờ trên màn hình. Logic (HoldingBar) xoá bộ ba ngay khi chạm, còn hình phải đợi xe bay tới
    /// rồi mới nổ; vì vậy danh sách ở đây có thể tạm chứa thêm các xe "đã ghép, chờ nổ" (_matched).
    /// </summary>
    public sealed class HoldingBarView : MonoBehaviour
    {
        public const float SlotWidth = 1f;
        public const float SlotHeight = 1.1f;

        private const float WarningPulseTime = 0.3f;

        private static readonly Color NormalSlot = new Color32(58, 66, 88, 255);
        private static readonly Color DangerSlot = new Color32(140, 58, 70, 255);

        private readonly List<CarView> _cars = new List<CarView>();
        private readonly HashSet<CarView> _matched = new HashSet<CarView>();
        private readonly List<SpriteRenderer> _slots = new List<SpriteRenderer>();
        private bool _inDanger;

        /// <summary>Một bộ ba vừa nổ: ở đâu và màu gì.</summary>
        public event Action<Vector3, Color> TrioPopped;

        /// <summary>Còn xe đang bay tới, hoặc còn bộ ba chưa nổ xong.</summary>
        public bool IsBusy => _matched.Count > 0 || !AllParked(_cars);

        public void AddSlot(SpriteRenderer slot)
        {
            slot.color = NormalSlot;
            _slots.Add(slot);
        }

        /// <summary>Nhận xe vừa ra khỏi bãi.</summary>
        /// <param name="insertIndex">TapResult.InsertIndex: vị trí trên thanh của logic.</param>
        /// <param name="matched">3 xe vừa ghép (rỗng nếu chưa ghép).</param>
        /// <param name="countAfter">Số xe trên thanh của logic sau lần chạm.</param>
        public void Receive(CarView car, int insertIndex, IReadOnlyList<CarView> matched, int countAfter)
        {
            _cars.Insert(ToVisualIndex(insertIndex), car);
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
            foreach (var slot in _slots) slot.color = danger ? DangerSlot : NormalSlot;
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

        private void Layout()
        {
            // Chạm nhanh thì xe mới tới khi bộ ba cũ chưa kịp biến mất: tạm xếp sát lại để không tràn khỏi khay.
            float fullWidth = (_slots.Count - 1) * SlotWidth;
            float spacing = _cars.Count > _slots.Count ? fullWidth / (_cars.Count - 1) : SlotWidth;
            float left = transform.position.x - fullWidth / 2f;
            for (int i = 0; i < _cars.Count; i++)
                _cars[i].SlotPosition = new Vector3(left + i * spacing, transform.position.y);
        }
    }
}
