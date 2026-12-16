# 01. Luật bãi xe và thanh chờ (Core)

File (đều trong `Assets/Scripts/Core/`): `Cell.cs`, `Car.cs`, `CarColors.cs`, `Garage.cs`, `GridBoard.cs`, `HoldingBar.cs`.
Luật hiện tại vào repo ở commit `33ec072`. Đặc tả: `Docs/LUAT_V3.md`.

Đọc tiếp: [02 nạp màn](02_level_loader.md), [03 sinh index](03_level_index_generator.md), [04 ván chơi và test](04_game_session.md),
[05 build WebGL](05_build_webgl.md), [06 hiển thị](06_choi_duoc_5_man.md), [07 solver và thiết kế màn](07_solver_va_thiet_ke_man.md), [08 âm thanh](08_am_thanh.md), [09 giao diện Bubble](09_ui_bubble.md).

## 1. Mục đích

Phần này trả lời các câu hỏi của luật chơi: xe nào ra được, chạy lối nào, garage nhả xe lúc nào, xe vào chỗ nào trên thanh chờ, khi nào ghép 3.
Nó là C# thuần, không biết gì về Unity (asmdef có `noEngineReferences: true`), nên luật không lẫn với hình và test được không cần mở scene.

### Vì sao bỏ luật mũi tên

Bản đầu cho mỗi xe một hướng cố định; xe chạy thẳng theo hướng đó. Sau đó Minh quay màn 8 của game gốc và xem lại từng giây:

| Bằng chứng | Kết luận |
|---|---|
| Giây 3: lấy xe xanh dương thì xe xanh lá ở **cột bên cạnh** mở mắt | Bãi là lưới, hở được sang ngang; không chia làn |
| Xe chạy theo lối trống, có rẽ, rồi mới ra đường | Cần một **lối trống ra đường**, không phải đường thẳng theo mũi tên |
| Giây 17: xe trước garage đi thì xe sau ló ra ngay, số 5 thành 4 | Garage nhả xe ngay khi ô trước cửa trống |
| Màn 72 (video YouTube): xe cạnh ô trống bị vây kín vẫn nhắm mắt | Ô trống phải thông ra đường mới tính |

Dòng cuối chỉ có một màn làm bằng chứng, nên nói là "quan sát được", đừng nói "chắc chắn". Bản này cũng làm gọn một điểm: cửa garage luôn quay xuống,
còn game gốc có thể quay nhiều hướng. Bản cuối của luật cũ nằm ở commit `d41d3ae`.

## 2. Luồng chạy

Khi vào màn, `LevelData.CreateBoard()` gọi `new GridBoard(...)`. Khi chạm, `GameSession.Tap` (file 04) gọi lần lượt các hàm dưới đây:

```mermaid
flowchart TD
    N["new GridBoard(...)"] --> R0["TryRelease từng garage<br/>(ô trước cửa có thể trống sẵn)"] --> M0["_distance = MeasureFromRoad()"]
    T["Chạm ô"] --> A["GetCarAt(cell)"] --> B{"CanExit(car)?"}
    B -- không --> C["Blocked: không đổi gì"]
    B -- có --> D["Take(car)"]
    D --> E["1. FindPath: lối ra"] --> F["2. xoá xe khỏi _cars"] --> G["3. garage có cửa ở ô đó nhả xe"] --> H["4. MeasureFromRoad lại"]
    H --> I["HoldingBar.Add(car)"] --> J{"đủ 3 cùng màu?"}
    J -- có --> K["xoá bộ ba, dồn trái"]
    J -- không --> L["giữ trên thanh"]
```

## 3. Nguyên lý

### `Cell`, `Car`, `CarColors`
- **`Cell`**: toạ độ (x, y). x tăng sang phải, y tăng lên trên, **y = 0 là hàng sát đường**. Là `readonly struct` có `Equals`/`GetHashCode` riêng,
  nên dùng làm khoá của `Dictionary` và `HashSet` được.
- **`Car`**: bất biến, có `Id`, `Color`, `Cell`; mỗi xe chiếm đúng một ô. Xe trong garage có `Cell` là **ô trước cửa**, nơi nó sẽ hiện ra,
  nên khi nhả xe không phải tạo xe mới hay đổi toạ độ. `Id` cho phần hiển thị biết hình nào ứng với xe nào.
- **`CarColors.FromLetter`**: đổi `'R'` thành `"red"`..., trả `null` nếu chữ đó không phải xe. Có 10 màu.

### `Garage`
Một hàng đợi (`Queue<Car>`): xe vào trước ra trước. `Door` là ô ngay bên dưới. `Release()` là `internal`, nên phần hiển thị không tự nhả xe được.
Bên ngoài chỉ đọc được `Count`, không có hàm nào cho xem màu xe kế tiếp: màu là thông tin ẩn.

### `GridBoard`: dữ liệu
- `_cars`: `Dictionary<Cell, Car>`, hỏi "ô này có xe nào" là ra ngay.
- `_walls`: `HashSet<Cell>`. `_garages`: danh sách.
- `_distance`: với mỗi **ô trống thông ra đường**, còn mấy bước nữa tới hàng y = 0. Ô không có trong bảng nghĩa là bị chắn hoặc bị vây kín.

### `MeasureFromRoad()`: BFS từ đường vào
BFS (loang theo chiều rộng) giống đổ nước từ đường vào bãi: nước vào các ô trống ở hàng y = 0 trước, rồi sang ô trống kề bên, cứ thế lan dần.
Nước không đi qua tường, garage hay xe (`IsFree`). Ô nào tới trước thì số bước nhỏ hơn, nên `_distance` chính là **khoảng cách ngắn nhất**.

- **Vì sao loang từ đường chứ không từ từng xe?** Một lần loang trả lời cho mọi xe. Tìm đường riêng từng xe thì đầu màn 5 có 30 xe trên bãi phải tìm 30 lần.
- **Vì sao BFS, không phải DFS?** DFS cũng biết xe nào ra được, nhưng không bảo đảm lối ngắn nhất. BFS cho cả hai.
- **Vì sao không dùng A\* hay Dijkstra?** Mỗi bước đều có giá bằng nhau nên BFS đã cho lối ngắn nhất; lưới lại nhỏ (màn 5 chỉ 7x6 ô).
- Tính lại toàn bộ sau mỗi nước đi. Cập nhật từng phần nhanh hơn nhưng dễ sai, mà ở đây không cần.

### `CanExit(car)`
Đúng nếu xe ở hàng y = 0, hoặc một trong 4 ô kề có trong `_distance`. Không cần tìm đường: có trong bảng nghĩa là đã có lối ra.

### `FindPath(car)`
Từ ô của xe, luôn bước sang ô kề có số nhỏ nhất, tới khi y = 0. Mỗi bước số này giảm nên không thể đi vòng tròn.
Nếu hai ô bằng nhau thì chọn theo thứ tự của `Neighbors`: xuống, trái, phải, lên (vì so sánh là `d < best`, ô đến trước được giữ).
`Path` không chứa ô của chính xe. Xe đã ở hàng y = 0 thì `Path` rỗng.

### `Take(car)`: vì sao đúng thứ tự này
1. **Tìm lối trước** khi đổi bãi: lúc này `_distance` còn đúng.
2. Xoá xe.
3. Garage có cửa ở **đúng ô vừa trống** nhả xe ngay. Lấy xe ở chỗ khác thì garage không phản ứng.
4. **Loang lại sau khi garage nhả**: nếu loang trước, ô trước cửa bị coi là trống và có xe được mở lối oan.

Hai hệ quả dùng được ở file 02 và 04:
- **Xe đã ra được thì mãi ra được.** Tường và garage không đổi, xe chỉ bớt đi, còn ô trước cửa garage được lấp ngay trong `Take`, nên vùng trống thông ra đường không bao giờ nhỏ lại.
- **Xe vừa được garage nhả ra luôn ra được ngay**, vì nó đứng đúng chỗ của chiếc xe vừa ra được.

`Take` ném `InvalidOperationException` nếu xe bị chặn hoặc không còn trên bãi. `GameSession` đã hỏi `CanExit` trước, nên lỗi này chỉ xảy ra khi code gọi sai.

### `HoldingBar.Add(car)`
- Chèn ngay **sau xe cùng màu cuối cùng**; chưa có thì thêm vào cuối. Vì thế xe cùng màu luôn đứng liền nhau.
- Đủ `MatchCount` (3) xe thì xoá cả ba. `InsertIndex` là vị trí **trước** khi xoá; `MatchedStartIndex` là chỗ bộ ba bắt đầu.
- Thanh đầy được xét **sau khi xoá**: xe thứ 7 mà hoàn thành bộ ba thì không thua.
- Thêm vào thanh đã đầy thì ném `"The holding bar is full."`, vì lẽ ra ván đã thua từ trước.

## 4. Ví dụ chạy tay với level_01.json

Bốn hàng trong JSON là `BRB`, `RBR`, `RRR`, `BBB`. Hàng cuối sát đường nên là y = 0. Số đi kèm là Id:

```
y3:  B0  R1  B2
y2:  R3  B4  R5
y1:  R6  R7  R8
y0:  B9  B10 B11
     x0  x1  x2
------- đường -------
```

Lúc đầu bãi kín, không có ô trống nên `_distance` **rỗng**. Chỉ ba xe hàng y = 0 ra được.

| Chạm | `Path` | `_distance` sau đó | Xe ra được sau đó | Thanh |
|---|---|---|---|---|
| (1,2) xe 4 | bị chặn | rỗng | (0,0) (1,0) (2,0) | trống |
| (2,0) xe 11 | rỗng | (2,0)=0 | (0,0) (1,0) **(2,1)** | B |
| (1,0) xe 10 | rỗng | thêm (1,0)=0 | (0,0) (1,1) (2,1) | B B |
| (0,0) xe 9 | rỗng | cả hàng y0 = 0 | (0,1) (1,1) (2,1) | B B B → nổ → trống |
| (2,1) xe 8 | (2,0) | thêm (2,1)=1 | (0,1) (1,1) (2,2) | R |

Xét kỹ dòng (2,1): trước khi lấy, xe 8 kề (2,0) có số 0, nên `CanExit` đúng. `FindPath` bước xuống (2,0), y = 0 nên dừng. Sau đó (2,1) trống và cách hàng sát đường 1 bước.
Các nước còn lại ở [file 04](04_game_session.md).

`level_01` không có lối rẽ và không có garage, nên thêm hai ví dụ:

**Đi vòng tường** (test `Path_GoesAroundWalls_ByTheShortestWay`), số là `_distance`, xe đỏ ở (0,2):
```
y2:  R  3  2
y1:  #  #  1
y0:  0  0  0
```
Xe đi theo 3, 2, 1, 0, tức là (1,2) (2,2) (2,1) (2,0).

**Garage ở `level_04`**: cửa là ô (1,2), bên trong 5 xe `RBYGG`. Chạm (1,0), (1,1), rồi (1,2): xe xanh lá ở (1,2) đi ra theo (1,1) (1,0), garage nhả ngay xe **đỏ** vào (1,2), số còn lại là 4.
Chạm (1,2) lần nữa thì xe đỏ đi, xe xanh dương ra, còn 3.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Ô trống bị vây kín vẫn mở lối cho xe bên cạnh | Loang từ đường vào, ô bị vây không bao giờ có trong `_distance`; test `EnclosedEmptyCell_DoesNotOpenItsNeighbors` |
| Xe chui qua garage đã hết xe | `IsFree` chặn mọi ô garage, không xét số xe; test `Garage_BlocksTheWay_EvenWhenEmpty` |
| Ô trước cửa trống từ đầu màn mà garage không nhả | Constructor gọi `TryRelease` cho từng garage; test `Garage_FillsEmptyDoor_AtStart` |
| Lấy xe ở chỗ khác mà garage cũng nhả | Chỉ xét garage có `Door == car.Cell`; test `TakingACarElsewhere_DoesNotTriggerGarage` |
| Loang trước khi garage nhả xe, mở lối oan | `MeasureFromRoad` là bước cuối của `Take` |
| Loang ra ngoài lưới hoặc lặp mãi | `IsFree` kiểm biên, `distance.ContainsKey` bỏ ô đã thăm |
| Xe thứ 7 hoàn thành bộ ba mà vẫn tính thua | Xoá bộ ba trước, xét đầy sau |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Làm sao biết xe nào ra được?**
   Gợi ý: BFS một lần từ đường vào qua các ô trống. Xe ở hàng sát đường, hoặc kề một ô đã loang tới, thì ra được. Một lần loang dùng cho mọi xe và cho luôn lối ngắn nhất.

2. **Vì sao không tìm đường từ mỗi xe, và vì sao BFS chứ không phải DFS?**
   Gợi ý: tìm từ mỗi xe là lặp lại cùng một việc. DFS không bảo đảm ngắn nhất; BFS bảo đảm vì mọi bước có giá bằng nhau.

3. **Trong `Take`, đổi bước garage nhả xe và bước loang cho nhau thì sao?**
   Gợi ý: ô trước cửa bị coi là trống, xe kề nó và xe sâu hơn có thể được báo ra được trong khi thật ra ô đó đã có xe. Kết quả là xe chạy xuyên xe khác.

4. **Độ phức tạp của một lần chạm?**
   Gợi ý: loang thăm mỗi ô nhiều nhất một lần, mỗi ô xét 4 hướng. `IsFree` duyệt thêm danh sách garage, nên khoảng số ô × số garage. Màn 5 có 42 ô và 3 garage: rất nhỏ.
   Nếu lưới lớn thì đổi garage sang `HashSet<Cell>`.

5. **Muốn garage quay được nhiều hướng thì sửa gì?**
   Gợi ý: cho `Garage` thêm hướng và tính `Door` theo hướng đó; `GridBoard` chỉ dùng `Door` nên luật nhả xe không đổi. Phải sửa thêm: định dạng JSON và phần tính `door` trong `LevelData.CreateBoard`,
   hình cửa trong `GarageView`, `level_solver.py` và `SolverRules` trong test (cả hai đang coi cửa là ô ngay bên dưới).
