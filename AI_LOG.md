# Nhật ký dùng AI

Theo mẫu của đề bài: mỗi dòng là một việc có dùng AI. Mình chỉ dùng hai công cụ AI: **Claude desktop** (project "Car Match") và **Claude Code** (trên máy cá nhân). Cột "Bạn phải sửa gì" ghi thật những gì mình đã sửa, kiểm tra hoặc làm lại. Các ô `TODO` là chỗ mình tự điền.

| Việc | Công cụ | AI làm gì | Bạn phải sửa gì |
|------|---------|-----------|-----------------|
| Chọn game | TODO (Claude Code hoặc Claude desktop) | So sánh 3 game trong đề, gợi ý game dựng được cơ chế chính trong 72 giờ | TODO (ví dụ: tự chơi thử 15–30 phút mỗi game rồi mới chốt Car Match) |
| Setup project Unity và GitHub | TODO (Claude Code hoặc Claude desktop) | Hướng dẫn tạo project Unity 6.7 Universal 2D, `.gitignore` cho Unity, tạo repo và commit đầu tiên | TODO |
| Viết GDD/TDD và thiết kế 5 màn (15/12) | Claude desktop | Viết luật chơi, định dạng JSON màn chơi, kiến trúc lớp (GridBoard, HoldingBar, GameSession, LevelLoader, GameManager), trường hợp biên, checklist test, kế hoạch theo ngày. Màn 1 thiết kế tay; màn 2–5 sinh ngẫu nhiên rồi lọc bằng solver Python theo độ khó (số xe, màu, thanh chờ, vật cản, độ sâu chuỗi chặn, tỉ lệ thua khi chơi bừa) | TODO |
| Đối chiếu tài liệu với đề PDF (15/12) | Claude desktop | Bổ sung 4 câu README, quy định nộp bài, yêu cầu "điều khiển mượt", đề xuất LevelSolver C# cho điểm cộng | TODO |
| Xuất file màn, solver và nháp nhật ký (15/12) | Claude desktop | Xuất level_01..05.json, level_solver.py chạy bằng dòng lệnh, nháp AI_LOG.md | TODO |
| Hỏi thứ tự các bước làm (15/12) | Claude desktop | Đề xuất thứ tự: tạo project và repo, chép file, code logic → LevelLoader → GameManager → UI, build WebGL sớm, test, itch.io, README | TODO |
| Chép 7 file vào project (15/12) | Claude desktop | Tìm project Unity trên máy, chép 5 file màn vào Assets/StreamingAssets/Levels, solver vào Tools, AI_LOG.md vào thư mục gốc, kiểm tra không ghi đè file nào | TODO |
| Đọc đề và lên kế hoạch trong repo | Claude Code | Đọc đề, đề xuất kế hoạch | TODO |
| Code logic thuần C# (15/12) | Claude Code | Viết Car, GridBoard (kiểm tra đường ra, xe/vật cản chặn, kẹt), HoldingBar (xếp theo nhóm màu, ghép 3, đầy là thua) trong asmdef không phụ thuộc Unity; tự kiểm bằng chương trình dotnet giải cả 5 màn | TODO |
| LevelLoader đọc index.json (15/12) | Claude Code | Thêm index.json; LevelData (khớp JSON, Validate: hướng xe, kích thước, xe chồng nhau, mỗi màu chia hết cho 3); LevelLoader dùng UnityWebRequest + Awaitable, file lỗi thì bỏ qua và báo lỗi; chạy thử trong Editor nạp đủ 5 màn | TODO |
| LevelIndexGenerator tự sinh index.json (15/12) | Claude Code | Script Editor quét level_*.json, sắp theo id, chạy khi bấm Play / trước khi build / menu Tools; trùng id thì huỷ Play hoặc dừng build. Thử: thêm màn 6 thì được nạp, trùng id thì Play bị huỷ, file tên level_000 với id 99 xếp cuối | TODO |
| Review code bằng agent độc lập (15/12) | Claude Code (agent phụ Opus) | Review Core, LevelData, LevelLoader; tìm 6 rủi ro (solver cố định 6 màu, Abort ngoài main thread, rò request, ...); commit/push sau khi duyệt | TODO |
| GameSession và test (15/12) | Claude Code | GameSession C# thuần (Playing/Won/Lost, Tap trả TapResult đủ dữ liệu cho animation, lý do thua BarFull/NoMoves, Restart); 22 test EditMode so với bản chép lại luật của solver (lời giải 5 màn thắng, 200 ván chạm bừa mỗi màn, chạm sau khi kết thúc, Restart); thử cố ý làm hỏng luật thanh đầy thì 6 test báo đỏ | TODO |
| Scene Boot và build WebGL (15/12) | Claude Code | BootScreen hiện số màn nạp được và lỗi; dựng scene Boot bằng script; build WebGL với Compression Disabled; chạy thử qua server Python cục bộ + Edge headless, màn hình hiện "Đã nạp 5 màn". Phát hiện font LegacyRuntime trên WebGL thiếu chữ có dấu chồng (ạ, ặ, ỗ...) | TODO |
| Code hiển thị, animation, UI (16/12) | Claude Code | Scene Game chơi trọn 5 màn: GameController, BoardView, HoldingBarView, CarView, GameHud, TapArea; hình tự vẽ bằng code, không dùng file ảnh; camera tự vừa màn hình ngang và dọc; bảng thắng/thua, chơi lại, chọn màn. Agent review tìm 3 lỗi đã sửa (màu lạ trùng tông, chuột phải cũng chạy xe, "Red" không ghép với "red"). Chơi thử bản WebGL bằng script bấm chuột thật | TODO |
| Build WebGL và đưa lên itch.io | TODO (Claude Code hoặc Claude desktop) | TODO | TODO |
| Viết README | TODO (Claude Code hoặc Claude desktop) | TODO | TODO |
