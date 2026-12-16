# Car Parking

Bài về nhà Builder: dựng lại cơ chế chính của **Car Match - Traffic Puzzle** bằng Unity 6.7, 5 màn, chạy trên web.

![Màn 4: Hidden Cars](Docs/screenshots/gameplay.png)

- **Chơi:** https://tuanminhaaa.itch.io/car-parking
- **Video 1 phút, đủ 5 màn:** https://youtu.be/I8uu92B3pfI (tăng tốc khoảng 2,2 lần)
- **Nhật ký dùng AI:** [AI_LOG.md](AI_LOG.md)

**Luật chơi:** chạm vào xe đang bật đèn để xe chạy ra đường và vào thanh chờ 7 chỗ. Đủ 3 xe cùng màu thì biến mất.
Xe tắt đèn là xe đang bị chặn. Garage chỉ cho biết còn mấy xe, không cho biết màu. Dọn hết xe là thắng, đầy thanh chờ là thua.

## 1. Chọn game nào, vì sao?

Mình chọn Car Match vì mô típ đơn giản, luật thắng/thua rõ nhất trong 3 game và dễ làm màn chơi bằng dữ liệu.
Người chơi chỉ cần chạm, không phải kéo hay di màn hình, nên hợp với tiêu chí nhanh gọn.
Maze Out cũng chỉ cần chạm, nhưng Car Match có hai lớp quyết định cùng lúc: mở lối nào trên bãi và giữ chỗ nào trên thanh chờ.

## 2. Làm được gì, chưa làm được gì?

**Làm được**
- Luật chính của game gốc: bãi xe dạng lưới, xe phải có lối trống ra đường, garage, thanh chờ, ghép 3, thắng, thua, chơi lại, chọn màn.
- Mỗi màn là một file JSON. Thêm màn 6 chỉ cần thêm `level_06.json` rồi build, không sửa code.
- Kiểm dữ liệu màn khi nạp: sai định dạng, số xe một màu không chia hết cho 3, xe không có đường ra đều bị báo lỗi.
- **Công cụ solver** (điểm cộng): kiểm tra màn giải được và đo độ khó.
- 53 test tự động cho phần luật. Âm thanh và hình đều tạo bằng code.

**Chưa làm được, còn yếu**
- Ban đầu mình làm sai luật (xe chạy theo mũi tên) vì viết theo tài liệu thiết kế mà chưa đối chiếu kỹ với game gốc. Nghiên cứu lại game gốc và xem từng đoạn video tự quay mới phát hiện, rồi viết lại luật, màn và solver.
- Garage chỉ quay cửa xuống; game gốc có nhiều hướng. Chưa có hộp "?", xe khoá và vật phẩm hỗ trợ.
- Chưa lưu tiến trình: tải lại trang thì bắt đầu từ màn 1.
- Độ khó mới đo bằng máy và tự chơi, chưa thử với nhiều người.

## 3. Màn 5 khó hơn màn 1 ở chỗ nào? Tăng độ khó bằng cách nào?

| Màn | Số xe | Màu | Garage | Số lớp | Chạm bừa thì thua | Chơi "tham" thì thua |
|---|---|---|---|---|---|---|
| 1. First Steps | 12 | 2 | 0 | 4 | 0% | 0% |
| 2. Inside Out | 15 | 4 | 0 | 5 | 37% | 0% |
| 3. Two Gates | 21 | 5 | 0 | 7 | 90% | 6% |
| 4. Hidden Cars | 27 | 6 | 1 | 10 | 94% | 20% |
| 5. Packed Lot | 39 | 6 | 3 | 12 | 99% | 49% |

"Số lớp" là số lượt bóc, mỗi lượt lấy hết xe đang ra được, cho tới khi bãi trống. Hai cột cuối do solver chơi mô phỏng. "Tham" nghĩa là luôn lấy màu đang có nhiều nhất trên thanh chờ, giống cách người chơi hay làm theo phản xạ.
Mỗi lần chạm lấy đúng 1 xe nên số bước để thắng luôn bằng số xe. Vì vậy mình đo độ khó bằng tỉ lệ thua, không bằng số bước tối thiểu.

- **Màn 1** chỉ có 2 màu nên không thể thua: người mới học cách chạm và ghép 3.
- **Màn 5** có nhiều xe bị chặn sâu bên trong và 3 garage giấu màu. Chơi theo phản xạ thua khoảng một nửa số ván, nên phải tính trước nên mở lối nào và giữ chỗ trống trên thanh.
- **Độ khó tăng** nhờ thêm màu, thêm xe, bãi hẹp lối hơn, rồi thêm garage ở màn 4. Thanh chờ luôn 7 chỗ để người chơi không phải học lại luật.

## 4. Nếu có thêm 1 tuần, làm gì trước tiên?

1. Cho 5–10 người chơi thử, ghi lại họ thua ở đâu, rồi chỉnh màn theo số liệu thật thay vì chỉ theo mô phỏng.
2. Lưu tiến trình và thêm nút Undo.
3. Dùng solver sinh thêm màn và thêm từng cơ chế mới: garage nhiều hướng, hộp "?".

## Chạy và kiểm tra

- Mở bằng Unity **6000.7.0f1**, scene `Assets/Scenes/Game.unity`, bấm Play.
- Kiểm tra màn chơi: `python Tools/level_solver.py`
- **Thêm màn 6:**
  1. Tạo `Assets/StreamingAssets/Levels/level_06.json` theo mẫu ở [Docs/LUAT_V3.md](Docs/LUAT_V3.md).
  2. Bấm Play: `index.json` tự cập nhật. Màn sai dữ liệu thì bị bỏ qua và Console nói rõ lý do; trùng `id` thì Play bị huỷ.
  3. Chạy `python Tools/level_solver.py` để biết màn giải được và khó cỡ nào.

  Với bản web đã build thì thả file vào `StreamingAssets/Levels` và tự thêm tên file vào `index.json`.
- Code: `Assets/Scripts/Core` là luật (C# thuần), `Assets/Scripts/Game` là hiển thị, âm thanh và nạp màn. Giải thích chi tiết ở [Docs/explain](Docs/explain).

**Tài nguyên:** không dùng hình, âm thanh, code hay màn chơi của game gốc. Hình và âm thanh tạo bằng code. Font [Fredoka](https://github.com/hafontia/Fredoka-One) theo giấy phép SIL OFL 1.1 ([OFL.txt](Assets/Fonts/Fredoka/OFL.txt)).
