# 07. Solver Python và thiết kế màn

File: `Tools/level_solver.py` (Python thuần, không cần cài thêm gói). Viết lại cho luật lưới + garage ở `33ec072`.

## 1. Mục đích

`Validate()` chỉ bảo đảm màn không kẹt; nó không biết màn có **thắng được** không, dễ hay khó. Solver trả lời hai câu đó trước khi đưa màn vào game.
Nó là công cụ cho người làm màn, không nằm trong bản build.

## 2. Luồng chạy

```
python Tools/level_solver.py                                             # cả 5 màn
python Tools/level_solver.py Assets/StreamingAssets/Levels/level_06.json # một màn
python Tools/level_solver.py --suggest <đường dẫn file> 0.20             # tìm cách xếp màu có tỉ lệ thua gần 20%
```
Chạy ở thư mục gốc của project.

1. `load` đọc JSON, `Level(...)` kiểm dữ liệu và cho garage nhả xe lần đầu.
2. `report` gọi `layers()`, `solve()`, `min_bar()`, `loss(False, 2000)`, `loss(True, 2000)` rồi in một dòng.
3. Giải được thì in thêm lời giải dạng `(cột,hàng)`, cùng toạ độ với `Cell` trong C#.
4. Có màn không giải được, hoặc chưa kết luận được, thì mã thoát là 1.

## 3. Nguyên lý

- **Trạng thái** = chuỗi ký tự của cả bãi + số xe mỗi garage đã nhả. Chuỗi và tuple dùng được ngay làm khoá của `set`.
- **`movable`**: loang từ đường vào, cùng luật với `CanExit`. Không cần lối ngắn nhất nên dùng stack.
- **`feed`**: garage nhả xe, cùng luật với `TryRelease`.
- **`solve`**: tìm theo chiều sâu (DFS). Nước nào làm thanh đầy thì bỏ. Thử trước màu đang có nhiều trên thanh, vì dễ tới đích hơn.
  **Vì sao `seen` chỉ nhớ bãi, không nhớ thanh chờ?** Biết bãi còn gì là biết những xe nào đã đi, nên số xe mỗi màu trên thanh cũng được xác định (số đã đi chia 3 lấy dư). Nhớ thêm là thừa.
  Vượt 300.000 trạng thái thì trả `'limit'` và in `unknown`: **không biết**, khác với `NO` là chắc chắn không giải được.
- **DFS chứ không BFS**: mọi lời giải dài bằng nhau (bằng số xe), nên không có "lời giải ngắn nhất" để tìm; DFS tới đích nhanh và tốn ít bộ nhớ hơn.
- **`loss`**: cho bot chơi 2000 ván, đếm tỉ lệ thua. `random` chạm bừa một xe ra được; `greedy` luôn chọn màu đang có nhiều nhất trên thanh.
  Hạt giống ngẫu nhiên cố định nên chạy lại ra cùng số.
- **`min_bar`**: thử thanh từ 3 tới 7, giới hạn 60.000 trạng thái mỗi lần.
- **`--suggest`**: giữ tường, garage và số xe mỗi màu, xáo màu 400 lần, giữ cách xếp giải được có tỉ lệ thua `greedy` gần mục tiêu nhất. Nó **in JSON ra màn hình**, không ghi đè file.

Năm màn hiện tại (đã chạy lại solver, khớp `Docs/LUAT_V3.md`):

| Màn | Xe | Màu | Garage | layers | min bar | random | greedy | Dạy gì |
|---|---|---|---|---|---|---|---|---|
| 1 First Steps | 12 | 2 | 0 | 4 | 4 | 0% | 0% | Chạm, gom 3 |
| 2 Inside Out | 15 | 4 | 0 | 5 | 3 | 37% | 0% | Lấy xe ngoài để mở xe trong |
| 3 Two Gates | 21 | 5 | 0 | 7 | 5 | 90% | 6% | Lối hẹp, chọn cổng |
| 4 Hidden Cars | 27 | 6 | 1 | 10 | 4 | 94% | 20% | Garage, màu ẩn |
| 5 Packed Lot | 39 | 6 | 3 | 12 | 5 | 99% | 49% | Tính trước nhiều nước |

Đây là số của **bot**, không phải người. Solver còn nhìn thấy màu trong garage, người chơi thì không. Màn 4 và 5 vẫn cần người thật chơi thử.

Solver **không thay** `Validate()`: nó báo lỗi dữ liệu bằng `AssertionError` ngắn gọn, và màn không có xe nào thì vẫn in `yes`. Luôn bấm Play để `Validate()` kiểm lần nữa.

## 4. Ví dụ chạy tay với level_01.json

- Chuỗi bãi: `BRBRBRRRRBBB` (4 hàng nối nhau, hàng trên cùng trước). Rộng 3, nên hàng sát đường là chỉ số 9, 10, 11.
- `movable` trả `[9, 10, 11]`: ba xe xanh hàng cuối. Thanh đang trống nên cả ba ngang nhau; stack lấy phần tử cuối trước, nên thử chỉ số **11**.
- `take` đổi chỉ số 11 thành `.`: `BRBRBRRRRBB.`, số xe trên thanh là `B: 1`. `movable` lúc này là `[8, 9, 10]`.
- Chỉ số 9 và 10 màu xanh (đang có 1 trên thanh) được ưu tiên hơn 8 màu đỏ. Chọn 10, rồi 9: đủ 3 xanh, đếm về 0.
- `show` đổi chỉ số `i` thành `(i % 3, 3 - i // 3)`: 11 → (2,0), 10 → (1,0), 9 → (0,0). Đúng ba bước đầu của lời giải:
  `(2,0) (1,0) (0,0) (2,1) (1,1) (0,1) (2,2) (0,2) (1,2) (1,3) (2,3) (0,3)`.
- `layers` = 4: mỗi lượt bóc hết xe đang ra được, đúng bốn hàng. `min bar` = 4: solver thử thanh 3 ô không tìm được lời giải.

### Làm màn 6 từ đầu
1. Vẽ `rows` tay, đếm màu cho chia hết cho 3 (tính cả garage). Mẫu ở mục 3 của [file 02](02_level_loader.md).
2. Chạy solver. Kết quả thật của mẫu đó: 21 xe, 4 màu, `layers` 9, `min bar` 5, random 75%, greedy 12%, `yes`.
3. Muốn khó hơn: `--suggest ... 0.30`. Với mẫu này nó in ra một cách xếp có greedy 32% (chạy khoảng 5–10 giây trên máy của Minh).
4. Chép JSON vừa in vào file, bấm Play, nhìn Console, rồi tự chơi.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Luật Python và C# lệch nhau | Lời giải Python được chơi lại trong test C#; chơi bừa được so với `SolverRules` ([file 04](04_game_session.md)) |
| Số xe một màu không chia hết cho 3 | `AssertionError: green has 5 cars, not a multiple of 3` |
| Xe bị tường vây | `layers` dừng với `some cars can never reach the road` |
| Tìm quá lâu | Giới hạn số trạng thái, in `unknown` |
| `--suggest` không tìm được cách xếp nào | Báo `no solvable arrangement found in 400 tries` và thoát |
| Thêm màu ở C# mà quên ở Python | **Không tự chặn**: phải sửa cả `CarColors.cs`, `CarPalette.cs` và `COLORS` trong solver |

### Màn sai thì Play và build phản ứng thế nào

| Tình huống | Bấm Play | Build |
|---|---|---|
| Một màn sai dữ liệu, sai JSON, thiếu `id`, sai tên file | Màn đó bị bỏ, Console có dòng vàng, các màn khác vẫn chơi | **Dừng** |
| Trùng `id` | **Huỷ Play** | **Dừng** |
| Không còn màn hợp lệ nào | **Huỷ Play** | **Dừng** |

### Đổi ghép 3 thành ghép 4 thì phải đụng những đâu

Trong luật chỉ là **một hằng số**, nhưng số 3 còn nằm ở dữ liệu, solver, test và chữ trên màn hình:

| Chỗ | Sửa gì | Quên thì sao |
|---|---|---|
| `HoldingBar.MatchCount` | 3 → 4. `Add`, kiểm `barSize` và `Validate()` đều dùng hằng này nên tự theo | |
| 5 file màn | Số xe mỗi màu phải chia hết cho 4, nên tổng số xe cũng vậy: 15, 21, 27, 39 phải đổi. Màn 1 có 12 xe nhưng 6/6 cũng sai, phải thành 4/8 hoặc tương tự | Hiện không màu nào chia hết cho 4, nên **cả 5 màn bị loại** và Play bị huỷ (dòng cuối bảng trên) |
| `level_solver.py` | `% 3` ở ba chỗ: `Level.__init__`, `solve`, `loss`; thêm `self.bar >= 3` và `range(3, 8)` trong `min_bar` | Solver báo số của luật cũ |
| `HoldingBarView.PopWhenReady` | `center` cộng 3 xe rồi chia `3f` → tính trung bình mọi xe trong `trio` | Không lỗi, cả 4 xe vẫn nổ, nhưng chụm lệch tâm |
| `GameSounds.Park` | Chỉ có tiếng cho xe 1 và xe 2; thêm tiếng cho xe 3 | Xe 3 kêu giống xe 2 |
| `GameSessionTests` | `SolverRules` (`% 3`), lời giải `SolverSolutions`, các test dùng thanh 3 chỗ (`HoldingBar` sẽ từ chối), `Matched.Count == 3` | Test đỏ |
| `LevelDataTests` | Các màn nhỏ có 3 xe và câu "not a multiple of 3" | Test đỏ |
| Chữ | Hint màn 1 "Collect 3 of one color!"; dòng "Match 3 cars of one color..." trên màn hình bắt đầu trong `Game.unity`; README | Hướng dẫn sai |

Độ khó cũng đổi: mỗi màu giờ giữ tới 3 xe trên thanh mà chưa nổ, nên thanh 7 chỗ chật hơn nhiều. Phải chạy lại solver và chỉnh màn, có thể tăng `barSize`.

**Thứ tự làm tại chỗ:** đổi hằng số → đổi `% 3` trong solver → sửa riêng màn 1 và chạy solver → bấm Play. Các màn chưa sửa bị bỏ qua kèm cảnh báo, nên có một màn đúng là demo được.
**Nếu được hỏi cách làm tốt hơn:** đặt `matchCount` trong JSON như `barSize`, solver đọc từ đó, và tính `center` theo số xe thật.

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Làm sao bạn biết 5 màn đều thắng được?**
   Gợi ý: solver in lời giải cho từng màn, và test C# chơi lại đúng lời giải đó tới `Won`.

2. **Bạn đo độ khó thế nào?**
   Gợi ý: hai bot, chơi bừa và chơi "tham", mỗi bot 2000 ván, xem tỉ lệ thua; thêm số lớp và thanh nhỏ nhất. Nói luôn: bot chỉ để so các màn với nhau, không thay người chơi thử.

3. **Vì sao không cần nhớ thanh chờ trong `seen`?**
   Gợi ý: nó suy ra được từ bãi. Hai đường đi tới cùng một bãi luôn có cùng số xe mỗi màu trên thanh, nên nhớ thêm không sai nhưng thừa, chỉ tốn bộ nhớ.

4. **Solver viết bằng Python, còn game C#. Không sợ lệch luật sao?**
   Gợi ý: có rủi ro đó, nên có test nối hai bên. Đổi lại sửa màn và chạy solver rất nhanh, không cần mở Unity. Bước tiếp theo có thể làm: solver C# dùng chính `GridBoard`.

5. **`unknown` khác `NO` thế nào?**
   Gợi ý: `NO` là đã thử hết mà không có; `unknown` là dừng vì quá giới hạn. Gộp hai cái lại là kết luận sai.
