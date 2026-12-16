# 02. Dữ liệu màn, Validate và nạp màn

File: `Assets/Scripts/Core/LevelData.cs`, `Assets/Scripts/Game/LevelLoader.cs`, `Assets/StreamingAssets/Levels/*.json`.
Định dạng màn và `Validate()` hiện tại vào repo ở `33ec072`. `LevelLoader` không đổi trong lần đó; các lần sửa trước đó là `493c3e6`, `359ba0c`, `8d18721` (sau review) và `a11a684` (đổi thông báo sang tiếng Anh).

## 1. Mục đích

Đề yêu cầu dữ liệu màn tách khỏi code. Mỗi màn là một file JSON, vẽ bãi xe bằng chữ. Phần này tải các file lúc game chạy, kiểm tra,
rồi dựng `GridBoard` và `HoldingBar` ([file 01](01_logic_core.md)). File hỏng thì bỏ qua và báo lỗi, các màn khác vẫn chơi được.

## 2. Luồng chạy

```mermaid
sequenceDiagram
    participant G as GameController (hoặc BootScreen)
    participant L as LevelLoader
    participant W as UnityWebRequest
    participant D as LevelData
    G->>L: await LoadAllAsync(ct)
    L->>W: tải index.json
    L->>W: gửi request cho MỌI file màn cùng lúc
    loop chờ lần lượt theo thứ tự index
        W-->>L: chữ JSON
        L->>D: Parse: FromJson, rồi Validate()
        alt không có lỗi
            L->>L: Levels.Add(level)
        else có lỗi
            L->>L: Fail(): Errors.Add + Debug.LogError
        end
    end
    L->>W: finally: Dispose mọi request
    L-->>G: LevelLoadResult (Levels, Errors)
    G->>D: new GameSession(level) → CreateBoard(), CreateHoldingBar()
```

## 3. Nguyên lý

### Định dạng màn

```json
{
  "id": 6,
  "name": "One Gate",
  "barSize": 7,
  "hint": "Plan ahead.",
  "rows": ["RGB#Y", "Y1GBR", "BGRYG", "#R#B#"],
  "garages": ["GRBGBR"]
}
```
- `rows`: nhìn sao viết vậy, hàng đầu ở trên, **hàng cuối sát đường**, mọi hàng dài bằng nhau.
- Xe: `R` red, `B` blue, `G` green, `Y` yellow, `P` purple, `O` orange, `K` pink, `C` cyan, `N` brown, `W` white. `#` tường, `.` trống, `1`–`9` garage.
- `garages`: chuỗi thứ nhất là xe trong garage `1`, chữ đầu ra trước. Không có garage thì bỏ trường này.
- `barSize` mặc định 7; `hint` không bắt buộc. Bỏ trường nào thì `JsonUtility` giữ giá trị gán sẵn khi khai báo.
- Viết thường và chèn dấu cách được (`"r b # g"`), vì `Clean` bỏ dấu cách và đổi sang chữ hoa.

Lựa chọn bị loại: danh sách xe có toạ độ (`{"x":0,"y":1,...}`) như bản cũ. Khó hình dung, dễ đặt hai xe chồng nhau. Với lưới chữ, mỗi ô chỉ có một ký tự nên **không thể** chồng.

### `CreateBoard()`
Đọc từng chữ. Hàng `r` trong JSON thành `y = height - 1 - r`, vì JSON đi từ trên xuống còn y tính từ đường lên.
`Id` đánh số xe trên bãi trước (theo thứ tự đọc), rồi tới xe từng garage. Dữ liệu sai thì ném `FormatException` có tiền tố `Level {id}:`.
Mỗi lần chơi gọi lại hàm này để có bãi mới; `LevelData` không bị thay đổi.

Các lỗi bắt được ở đây: `rows` rỗng, hàng dài ngắn khác nhau, chữ lạ, garage lặp, số garage và danh sách `garages` không khớp,
cửa garage nằm ngoài bãi hoặc bị tường/garage khác chặn.

### `Validate()` và vì sao màn không bao giờ kẹt
Trả về danh sách lỗi, rỗng là hợp lệ. Các bước:
1. `barSize >= 3`.
2. Thử `CreateBoard()`. Lỗi thì dừng ở đây và báo lỗi **đầu tiên** của cấu trúc (không báo mọi lỗi cấu trúc một lượt).
3. Phải có ít nhất một xe.
4. **Lấy dần mọi xe ra được**, không quan tâm thanh chờ. Còn sót xe thì báo `... car(s) can never reach the road, for example ...`.
5. Mỗi màu có số xe chia hết cho 3, **tính cả xe trong garage**.

**Vì sao bước 4 chứng minh được màn không kẹt, dù người chơi lấy theo thứ tự khác?** Vì xe đã ra được thì mãi ra được (file 01).
Giả sử người chơi bị kẹt: còn xe mà không xe nào ra được. Xét thứ tự mà bước 4 đã lấy, và chiếc **đầu tiên** trong thứ tự đó mà người chơi chưa lấy (còn trên bãi hoặc trong garage).
Mọi xe đứng trước nó đã đi hết, nên các ô trống lúc này ít nhất bằng lúc bước 4 lấy được nó, vậy nó phải ra được. Mâu thuẫn.
(Nếu chiếc đó còn trong garage thì xe đang đứng ở cửa phải là xe đứng trước nó trong hàng đợi, mà xe này cũng đứng trước nó trong thứ tự lấy, nên đã đi rồi. Lại mâu thuẫn.)

Cách hình dung nhanh để nói khi phỏng vấn: đi từ một xe bất kỳ theo lối chỉ né tường và garage ra tới đường; chiếc xe cuối cùng gặp trên lối đó không còn ai chắn, nên ra được.
Vậy **cách thua duy nhất là đầy thanh**.

`Validate()` không xét màn có **thắng được** không: đó là bài toán tìm kiếm, để `Tools/level_solver.py` làm lúc thiết kế ([file 07](07_solver_va_thiet_ke_man.md)).

### `LevelLoader`
- **`UnityWebRequest`, không `System.IO`**: trên WebGL, StreamingAssets là địa chỉ web. `GetUrl` giữ nguyên nếu đã có `://`, còn đường dẫn Windows thì đổi sang `file:///`.
- **`index.json`**: web không liệt kê được thư mục nên cần danh sách tên file, do [file 03](03_level_index_generator.md) sinh tự động.
- **Gửi cùng lúc, chờ theo thứ tự**: tải song song cho nhanh mà danh sách màn vẫn đúng thứ tự chơi.
- **Lỗi từng file chỉ bỏ file đó.** Lỗi ở `index.json` thì trả kết quả rỗng (`HasLevels = false`).
- **Huỷ**: `OperationCanceledException` luôn được ném tiếp, không bị coi là lỗi dữ liệu. `ct.Register(req.Abort, useSynchronizationContext: true)` đưa `Abort` về main thread,
  vì token có thể bị huỷ trên thread khác.
- **`finally`** giải phóng mọi request, kể cả khi bị huỷ giữa chừng.
- **`TrimStart('\uFEFF')`**: bỏ ký tự BOM mà một số trình soạn thảo thêm vào đầu file; `JsonUtility` không đọc được nó.
- **`Parse`**: JSON sai cú pháp thành `Invalid JSON: ...`; mọi lỗi của `Validate` nối bằng ` | `; thiếu `name` thì đặt `Level {id}`.
- `LoadLevelAsync` nạp một file lẻ và ném lỗi thay vì bỏ qua. Hiện game không gọi hàm này.

Lựa chọn bị loại: `Resources` hoặc ScriptableObject (phải build lại khi sửa màn, solver Python không đọc thẳng được); Newtonsoft (thêm package trong khi dữ liệu đơn giản).

## 4. Ví dụ chạy tay với level_01.json

1. `GetUrl("level_01.json")` → `file:///C:/.../StreamingAssets/Levels/level_01.json` trong Editor, hoặc `https://.../StreamingAssets/Levels/level_01.json` trên web.
2. `FromJson` cho `id = 1`, `name = "First Steps"`, `barSize = 7`, 4 chuỗi `rows`, `garages` rỗng.
3. `CreateBoard()`: `width = 3`, `height = 4`. Chữ đầu của hàng `r = 0` là `B` → xe 0 blue ở (0, 4-1-0) = (0,3). Chữ cuối của hàng `r = 3` là `B` → xe 11 blue ở (2,0). Tổng 12 xe.
4. `Validate()` bước 4, mỗi vòng lấy hết xe đang ra được:

| Vòng | Lấy các xe | Còn |
|---|---|---|
| 1 | hàng y0: 3 blue | 9 |
| 2 | hàng y1: 3 red | 6 |
| 3 | hàng y2: 2 red, 1 blue | 3 |
| 4 | hàng y3: 1 red, 2 blue | 0 |

   Bốn vòng, khớp cột `layers` = 4 của solver. Đếm màu: red 6, blue 6, đều chia hết cho 3. Danh sách lỗi rỗng, màn được thêm vào `Levels`.

Thử làm hỏng (các thông báo này lấy từ chạy `Validate()` thật):

| Sửa `rows` | Lỗi |
|---|---|
| hàng cuối thành `BB` | `Level 1: row 4 has 2 cells, row 1 has 3.` |
| hàng cuối thành `BXB` | `Level 1: unknown letter 'X' in row 4.` |
| hàng cuối thành `BBR` | `Level 1: 5 blue cars, not a multiple of 3.` và `Level 1: 7 red cars, not a multiple of 3.` |
| hàng hai thành `###` | `Level 1: 3 car(s) can never reach the road, for example Car#0 blue (0,3).` |

Khi bấm Play trong Editor, `LevelIndexGenerator` chạy trước và loại file hỏng khỏi index, nên Console hiện dòng **vàng** `[LevelIndexGenerator] Skipped level_01.json: invalid level data (...)`,
không phải dòng đỏ `[LevelLoader]`. Sửa lại file xong nhớ bấm Play lần nữa để index có đủ 5 màn.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Viết `rows` ngược, hàng sát đường lên đầu | Quy ước hàng cuối là đường; test `Rows_AreReadTopToBottom_LastRowIsTheRoad`. Viết ngược mà vẫn hợp lệ thì **không** bị báo, phải nhìn bằng mắt |
| Xe bị tường vây, màn không thể thắng | Bước 4 của `Validate` |
| Quên đếm xe trong garage khi chia 3 | `Validate` đếm cả; test `CarsInsideGarages_CountTowardMultiplesOfThree` |
| Garage ở hàng cuối hoặc cửa đâm vào tường | `garage {n} needs a free cell or a car below it.` |
| Một file hỏng làm mất mọi màn | `try/catch` riêng từng file |
| Màn sai thứ tự do tải song song | Chờ theo thứ tự index |
| Rò request, `Abort` ngoài main thread | `finally` Dispose; `useSynchronizationContext: true` |
| File có BOM | `TrimStart('\uFEFF')` |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Thêm màn 6 ngay bây giờ?**
   Gợi ý: tạo `Assets/StreamingAssets/Levels/level_06.json` (mẫu ở mục 3 đã chạy qua solver và `Validate()`, 21 xe); chạy `python Tools/level_solver.py Assets/StreamingAssets/Levels/level_06.json`;
   bấm Play; nhìn Console có dòng vàng không; bấm nút Menu, màn 6 phải có trong danh sách. Không sửa code. Muốn test tự động kiểm cả màn 6 thì thêm vào test, xem [file 04](04_game_session.md).

2. **Làm sao bạn chắc màn không bao giờ kẹt?**
   Gợi ý: nêu tính chất "xe đã ra được thì mãi ra được" rồi lập luận ở mục 3. Nên chỉ cần thử **một** thứ tự lấy xe là kết luận được cho mọi thứ tự.

3. **Vậy tại sao vẫn còn `LoseReason.NoMoves`?**
   Gợi ý: phòng khi `GameSession` được tạo từ dữ liệu chưa qua `Validate()`. Có test riêng `NoMoves_IsASafetyNet_ForUncheckedLevels`.

4. **Vì sao gửi request cùng lúc nhưng `await` lần lượt?**
   Gợi ý: tải song song nên tổng thời gian gần bằng file chậm nhất; chờ lần lượt để giữ thứ tự mà không phải sắp xếp lại.

5. **Vì sao `Validate` không kiểm tra giải được?**
   Gợi ý: kẹt hay không thì kiểm rất nhanh; thắng được hay không phụ thuộc thanh chờ, phải tìm kiếm nhiều trạng thái. Việc đó làm một lần lúc thiết kế bằng solver. Bước tiếp theo có thể làm: gọi solver khi build.
