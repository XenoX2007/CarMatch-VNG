# Nhật ký dùng AI

Mình dùng hai công cụ AI: **Claude desktop** (project "Car Match") và **Claude Code** (trên máy cá nhân). Mỗi dòng là một việc có dùng AI.

| # | Việc | Công cụ | AI làm gì | Bạn phải sửa gì |
|---|------|---------|-----------|-----------------|
| 1 | Đọc đề và lập kế hoạch | Claude desktop | Soạn GDD/TDD, đối chiếu với đề PDF, đề xuất thứ tự các bước | Chọn game Car Match, mô tả luật, chốt Unity và WebGL |
| 2 | Tạo và chép dữ liệu màn | Claude desktop | Xuất 5 file màn JSON, solver Python, chép vào project | Mở Unity sinh file .meta, kiểm tra rồi commit |
| 3 | Logic lõi | Claude Code | Viết logic C# thuần tách khỏi UnityEngine, test bằng dotnet | Kiểm tra Console Unity, quyết định chưa commit Web.asset |
| 4 | Nạp màn từ JSON | Claude Code | LevelLoader dùng UnityWebRequest, Validate, script tự sinh index.json | Phát hiện index.json phải sửa tay, yêu cầu tự sinh để thêm màn 6 không phải sửa code |
| 5 | Quy trình nhiều agent | Claude Code | Agent review độc lập rồi commit, agent giải thích viết Docs/explain | Tự đặt quy trình code, review, giải thích; duyệt từng báo cáo |
| 6 | Solver | Claude Code | Sửa solver đọc BOM và màu bất kỳ | Tự cài Python, chạy solver, thử file màn khó |
| 7 | GameSession | Claude Code | Trạng thái thắng thua, TapResult, test, mutation test | Đọc lại báo cáo, chấp nhận sửa giả định "màn không thể kẹt" |
| 8 | Tính năng Unity 6.7 | Claude desktop | Lọc tính năng nên dùng và nên bỏ | Yêu cầu dò biến static vì Unity tắt domain reload |
| 9 | Hình ảnh | Claude desktop | Kiểm tra license và góc nhìn của 2 pack xe | Quyết định dùng khối màu vẽ bằng code |
| 10 | Hiển thị và giao diện | Claude Code | Vẽ bàn chơi, animation, HUD, thắng thua, chọn màn | Tự chơi thử, đánh giá cảm giác điều khiển, chọn chữ tiếng Anh |
| 11 | Chấm thử như giám khảo | Claude desktop | Xem bản zip, chỉ ra thiếu README, itch.io, lỗi khung, chưa nén | Quay video chơi thử, chọn việc sửa theo mức ưu tiên |
| 12 | Đổi luật cho đúng game gốc | Claude desktop + Claude Code | Research luật, viết LUAT_V3, Core, 5 màn mới, solver, 53 test, so 10.002 ván | Gửi ảnh và tự quay video màn 8 game gốc; nhờ đó phát hiện luật mũi tên rồi luật làn đều sai; chọn lưới + garage |
| 13 | Research game feel, âm thanh, UI | Claude Code (agent research) | Khảo sát game cùng loại, đề xuất cải tiến | Giới hạn phạm vi, chọn cải tiến làm kịp hạn |
| 14 | README, build cuối, itch.io | Claude Code | Nháp README, build WebGL, nén zip | Viết lý do chọn game, tự đăng itch.io, thử trên điện thoại |
| 15 | Giao diện Bubble | Claude desktop + Claude Code | Viết đặc tả, vẽ lại giao diện bằng code, sửa lỗi khay hiện quá 7 xe | Chơi thử, thấy khối chặn màu trắng khó nhìn nên yêu cầu đổi màu; đổi khung itch.io sang 960x600 |
