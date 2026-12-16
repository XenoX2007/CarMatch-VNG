# 01. Logic lõi (Assets/Scripts/Core)

File: `Cell.cs`, `Direction.cs`, `Car.cs`, `GridBoard.cs`, `HoldingBar.cs`, `CarMatch.Core.asmdef`.
Commit: `8a3a48f` (viết lần đầu), `493c3e6` (sửa sau review: `GridBoard.Cars` trả về bản sao), `a11a684` (đổi mọi thông báo lỗi sang tiếng Anh, không đổi logic).

## 1. Mục đích

Đây là "bộ não" của game, viết bằng C# thuần, không dùng gì của Unity. Nó trả lời ba câu hỏi:
xe này chạm vào thì có chạy ra được không (và nếu không thì bị cái gì chặn), xe ra rồi thì xếp
vào thanh chờ ở chỗ nào và có ghép được 3 xe cùng màu không, và ván đang thắng, thua hay chơi tiếp.
Phần hình ảnh và animation (file 06) chỉ việc hỏi bộ não này rồi vẽ theo.

## 2. Luồng chạy

Lớp điều phối một ván là `GameSession` (file 04); phần nhận chạm và vẽ hình là `GameController`, `BoardView` (file 06).
Sơ đồ dưới tập trung vào cách các lớp lõi gọi nhau.

Khi vào màn:

1. `LevelLoader` nạp file JSON thành `LevelData` (xem file 02).
2. `LevelData.CreateBoard()` tạo các `Car` (Id = vị trí trong mảng `cars`) rồi gọi `new GridBoard(width, height, cars, obstacles)`.
   Hàm dựng này kiểm tra từng ô của từng xe: nằm trong lưới, không đè vật cản, không đè xe khác.
3. `LevelData.CreateHoldingBar()` gọi `new HoldingBar(barSize)`.

Khi người chơi chạm một xe:

```mermaid
sequenceDiagram
    participant P as Người chơi
    participant S as GameSession
    participant B as GridBoard
    participant H as HoldingBar
    P->>S: chạm vào xe
    S->>B: TryRemove(car, out removed)
    B->>B: CheckExit(car): đi từ đầu xe ra mép
    alt removed == false
        B-->>S: ExitCheck (Path, BlockingCar, BlockedAt)
        S-->>P: animation húc vào vật chặn rồi lùi lại
    else removed == true
        B-->>S: ExitCheck (Path tới mép), xe đã bị gỡ khỏi bãi
        S->>H: Add(car)
        H-->>S: HoldingAddResult (InsertIndex, Matched, IsFullAfter)
        S->>S: bãi trống và thanh trống? -> thắng
        S->>H: IsFull? -> thua (BarFull)
        S->>B: IsDeadlocked? -> thua (NoMoves)
    end
```

`GameSession.EvaluateEnd` xét theo thứ tự: bãi và thanh đều trống (thắng) → thanh đầy (thua) → bãi kẹt (thua). Chi tiết ở file 04.

## 3. Nguyên lý từng lớp

### `Cell` (struct chỉ đọc)
Một ô (X, Y). Y = 0 là hàng dưới cùng, giống file JSON, để không phải lật trục khi đọc dữ liệu.
- Dùng `struct` vì nó nhỏ (2 số int), tạo rất nhiều lần khi đi dọc đường ra; không tạo rác cho bộ thu gom bộ nhớ.
- Có `+` và `* k` để viết `Origin + step * i` cho gọn.
- Tự cài `Equals`/`GetHashCode` vì `Cell` được dùng làm khoá trong `Dictionary` và `HashSet`.
  Nếu để mặc định, `ValueType.Equals` phải boxing và có thể dùng reflection, còn `GetHashCode` mặc định có thể chỉ dựa vào một trường; tự viết thì nhanh và chắc chắn đúng.
- Lựa chọn bị loại: dùng `Vector2Int` của Unity. Bị loại vì lõi không được phụ thuộc Unity (xem asmdef).

### `Direction` + `DirectionExtensions`
- `ToOffset()`: Up = (0, +1), Down = (0, -1), Left = (-1, 0), Right = (+1, 0).
- `Parse("up")`: đọc chuỗi từ JSON, bỏ khoảng trắng, không phân biệt hoa thường. Chuỗi lạ thì ném `FormatException`
  có câu báo lỗi rõ ràng (`Invalid car direction: 'upp'. Use up/down/left/right.`).
- Lựa chọn bị loại: `Enum.Parse`. Nó chấp nhận cả số ("2") và báo lỗi khó hiểu hơn.

### `Car` (bất biến)
- Giữ `Id`, `Origin` (ô đuôi), `Length`, `Direction`, `Color`.
- `Head = Origin + hướng * (Length - 1)`: ô cuối là đầu xe. Ví dụ xe `(0,1) dài 2 hướng up` chiếm (0,1), (0,2), đầu ở (0,2).
- `Cells`: liệt kê các ô từ đuôi tới đầu bằng `yield return`, không lưu mảng.
- Vì sao bất biến: xe không bao giờ đổi chỗ trên bãi; nó chỉ có hai trạng thái "còn trên bãi" hoặc "đã ra".
  Không có hàm sửa vị trí thì không thể lỡ tay làm lệch bảng `_occupied` của `GridBoard`.
- Màu là `string`, không phải enum: thêm màu "pink" trong màn 6 không cần sửa code (đề bài yêu cầu dữ liệu tách khỏi code).
- Hàm dựng chặn `length < 1` và màu rỗng ngay từ đầu.

### `GridBoard`
Ba cấu trúc dữ liệu:
- `_occupied: Dictionary<Cell, Car>`: ô nào đang có xe nào. Hỏi "ô (2,3) có gì" mất O(1), không phải duyệt mọi xe.
- `_obstacles: HashSet<Cell>`: các ô vật cản.
- `_cars: Dictionary<int, Car>`: xe còn trên bãi theo Id.

Hàm quan trọng:
- **Hàm dựng**: kiểm tra mọi thứ một lần (ngoài lưới, đè nhau, trùng Id, vật cản khai báo hai lần) và ném `ArgumentException`.
  Nhờ vậy sau khi tạo xong, bãi luôn hợp lệ, các hàm khác không cần kiểm tra lại.
- **`CheckExit(car)`**: bắt đầu từ ô ngay trước đầu xe, bước từng ô theo hướng mũi tới khi ra khỏi lưới.
  Gặp vật cản thì dừng với `BlockedByObstacle = true`; gặp xe thì dừng với `BlockingCar = xe đó`; đi hết thì `CanExit = true`.
  Trả về cả `Path` (các ô trống đã đi qua) để phần hình ảnh làm animation "chạy ra" hoặc "húc rồi lùi lại" mà không phải tính lại.
- **`TryRemove(car, out removed)`**: gọi `CheckExit`, ra được thì xoá các ô của xe khỏi `_occupied` và xoá xe khỏi `_cars`.
  Gộp kiểm tra và gỡ làm một để không ai gỡ một xe đang bị chặn.
- **`GetMovableCars()`**: danh sách xe đang ra được (dùng cho nút gợi ý sau này).
- **`IsDeadlocked`**: còn xe nhưng không xe nào ra được. Dừng ngay khi thấy một xe ra được.
- **`Cars`**: trả về **bản sao** `new List<Car>(...)`. Trước review nó trả về `_cars.Values` (danh sách đang sống):
  nếu code khác vừa duyệt `Cars` vừa gọi `TryRemove` thì sẽ bị lỗi "Collection was modified".
- **`Contains(car)`**: so cả Id và `ReferenceEquals`, để một xe của ván cũ (cùng Id) không bị nhầm là xe của ván mới.

Lựa chọn bị loại:
- Mảng 2 chiều `Car[width, height]`: cũng được, nhưng phải tự kiểm tra biên khi truy cập; `Dictionary` gọn hơn với lưới nhỏ (5x5 đến khoảng 8x8).
- Cho xe trượt từng ô rồi dừng lại khi bị chặn (giống Rush Hour): sai luật. Luật ở đây là "ra hết hoặc không đi đâu cả", khớp `Tools/level_solver.py`.

### `HoldingBar`
- `_slots: List<Car>` có `Capacity = barSize` chỗ. `MatchCount = 3`.
- **`Add(car)`**:
  1. Tìm xe cùng màu cuối cùng trên thanh; chèn ngay sau nó. Chưa có màu đó thì thêm vào cuối.
     Nhờ vậy các xe cùng màu luôn nằm liền nhau.
  2. Đếm số xe cùng màu = `insert - firstSame + 1` (đúng vì nhóm màu liền nhau).
  3. Đủ 3 thì xoá 3 xe từ vị trí `insert - 2`; các xe bên phải tự dồn sang trái.
  4. Trả `HoldingAddResult`: `InsertIndex` (để animation biết xe bay vào ô nào), `Matched` và `MatchedStartIndex`
     (để animation biết 3 xe nào biến mất), `IsFullAfter` (thanh vẫn đầy **sau khi** đã xoá bộ ba = thua).
- Vì sao kiểm tra đầy **sau khi xoá**: nếu thanh 7 chỗ đang có 6 xe và xe thứ 7 tạo thành bộ ba, người chơi không thua. Khớp với solver: "còn lại >= barSize là thua".
- Thêm vào thanh đã đầy thì ném `InvalidOperationException`: đó là lỗi lập trình (lẽ ra ván đã kết thúc), không phải tình huống bình thường.
- Hàm dựng chặn `capacity < 3` vì thanh nhỏ hơn 3 không bao giờ ghép được.
- Lựa chọn bị loại: luôn thêm vào cuối rồi tìm 3 xe cùng màu bất kỳ. Khác với game gốc (xe tự xếp cạnh xe cùng màu) và khó làm animation.

### `CarMatch.Core.asmdef` với `noEngineReferences: true`
- Tách lõi thành một assembly riêng và **cấm** nó tham chiếu `UnityEngine`. Lỡ gõ `using UnityEngine;` trong thư mục Core là báo lỗi biên dịch ngay.
- Lợi ích: chạy và kiểm thử được bằng `dotnet` ngoài Unity (AI_LOG ghi đã tự kiểm bằng chương trình dotnet giải cả 5 màn);
  logic không dính vào khung hình hay MonoBehaviour; sửa phần hình ảnh không làm Unity biên dịch lại lõi.
- `autoReferenced: true` nên code trong `Assets/Scripts/Game` (assembly mặc định) dùng được `CarMatch.Core` mà không cần khai báo thêm.

## 4. Ví dụ chạy tay với level_01.json

Lưới 5x5, `barSize = 7`, không vật cản. Id xe = vị trí trong mảng:

| Id | Màu | Origin | Hướng | Các ô | Đầu xe |
|----|-----|--------|-------|-------|--------|
| 0 | red  | (0,1) | up    | (0,1) (0,2) | (0,2) |
| 1 | red  | (2,0) | up    | (2,0) (2,1) | (2,1) |
| 2 | blue | (1,3) | right | (1,3) (2,3) | (2,3) |
| 3 | red  | (4,0) | up    | (4,0) (4,1) | (4,1) |
| 4 | blue | (3,4) | left  | (3,4) (2,4) | (2,4) |
| 5 | blue | (3,1) | down  | (3,1) (3,0) | (3,0) |

Bãi lúc đầu (hàng trên cùng là y = 4; R = red, B = blue, số = Id):

```
y4:  .   .   B4  B4  .
y3:  .   B2  B2  .   .
y2:  R0  .   .   .   .
y1:  R0  .   R1  B5  R3
y0:  .   .   R1  B5  R3
     x0  x1  x2  x3  x4
```

Kết quả `CheckExit` lúc đầu: xe 0, 2, 3, 4, 5 ra được. Chỉ xe 1 bị chặn: đi từ (2,2) lên (2,3) thì gặp xe 2,
nên `CanExit = false`, `Path = [(2,2)]`, `BlockingCar = xe 2`, `BlockedAt = (2,3)`.
Nếu người chơi chạm xe 1 lúc này: bãi và thanh chờ không đổi, chỉ có animation húc.

Chạy theo lời giải của solver `red(0,1)^ blue(1,3)> red(4,0)^ blue(3,4)< red(2,0)^ blue(3,1)v`:

| Bước | Chạm | CheckExit (Path) | InsertIndex | Ghép | Thanh chờ sau bước | Xe còn trên bãi |
|------|------|------------------|-------------|------|--------------------|-----------------|
| 1 | xe 0 red (0,1) up | (0,3) (0,4) → ra | 0 | không | [R0] | 1 2 3 4 5 |
| 2 | xe 2 blue (1,3) right | (3,3) (4,3) → ra | 1 | không | [R0, B2] | 1 3 4 5 |
| 3 | xe 3 red (4,0) up | (4,2) (4,3) (4,4) → ra | 1 (chen sau R0, đẩy B2 sang phải) | không | [R0, R3, B2] | 1 4 5 |
| 4 | xe 4 blue (3,4) left | (1,4) (0,4) → ra | 3 | không | [R0, R3, B2, B4] | 1 5 |
| 5 | xe 1 red (2,0) up | (2,2) (2,3) (2,4) → ra (xe 2 và 4 đã đi) | 2 | R0 R3 R1, `MatchedStartIndex = 0` | [B2, B4] | 5 |
| 6 | xe 5 blue (3,1) down | rỗng (đầu xe (3,0) đã sát mép dưới) → ra | 2 | B2 B4 B5, `MatchedStartIndex = 0` | [] | (không còn) |

Sau bước 6: `IsFullAfter = false`, `board.IsEmpty = true` → **thắng**.
Thanh chờ đông nhất là 4 xe (bước 4), còn xa mới đầy 7, nên màn 1 không thể thua do thanh chờ
(solver cũng báo "thanh chờ tối thiểu 3/7, chơi bừa thua 0%"). Đây đúng là màn làm quen.

Bước 3 cho thấy luật "xếp cạnh xe cùng màu": R3 không vào cuối thanh mà chen vào ô 1, ngay sau R0.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|-----|-----------|
| Trục Y bị lật (JSON coi y = 0 là dưới, màn hình Unity cũng vậy, nhưng nhiều người quen y = 0 là trên) | `Cell` và tài liệu thống nhất y = 0 là hàng dưới, giống solver Python |
| Nhầm đầu xe với đuôi xe | `Head` là ô **cuối** theo hướng; ví dụ cụ thể ngay trong comment của `Car` |
| Dữ liệu màn có xe ra ngoài lưới hoặc đè nhau | Hàm dựng `GridBoard` ném `ArgumentException` có tên xe và ô bị lỗi |
| Duyệt danh sách xe rồi gỡ xe trong vòng lặp → "Collection was modified" | `Cars` trả về bản sao (sửa ở `493c3e6`) |
| Gỡ một xe đang bị chặn | Chỉ có `TryRemove`, luôn gọi `CheckExit` trước khi gỡ |
| Báo thua oan khi xe thứ 7 tạo bộ ba | `IsFullAfter` tính sau khi đã xoá bộ ba |
| Thêm xe vào thanh đã đầy | Ném `InvalidOperationException` để lộ lỗi ngay khi chạy thử |
| Lỡ dùng API Unity trong lõi | asmdef `noEngineReferences: true` báo lỗi biên dịch |
| Màu mới phải sửa code | Màu là `string`; solver cũng sửa ở `493c3e6` để đọc bảng màu từ chính màn chơi thay vì cố định 6 màu |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Vì sao tách logic ra khỏi Unity (asmdef không có engine)?**
   Gợi ý: kiểm thử được bằng dotnet, không cần mở Unity; logic khớp 1-1 với solver Python nên so kết quả được;
   phần hình ảnh thay đổi thoải mái mà không đụng luật chơi. Trình bày: "Mình đã giải cả 5 màn bằng chương trình dotnet dùng chính các lớp này."

2. **Kiểm tra một xe ra được mất bao lâu? Có cần tối ưu không?**
   Gợi ý: đi tối đa `max(width, height)` ô, mỗi ô tra `Dictionary` O(1). `IsDeadlocked` là O(số xe × cạnh lưới), với 20–30 xe trên lưới 8x8 là vài trăm phép tra, không đáng kể. Tối ưu sớm không có lợi.

3. **Nếu thanh chờ có 6/7 xe và xe mới tạo thành bộ ba thì sao?**
   Gợi ý: chèn vào thành 7, xoá 3 còn 4, `IsFullAfter = false`, chơi tiếp. Chỉ thua khi sau khi xoá vẫn còn 7.

4. **Vì sao `Car` bất biến và màu là string?**
   Gợi ý: xe không bao giờ đổi chỗ, chỉ "còn" hoặc "đã ra", nên không cần setter và không thể làm lệch `_occupied`.
   Màu là string để thêm màu ở màn mới chỉ cần sửa JSON (và bảng màu hiển thị), không sửa logic.

5. **Sửa nhanh: muốn ghép 4 xe thay vì 3 thì sửa ở đâu?**
   Gợi ý: đổi `HoldingBar.MatchCount`. Các chỗ khác đã dùng hằng này: `start = insert - (MatchCount - 1)`, kiểm tra capacity,
   `LevelData.Validate` (mỗi màu chia hết cho `MatchCount`). Nhưng phải sửa thêm số 3 trong `Tools/level_solver.py` (`x%3`) và dữ liệu các màn, vì màn hiện tại có số xe mỗi màu là bội của 3.
