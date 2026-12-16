# 02. Nạp màn chơi (LevelData, LevelLoader, index.json)

File: `Assets/Scripts/Core/LevelData.cs`, `Assets/Scripts/Game/LevelLoader.cs`, `Assets/StreamingAssets/Levels/index.json`.
Commit: `6d8df65` (viết lần đầu), `493c3e6` (sửa sau review), `359ba0c` (chỉ sửa comment: index.json là file sinh tự động), `8d18721` (thay ký tự BOM viết thẳng trong `TrimStart` bằng `'\uFEFF'`). `4f05e01` thêm bước bóc lớp vào `LevelData.Validate()`. `a11a684` đổi mọi thông báo và tên màn sang tiếng Anh. `7df3e0a` thêm trường `hint` và `NormalizeColor`.

## 1. Mục đích

Đề bài yêu cầu dữ liệu màn tách khỏi code: thêm màn 6 mà không sửa code. Vì vậy mỗi màn là một file JSON trong
`StreamingAssets/Levels`. Phần này đọc các file đó lúc game chạy, kiểm tra dữ liệu có hợp lệ không, và biến chúng thành
`LevelData` để tạo `GridBoard` + `HoldingBar` (file 01). File nào hỏng thì bỏ qua và báo lỗi, các màn khác vẫn chơi được.
Nó dùng `UnityWebRequest` vì trên bản WebGL, StreamingAssets là một địa chỉ web, không phải thư mục để đọc bằng `File`.

## 2. Luồng chạy

Lúc game khởi động, `GameController.Start()` (file 06) gọi `await LevelLoader.LoadAllAsync(destroyCancellationToken)`. Scene kiểm tra `Boot` (file 05) cũng gọi đúng hàm này.

```mermaid
sequenceDiagram
    participant G as GameController
    participant L as LevelLoader
    participant W as UnityWebRequest
    participant D as LevelData
    G->>L: LoadAllAsync(ct)
    L->>L: GetUrl("index.json")
    L->>W: GetTextAsync -> AwaitRequest
    W-->>L: chữ trong index.json
    L->>L: JsonUtility.FromJson<LevelIndex>
    loop mỗi tên file trong "levels"
        L->>W: UnityWebRequest.Get(url).SendWebRequest() (gửi hết cùng lúc)
    end
    loop lần lượt theo thứ tự index
        L->>W: AwaitRequest(req, op, ct)
        W-->>L: chữ trong level_XX.json
        L->>L: Parse(file, text)
        L->>D: JsonUtility.FromJson<LevelData>, rồi Validate()
        D->>D: CreateBoard() thử dựng bãi + đếm xe mỗi màu
        alt hợp lệ
            L->>L: result.Levels.Add(level)
        else lỗi
            L->>L: Fail(): result.Errors.Add + Debug.LogError
        end
    end
    L->>W: finally: Dispose mọi request
    L-->>G: LevelLoadResult (Levels, Errors)
    G->>D: new GameSession(levels[i]) khi vào màn i, trong đó gọi CreateBoard() và CreateHoldingBar()
```

Các bước bằng lời:
1. Đọc `index.json` để biết có những file màn nào, theo thứ tự nào.
2. Gửi request cho **mọi** file cùng lúc (nhanh hơn trên web: các file tải song song).
3. Chờ từng request **theo thứ tự trong index**, nên danh sách màn trả về luôn đúng thứ tự chơi dù file nào tải xong trước.
4. Mỗi file: đọc JSON → `Validate()` → hợp lệ thì thêm vào `Levels`, không thì ghi vào `Errors`.
5. Cuối cùng giải phóng mọi request (khối `finally`), kể cả khi bị huỷ giữa chừng.

## 3. Nguyên lý

### `LevelData`, `CarData`, `CellData`, `LevelIndex` (trong Core)
- Là "khuôn" khớp 1-1 với JSON. Trường `public` và `[Serializable]` vì `JsonUtility` của Unity chỉ đọc kiểu đó.
- Đặt trong Core (không phụ thuộc Unity) vì `[Serializable]` là của `System`, nên vẫn kiểm thử được bằng dotnet.
- Giá trị mặc định: `barSize = 7`, `length = 2`, mảng rỗng thay vì null. Đã thử trong Editor: JSON thiếu `barSize` thì ra 7,
  một phần tử trong mảng `cars` thiếu `length` thì xe đó vẫn dài 2. Nghĩa là giá trị gán sẵn khi khai báo trường vẫn có tác dụng
  với `JsonUtility`, kể cả cho phần tử trong mảng. Nhờ vậy file màn có thể bỏ `"length": 2` cho gọn.
- **`hint`** (không bắt buộc, mặc định chuỗi rỗng): câu hướng dẫn hiện dưới tên màn. Hiện chỉ `level_01.json` có. Để trong JSON thì viết hướng dẫn cho màn mới không phải sửa code.
- **`NormalizeColor`**: bỏ khoảng trắng hai đầu và đổi sang chữ thường, nên `"Red"`, `" red"`, `"red"` là một màu. Nếu không, ba xe nhìn giống hệt nhau
  (bảng màu hiển thị cũng bỏ qua hoa thường) mà không ghép được. Dùng ở cả `CreateBoard()` (để ghép đúng) và `Validate()` (để đếm đúng);
  `Tools/level_solver.py` cũng làm `.strip().lower()`. Lỗi này do review tìm ra, sửa ở `7df3e0a`, có test `ColorNames_IgnoreCaseAndSpaces`.
- **`CreateBoard()`**: đổi `CarData` thành `Car` (Id = vị trí trong mảng), đổi `dir` bằng `DirectionExtensions.Parse`, màu qua `NormalizeColor`, rồi `new GridBoard(...)`.
  Mọi lỗi (`ArgumentException` từ `Car`/`GridBoard`, `FormatException` từ `Parse` hoặc xe null) được bọc lại thành **một loại**
  `FormatException` có tiền tố `"Level {id}: ..."`. Trước review, lỗi hướng xe sai (`FormatException`) không được bọc nên thiếu số màn,
  và chỗ gọi phải bắt hai loại lỗi.
- Mỗi lần chơi lại gọi lại `CreateBoard()` để có bãi mới tinh; `LevelData` không bị thay đổi khi chơi.
- **`Validate()`**: trả về **danh sách** lỗi thay vì ném lỗi đầu tiên, để người làm màn thấy hết lỗi một lần. Kiểm tra 5 điều, theo thứ tự:
  1. Có ít nhất một xe (`The level has no cars.`).
  2. `barSize >= 3` (`barSize = 2, must be >= 3.`).
  3. Dựng thử bãi bằng `CreateBoard()`: bắt mọi lỗi hướng xe, xe ra ngoài lưới, xe chồng nhau hoặc đè vật cản, kích thước lưới sai.
  4. **Bóc lớp** (thêm ở commit `4f05e01`, chỉ chạy khi bước 3 dựng được bãi): lặp lại "gỡ mọi xe đang ra được" tới khi không gỡ được nữa, bỏ qua thanh chờ.
     Còn sót xe thì báo `Level {id}: N car(s) can never exit (blocked by an obstacle or in a blocking cycle): Car#...; Car#....`
     Ví dụ: xe có vật cản trên đường ra, hoặc hai xe nhìn thẳng vào nhau. Cách làm giống `layers()` của solver; chi tiết ở file 04.
  5. **Mỗi màu có số xe chia hết cho 3**, đếm theo tên màu đã chuẩn hoá (nếu không, sẽ luôn còn xe thừa trên thanh chờ và màn không bao giờ thắng được).

  Không kiểm tra "thắng được với số ô thanh chờ đã cho hay không": đó là bài toán tìm kiếm trên mọi thứ tự chạm, tốn thời gian,
  để `Tools/level_solver.py` làm lúc thiết kế màn. Bóc lớp chỉ bảo đảm không có xe kẹt vĩnh viễn.

### `LevelLoader` (trong Game, được dùng API Unity)
- **`GetUrl(file)`**: ghép `Application.streamingAssetsPath + "/Levels/" + file`. Trên WebGL/Android đường dẫn đã là URL (`http://`, `jar:file://`)
  thì giữ nguyên; trên Editor/Windows là đường dẫn thường thì đổi thành `file:///...` bằng `new Uri(path).AbsoluteUri` để `UnityWebRequest` hiểu.
- **Vì sao cần `index.json`**: trên web không thể "liệt kê thư mục", trình duyệt chỉ tải được file khi biết tên. Nên phải có một file danh sách.
  File này do `LevelIndexGenerator` sinh tự động (file 03), không sửa tay.
- **`LoadAllAsync`**: dùng `Awaitable` (kiểu async của Unity 6) thay cho coroutine, để viết tuần tự dễ đọc, trả giá trị trực tiếp và bắt lỗi bằng `try/catch`.
  - Lỗi đọc `index.json` hoặc index rỗng: ghi lỗi, trả kết quả rỗng (`HasLevels = false`) để `GameController` hiện "No playable levels.".
  - Lỗi từng file: chỉ bỏ file đó.
  - `OperationCanceledException` luôn được ném tiếp (không bị nuốt) để người gọi biết là bị huỷ chứ không phải lỗi dữ liệu.
  - Tạo request nằm **trong** `try`, và mỗi request có `try/catch` riêng: nếu một tên file lạ làm `GetUrl` hoặc `SendWebRequest` ném lỗi,
    request đó được `Dispose` ngay, các request đã tạo vẫn được `Dispose` trong `finally`. Trước review, vòng tạo request nằm ngoài `try`
    nên một tên file lạ làm rò các request đã gửi.
- **`AwaitRequest`**: `ct.Register(req.Abort, useSynchronizationContext: true)`. Nếu token bị huỷ (ví dụ `CancelAfter` hết giờ, chạy trên thread pool),
  `Abort` được đưa về main thread mới chạy, vì API Unity chỉ được gọi trên main thread. Trước review thiếu tham số này.
  Sau đó: huỷ thì ném `OperationCanceledException`, request thất bại thì ném lỗi kèm URL, thành công thì trả chữ đã bỏ ký tự BOM
  (file lưu "UTF-8 with BOM" từ Notepad sẽ có ký tự này ở đầu, `JsonUtility` không đọc được).
- **`Parse`**: `JsonUtility.FromJson` ném `ArgumentException` khi JSON sai cú pháp → bọc thành `FormatException("Invalid JSON: ...")`.
  Sau đó gọi `Validate()`, nối mọi lỗi bằng `" | "`. Thiếu `name` thì tự đặt `"Level {id}"`.
- `LoadLevelAsync(file)`: nạp một file lẻ (dùng khi test một màn), ném lỗi thay vì bỏ qua.

Lựa chọn bị loại:
- `File.ReadAllText` / `Directory.GetFiles` lúc chạy: không chạy trên WebGL.
- `Resources.Load<TextAsset>` hoặc ScriptableObject: chạy được trên WebGL, nhưng dữ liệu bị đóng gói vào build; muốn sửa màn phải build lại
  và khó chạy solver Python trên cùng file. JSON trong StreamingAssets là file thường, solver đọc thẳng được.
- Thư viện JSON khác (Newtonsoft): mạnh hơn nhưng thêm package; định dạng màn đơn giản nên `JsonUtility` đủ dùng.
- Tải tuần tự từng file: đơn giản hơn nhưng chậm trên web (mỗi file một vòng chờ mạng).

## 4. Ví dụ chạy tay với level_01.json

`index.json` hiện tại liệt kê `level_01.json` tới `level_05.json`. Xét riêng `level_01.json`:

1. `GetUrl("level_01.json")` trên Editor Windows ra dạng `file:///C:/Users/.../Assets/StreamingAssets/Levels/level_01.json`;
   trên WebGL ra dạng `https://<trang game>/StreamingAssets/Levels/level_01.json`.
2. Tải về được chữ JSON. `JsonUtility.FromJson<LevelData>` cho: `id = 1`, `name = "First Steps"`, `width = 5`, `height = 5`, `barSize = 7`,
   `hint = "Tap a car to drive it out. Match 3 of a color. Don't fill the bar!"`, 6 phần tử `cars`, `obstacles` rỗng.
3. `Validate()`:
   - Có 6 xe: đạt. `barSize = 7 >= 3`: đạt.
   - `CreateBoard()` tạo 6 xe Id 0..5. Ví dụ xe 4 `{x:3, y:4, dir:"left"}` chiếm (3,4) và (2,4), cả hai nằm trong lưới 5x5;
     không xe nào đè nhau (bảng các ô ở file 01). Đạt.
   - Đếm màu: red có 3 xe (Id 0, 1, 3), blue có 3 xe (Id 2, 4, 5). 3 % 3 = 0: đạt.
   - Danh sách lỗi rỗng.
4. `name` đã có nên giữ nguyên. Màn được thêm vào `result.Levels` ở vị trí 0.

Thử làm hỏng để thấy lỗi (nhớ khôi phục file sau khi thử). Lưu ý quan trọng khi demo trong Editor: bấm Play thì
`LevelIndexGenerator` (file 03) chạy **trước**, gọi cùng `Validate()`, và loại file hỏng khỏi `index.json`. Vì vậy Console chỉ hiện
**cảnh báo vàng của generator**, còn `LevelLoader` hoàn toàn không đọc file đó (không có dòng đỏ `[LevelLoader]`):
- Đổi xe đầu thành `"dir": "upp"` → `Parse` ném `FormatException`, `CreateBoard` bọc lại thành lỗi có số màn. Console:
  `[LevelIndexGenerator] Skipped level_01.json: invalid level data (Level 1: Invalid car direction: 'upp'. Use up/down/left/right.)`
  Game chạy với 4 màn còn lại.
- Đổi xe 4 thành `"x": 4` → xe chiếm (4,4) và (3,4), không ra ngoài lưới, không đè xe nào, nên vẫn hợp lệ (chỉ là màn khác đi).
  Đổi thành `"x": 5` → ô (5,4) nằm ngoài lưới 5x5 → Console:
  `[LevelIndexGenerator] Skipped level_01.json: invalid level data (Level 1: Car#4 blue (5,4) Left len 2 has cell (5,4) outside the 5x5 grid.)`
- Xoá một xe blue → Console:
  `[LevelIndexGenerator] Skipped level_01.json: invalid level data (Color 'blue' has 2 cars, not a multiple of 3.)`

Sau mỗi lần thử như trên, `index.json` bị ghi lại còn 4 màn (git báo file đổi). Khôi phục `level_01.json` xong phải **bấm Play lại**
hoặc chạy `Tools/Regenerate Level Index` để index về đủ 5 màn như cũ.

Dòng đỏ `[LevelLoader] Skipped level_01.json: ...` (nội dung sau dấu hai chấm giống phần trong ngoặc ở trên) chỉ xuất hiện khi index **vẫn liệt kê**
file hỏng: ví dụ sửa file trực tiếp trên server của bản WebGL. Còn khi nạp file lẻ bằng `LoadLevelAsync`, lỗi được ném ra (`FormatException`) thay vì in dòng này.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|-----|-----------|
| Dùng `File.ReadAllText` → chạy trong Editor nhưng bản WebGL không có màn | Chỉ dùng `UnityWebRequest` + `GetUrl` |
| Đường dẫn Windows `C:\...` đưa thẳng vào `UnityWebRequest` | `GetUrl` đổi sang `file:///` |
| File lưu dạng UTF-8 có BOM → `JsonUtility` báo lỗi | `TrimStart` bỏ ký tự BOM |
| Một file hỏng làm cả game không có màn nào | Lỗi từng file chỉ bỏ file đó; `Errors` liệt kê lý do |
| Màn tải xong sai thứ tự vì tải song song | Gửi song song nhưng chờ theo thứ tự index |
| Rò `UnityWebRequest` (không giải phóng request) | `finally` Dispose tất cả; request lỗi lúc tạo được Dispose ngay (sửa ở `493c3e6`) |
| Huỷ từ thread khác gọi `Abort` ngoài main thread | `useSynchronizationContext: true` (sửa ở `493c3e6`) |
| Lỗi hướng xe không có số màn, chỗ gọi phải bắt nhiều loại lỗi | `CreateBoard` bọc mọi lỗi thành `FormatException("Level {id}: ...")` (sửa ở `493c3e6`) |
| Số xe mỗi màu không chia hết cho 3 → màn không thể thắng | `Validate` báo lỗi |
| Gõ `"Red"` ở một xe và `"red"` ở xe khác → nhìn giống nhau mà không ghép | `NormalizeColor` (sửa ở `7df3e0a`) |
| Có xe không bao giờ ra được (vật cản chắn, hai xe đối đầu) → màn không thể thắng | Bước bóc lớp trong `Validate` báo lỗi (commit `4f05e01`) |
| Nuốt mất việc huỷ, tưởng là lỗi dữ liệu | `catch (OperationCanceledException) { throw; }` đứng trước `catch (Exception)` |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Thêm màn 6 thì làm gì? (có thể bị yêu cầu làm tại chỗ)**
   Gợi ý: chép `level_05.json` thành `level_06.json`, sửa `"id": 6`, `name`, xe; chạy
   `python Tools/level_solver.py Assets/StreamingAssets/Levels/level_06.json` để chắc chắn giải được; bấm Play.
   `LevelIndexGenerator` tự thêm file vào `index.json`, `LevelLoader` nạp nó, không sửa dòng code nào. Nhớ: tên phải dạng `level_*.json`, id không trùng,
   mỗi màu bội số của 3. Nếu dữ liệu sai, Console báo rõ dòng `Skipped level_06.json: ...`.
   **Mẹo cho buổi phỏng vấn:** thêm màn xong, bấm Play rồi nhìn ngay Console xem có dòng vàng `[LevelIndexGenerator]` không.
   Lúc Play, file sai tên, JSON hỏng hay dữ liệu sai chỉ hiện cảnh báo vàng, Play vẫn chạy với các màn còn lại (có chủ ý: một file lỗi không chặn
   việc thử các màn khác). Nên nếu không nhìn Console, bạn sẽ chỉ thấy "màn 6 không có" mà không biết vì sao.
   File mẫu màn 6 đã chạy qua solver có sẵn ở cuối mục 5 của file 06.

2. **Vì sao không đọc file bằng `System.IO`?**
   Gợi ý: trên WebGL, StreamingAssets là thư mục trên máy chủ web; trình duyệt chỉ tải được qua HTTP. `UnityWebRequest` chạy được trên mọi nền tảng.
   Cũng vì thế phải có `index.json`: web không liệt kê được thư mục.

3. **Vì sao gửi mọi request cùng lúc nhưng lại `await` lần lượt?**
   Gợi ý: gửi cùng lúc để tải song song (nhanh); chờ theo thứ tự để danh sách màn đúng thứ tự chơi mà không cần sắp xếp lại.
   Tổng thời gian xấp xỉ bằng file chậm nhất, không phải tổng các file.

4. **`CancellationToken` và `useSynchronizationContext: true` để làm gì?**
   Gợi ý: cho phép huỷ khi người chơi thoát hoặc khi quá thời gian. Hàm đăng ký có thể chạy trên thread khác, mà `req.Abort()` là API Unity chỉ chạy trên main thread;
   tham số này đưa lời gọi về main thread. Đây là lỗi review đã tìm ra.

5. **Vì sao `Validate` không kiểm tra màn có giải được không?**
   Gợi ý: kiểm tra giải được là bài toán tìm kiếm, có thể chậm với màn lớn; làm lúc thiết kế bằng solver Python là đủ, game lúc chạy chỉ cần chặn
   dữ liệu hỏng về cấu trúc. Nếu được hỏi tiếp: có thể viết solver C# dùng chính `GridBoard`/`HoldingBar` và chạy trong Editor (điểm cộng của đề).
