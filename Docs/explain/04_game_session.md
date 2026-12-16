# 04. Một ván chơi (GameSession) và cách test

File: `Assets/Scripts/Core/GameSession.cs`; test trong `Assets/Tests/EditMode/`: `GameSessionTests.cs`, `GridBoardTests.cs`, `LevelDataTests.cs`, `TestLevels.cs`.
Phiên bản theo luật lưới + garage vào repo ở `33ec072`.

## 1. Mục đích

`GridBoard` biết xe nào ra được, `HoldingBar` biết ghép 3, nhưng chưa ai biết ván đã thắng hay thua. `GameSession` ghép hai phần đó thành một ván:
nhận ô người chơi chạm, áp luật theo đúng thứ tự, đổi trạng thái `Playing`/`Won`/`Lost`, rồi trả về `TapResult` chứa đủ dữ liệu để phần hiển thị diễn lại.
Nó không biết gì về hình hay thời gian.

## 2. Luồng chạy

`GameController.StartLevel` tạo `new GameSession(level)`; constructor gọi `Restart()` để dựng bãi và thanh. Sau đó mỗi lần chạm:

```mermaid
flowchart TD
    T["Tap(Cell cell)"] --> A{"State == Playing?"}
    A -- không --> I["Ignored"]
    A -- có --> B{"Board.GetCarAt(cell) có xe?"}
    B -- không --> N["NoCar"]
    B -- có --> C{"Board.CanExit(car)?"}
    C -- không --> K["Blocked: bãi, thanh, MoveCount giữ nguyên"]
    C -- có --> D["Board.Take(car)<br/>Path, Garage, Released"]
    D --> E["Bar.Add(car)<br/>InsertIndex, Matched"]
    E --> F["MoveCount++"] --> G["EvaluateEnd()"]
    G --> W{"bãi, garage, thanh đều hết xe?"}
    W -- có --> WON["Won"]
    W -- không --> L{"Bar.IsFull?"}
    L -- có --> LF["Lost / BarFull"]
    L -- không --> M{"không xe nào ra được?"}
    M -- có --> LN["Lost / NoMoves"]
    M -- không --> P["Playing"]
```

## 3. Nguyên lý

### `Tap(Cell cell)`: nhận ô, không nhận xe
Người chơi chạm vào một điểm, đổi điểm đó thành ô là đủ. `GameSession` tự hỏi bãi ô đó có xe nào, nên phần hiển thị không phải giữ danh sách xe để tra.
Chạm vào tường, ô trống, garage hay ngoài bãi đều ra `NoCar`.

### `TapResult`: dữ liệu để diễn lại
`Path` (các ô chạy qua), `Garage` và `Released` (garage nào vừa nhả xe nào), `InsertIndex`, `Matched`, `MatchedStartIndex`, `State`, `LoseReason`, `EndedGame`.
Các `set` là `internal`: code ngoài Core chỉ đọc được.
Lựa chọn bị loại: `GameSession` phát nhiều sự kiện (xe đi, garage nhả, ghép...). Trả về một kết quả thì thứ tự rõ ràng, và test chỉ cần so giá trị trả về.

### Thứ tự xét kết thúc trong `EvaluateEnd()`
1. **Thắng**: `Board.IsEmpty && Bar.IsEmpty`. `Board.IsEmpty` dựa vào `CarCount`, đã tính cả xe trong garage, nên không thắng oan khi trên bãi hết xe mà garage còn.
2. **Thua vì thanh đầy**: `Bar.IsFull`, xét sau khi `Bar.Add` đã xoá bộ ba.
3. **Thua vì hết nước** (`NoMoves`): lưới an toàn. Với màn đã qua `Validate()` thì không xảy ra ([file 02](02_level_loader.md)).

Với mọi `barSize >= 3`, thắng (thanh trống) và thanh đầy không thể cùng đúng, nên đổi chỗ 1 và 2 không đổi kết quả. Thứ tự quan trọng thật sự là **xoá bộ ba trước, xét đầy sau**,
và **thắng trước `NoMoves`**: bãi trống thì cũng "không xe nào ra được", xét `NoMoves` trước sẽ biến thắng thành thua.

### Những điểm khác
- Chạm xe bị chặn không tăng `MoveCount`: chạm nhầm không bị phạt.
- `Bar.Add` ném lỗi nếu thanh đầy, nhưng ở đây không thể xảy ra: thanh đầy thì lần chạm trước đã kết thúc ván.
- `Restart()` dựng lại từ `LevelData`, không cần nhớ trạng thái ban đầu. `GameController` hiện tạo `GameSession` mới thay vì gọi `Restart()`.
- `GameSession` không tự gọi `Validate()`: dữ liệu đã được kiểm ở `LevelIndexGenerator` và `LevelLoader`.

### Test: không lấy code kiểm chính nó
Nếu test tính kết quả mong đợi bằng `GridBoard`, một lỗi trong `GridBoard` làm cả hai phía sai giống nhau và test vẫn xanh. Vì vậy `GameSessionTests` có lớp riêng **`SolverRules`**,
chép lại luật của `Tools/level_solver.py` theo cách khác:

| | Code game | `SolverRules` |
|---|---|---|
| Bãi | `Dictionary<Cell, Car>` | một chuỗi ký tự phẳng |
| Loang | BFS bằng `Queue`, có khoảng cách | DFS bằng `Stack`, chỉ cần biết tới được hay không |
| Thanh chờ | danh sách có thứ tự | số đếm mỗi màu, lấy dư cho 3 |

- **`RandomTaps_MatchSolverRules_UntilGameEnds`**: mỗi màn 200 ván, chạm **bừa vào ô bất kỳ** (cả tường, ô trống). Sau mỗi lần chạm so: kết quả chạm, trạng thái ván, lý do thua, số xe trên thanh.
  Test còn đòi màn 1 không thua ván nào và màn 3 trở lên thua hơn 100/200 ván.
- **`SolverSolution_Wins`**: chơi đúng lời giải do solver Python in ra; mọi lần chạm phải là `Exited` và cuối cùng phải `Won`.
- Hai cách này bổ sung nhau: lời giải nối với **file Python thật** (kết quả được chép vào `SolverSolutions`), còn chơi bừa phủ nhiều trạng thái.

**Giới hạn, nói cho đúng:** test không chạy file Python. `SolverRules` do cùng người viết theo cùng đặc tả, nên nếu **hiểu sai luật** thì cả hai cùng sai; nó chỉ bắt lỗi viết code.
Nó cũng không so `Path` và `InsertIndex`; các giá trị đó có test riêng trong `GridBoardTests` và `ThirdCar_ReturnsMatchAndGarageData`.

Đếm trong file: `GameSessionTests` 22 trường hợp, `GridBoardTests` 10, `LevelDataTests` 21, tổng **53**. Chạy: `Window > General > Test Runner > EditMode > Run All`.

## 4. Ví dụ chạy tay với level_01.json

Theo lời giải của solver. Bốn nước đầu và sơ đồ Id ở [file 01](01_logic_core.md). Bảng này lấy từ chạy code Core thật:

| # | Chạm | Xe | `Path` | `InsertIndex` | `Matched` | Thanh sau đó |
|---|---|---|---|---|---|---|
| 1 | (2,0) | 11 B | rỗng | 0 | | B |
| 2 | (1,0) | 10 B | rỗng | 1 | | B B |
| 3 | (0,0) | 9 B | rỗng | 2 | 11, 10, 9 | trống |
| 4 | (2,1) | 8 R | (2,0) | 0 | | R |
| 5 | (1,1) | 7 R | (1,0) | 1 | | R R |
| 6 | (0,1) | 6 R | (0,0) | 2 | 8, 7, 6 | trống |
| 7 | (2,2) | 5 R | (2,1) (2,0) | 0 | | R |
| 8 | (0,2) | 3 R | (0,1) (0,0) | 1 | | R R |
| 9 | (1,2) | 4 B | (1,1) (1,0) | 2 | | R R B |
| 10 | (1,3) | 1 R | (1,2) (1,1) (1,0) | **2** | 5, 3, 1 | B |
| 11 | (2,3) | 2 B | (2,2) (2,1) (2,0) | 1 | | B B |
| 12 | (0,3) | 0 B | (0,2) (0,1) (0,0) | 2 | 4, 2, 0 | trống → **Won** |

- Nước 10: thanh đang R R B, xe đỏ chèn vào vị trí 2 (sau xe đỏ cuối), đẩy B sang vị trí 3, rồi bộ ba đỏ ở vị trí 0–2 bị xoá (`MatchedStartIndex = 0`).
- Nước 12: `Board.IsEmpty` và `Bar.IsEmpty` đều đúng → `Won`, `EndedGame = true`, `MoveCount = 12`.
- Thử chạm (1,2) ngay lúc đầu: `Blocked`, `MoveCount` vẫn 0.

Vì sao màn 1 không thể thua: chỉ có hai màu, mỗi màu giữ tối đa 2 xe trên thanh (đủ 3 là xoá), nên thanh nhiều nhất 4 xe, nhỏ hơn 7.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Thanh đủ 7 nhưng vừa ghép xong mà vẫn thua | Xoá bộ ba trong `Add` trước khi xét; test `MatchIsRemoved_BeforeCheckingFullBar` |
| Thắng khi garage còn xe | `CarCount` tính cả garage; test `NotWon_UntilGarageIsEmptyToo` |
| Chạm tiếp sau khi ván kết thúc | `Ignored`, `EndedGame = false` nên bảng kết quả không hiện hai lần; test `TapsAfterTheEnd_AreIgnored` |
| Chạm xe bị chặn làm đổi trạng thái | Trả về trước khi gọi `Take`; test `BlockedTap_ChangesNothing` |
| Chơi lại còn sót trạng thái cũ | Dựng lại tất cả; test `Restart_ReturnsToInitialState` so bãi, garage, rồi chơi lại tới thắng |
| Đổi màn mà quên đổi lời giải trong test | `SolverSolution_Wins` báo đỏ: chạy lại solver rồi chép lời giải mới |

### Nếu phỏng vấn nhờ sửa nhanh

| Yêu cầu | Sửa |
|---|---|
| Thanh chờ ngắn hơn | `barSize` trong JSON, rồi chạy lại solver (cột `min bar` cho biết nhỏ nhất solver tìm được) |
| Test cả màn 6 | Thêm `"level_06.json"` vào `TestLevels.Files` **và** lời giải vào `SolverSolutions`. Thiếu lời giải thì `Solution(file)` ném `KeyNotFoundException`. Màn 6 có `id >= 3` nên còn phải thua hơn 100/200 ván chơi bừa |
| `rows` có dấu cách hoặc chữ thường | Game và solver đọc được, nhưng `SolverRules` đọc thẳng `level.rows`: có dấu cách thì lệch ô, lẫn hoa với thường thì coi là hai màu, nên test báo đỏ oan. Viết hoa, liền nhau cho màn thật |
| Ghép 4 thay vì 3 | Một hằng số trong Core, nhưng kéo theo solver, test và cả 5 màn. Danh sách đầy đủ ở mục 5 của [file 07](07_solver_va_thiet_ke_man.md) |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Ván thua khi nào, và xét theo thứ tự nào?**
   Gợi ý: thêm xe, xoá bộ ba, xét thắng, xét thanh đầy, cuối cùng là `NoMoves`. Nêu ví dụ xe thứ 7 hoàn thành bộ ba: không thua.

2. **Vì sao test viết lại luật thay vì dùng luôn `GridBoard`?**
   Gợi ý: để không lấy code kiểm chính nó. Hai cách viết khác nhau (BFS/DFS, danh sách/số đếm) ít có cùng một lỗi. Nói luôn giới hạn: hiểu sai luật thì không bắt được.

3. **Vì sao `Tap` trả `TapResult` mà không gọi thẳng sang phần hình?**
   Gợi ý: luật không phụ thuộc Unity, test không cần scene, và người chơi chạm tiếp được khi hình cũ còn đang diễn ([file 06](06_choi_duoc_5_man.md)).

4. **`NoMoves` không bao giờ xảy ra, sao không xoá?**
   Gợi ý: không xảy ra **với màn đã kiểm**. `GameSession` nhận cả dữ liệu chưa kiểm; thiếu nó thì ván treo mãi ở `Playing`. Giá rất nhỏ: một lần đếm xe ra được.

5. **Muốn thêm nút Undo thì làm thế nào?**
   Gợi ý: đơn giản nhất là lưu danh sách ô đã chạm, rồi `Restart()` và `Tap` lại trừ nước cuối. Luật không có ngẫu nhiên nên chơi lại cho đúng trạng thái cũ. Phần hình thì tạo `BoardView` mới;
   `BoardView.Build` hiện chưa vẽ xe có sẵn trên thanh, nên phải thêm phần đó.
