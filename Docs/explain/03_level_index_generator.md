# 03. Tự sinh index.json (LevelIndexGenerator)

File: `Assets/Editor/LevelIndexGenerator.cs` (chỉ chạy trong Unity Editor, không có trong bản build).
Commit: `7bf0ee6` (viết lần đầu), `359ba0c` (build dừng khi có cảnh báo), `ef78689` (cảnh báo mọi file .json sai tên).
Thay đổi sau đó (commit `8d18721`): gọi `LevelData.Validate()` cho từng file, và thay ký tự BOM viết thẳng trong code bằng `'\uFEFF'`.
Commit `a11a684`: đổi mọi thông báo của script sang tiếng Anh, không đổi cách hoạt động.

## 1. Mục đích

`LevelLoader` (file 02) cần `index.json` để biết có những màn nào, vì bản WebGL không liệt kê được thư mục. Nếu phải sửa `index.json` bằng tay,
rất dễ quên: thêm `level_06.json` mà quên ghi vào index thì màn 6 không bao giờ xuất hiện, và không ai báo lỗi.
Script này tự quét thư mục `StreamingAssets/Levels`, đọc `id` trong từng file `level_*.json`, sắp theo `id` rồi ghi lại `index.json`.
Nhờ vậy "thêm màn mới = thả file JSON vào thư mục", đúng yêu cầu của đề.

## 2. Luồng chạy

Script chạy ở 3 thời điểm, cả ba đều gọi chung hàm `Generate()`:

```mermaid
flowchart TD
    A[Unity mở project / biên dịch lại script] --> B["static constructor ([InitializeOnLoad])<br/>đăng ký playModeStateChanged"]
    P[Người dùng bấm Play] --> Q{"state == ExitingEditMode?"}
    Q -- có --> G1["Generate()"]
    G1 --> R{Success?}
    R -- không: trùng id / thiếu file --> S["isPlaying = false<br/>huỷ Play + LogError"]
    R -- có --> T[Vào Play bình thường<br/>cảnh báo chỉ hiện ở Console]
    BU[Bấm Build] --> G2["OnPreprocessBuild → Generate()"]
    G2 --> U{"Có lỗi HOẶC có cảnh báo?"}
    U -- có --> V[throw BuildFailedException<br/>build dừng]
    U -- không --> W[Build tiếp, index.json mới được đóng gói]
    M["Menu Tools/Regenerate Level Index"] --> G3["Generate()"] --> X[Log số màn đã ghi]
```

Bên trong `Generate()`:

1. Lấy đường dẫn thật của `Assets/StreamingAssets/Levels`. Không có thư mục → lỗi.
2. Với mỗi file khớp `level_*.json` (bỏ `index.json`): đọc chữ, bỏ BOM (`TrimStart('\uFEFF')`), rồi đọc JSON hai lần:
   `FromJson<IdOnly>` để lấy `id`, và `FromJson<LevelData>` để có cả màn.
   - JSON hỏng → **cảnh báo**, bỏ file.
   - Không có `id` → **cảnh báo**, bỏ file.
   - `level.Validate()` có lỗi (xe chồng nhau, hướng "upp", có xe không bao giờ ra được, màu không chia hết cho 3...) → **cảnh báo**
     `Skipped <file>: invalid level data (...)`, bỏ file.
3. Nhóm theo `id`; nhóm nào có hơn 1 file → **lỗi** `Duplicate id ...`.
4. `WarnAboutMisnamedFiles`: mỗi file `.json` không bắt đầu bằng `level_` (và không phải `index.json`) → **cảnh báo** `... Rename the file.`
5. Không có lỗi: sắp file theo `id`, dựng chuỗi JSON, `WriteIfChanged` (chỉ ghi khi nội dung khác file cũ). Không còn file nào → lỗi.
6. `LogAll`: in cảnh báo (vàng), lỗi (đỏ), và dòng `Updated ...` nếu có ghi.

Phân biệt **lỗi** và **cảnh báo**:
- Lỗi (trùng id, thư mục trống) = không biết thứ tự đúng → không ghi index, huỷ Play, dừng build.
- Cảnh báo (file hỏng, thiếu id, dữ liệu màn sai, sai tên) = vẫn ghi index với các file tốt, vẫn cho Play để làm việc tiếp, nhưng **dừng build**
  để bản nộp không bị thiếu màn mà không ai biết (thêm ở `359ba0c`).

## 3. Nguyên lý

- **`[InitializeOnLoad]` + static constructor**: Unity gọi hàm dựng tĩnh mỗi lần nạp lại script trong Editor. Ở đó đăng ký sự kiện
  `EditorApplication.playModeStateChanged`. Dòng `-=` trước `+=` để không bị đăng ký hai lần.
- **`OnPlayModeStateChanged`**: chỉ xử lý `ExitingEditMode`, tức là đã bấm Play nhưng game chưa chạy. Đây là lúc cuối cùng còn kịp ghi file
  và còn huỷ được Play bằng `EditorApplication.isPlaying = false`.
  Lựa chọn bị loại: chạy ở `EnteredPlayMode` (lúc đó game đã chạy với index cũ, quá muộn).
- **`IPreprocessBuildWithReport.OnPreprocessBuild`**: Unity gọi trước khi build. Ném `BuildFailedException` là cách chuẩn để dừng build
  kèm lý do. `callbackOrder = 0`: không cần chạy trước/sau script build nào khác.
- **`[MenuItem("Tools/Regenerate Level Index")]`**: chạy bằng tay khi muốn xem trước index mà không cần Play.
- **`IdOnly`**: lớp nhỏ chỉ có trường `id`, mặc định `int.MinValue`. `JsonUtility` bỏ qua các trường khác, nên đọc rất nhẹ.
  Dùng `int.MinValue` (không dùng 0) để phân biệt "file không có id" với "file có `id: 0`".
  Không lấy `id` từ `LevelData` được, vì ở đó `id` mặc định là 0, không phân biệt được hai trường hợp trên.
- **Gọi `LevelData.Validate()`**: chính là phép kiểm tra `LevelLoader` dùng lúc chạy (file 02). Màn nào lúc chạy chắc chắn bị bỏ
  thì loại luôn khỏi index ngay trong Editor, và khi build thì cảnh báo này làm build dừng. Một hàm kiểm tra dùng cho cả hai nơi,
  nên Editor và game không bao giờ "hiểu" dữ liệu khác nhau. Script Editor dùng được `LevelData` vì `CarMatch.Core` là `autoReferenced`.
  `Validate()` bắt được (chi tiết ở mục 3 của file 02): màn không có xe; `barSize < 3`; hướng xe sai, xe ra ngoài lưới, chồng nhau hoặc đè vật cản;
  **xe kẹt vĩnh viễn** nhờ bước bóc lớp (commit `4f05e01`), với thông báo
  `Level {id}: N car(s) can never exit (blocked by an obstacle or in a blocking cycle): Car#...`; và màu có số xe không chia hết cho 3.
  Ví dụ một file có hai xe nhìn thẳng vào nhau sẽ cho cảnh báo `Skipped <file>: invalid level data (Level {id}: 2 car(s) can never exit ...)`.
  Lưu ý: kiểm tra này không xem màn có **thắng được với số ô thanh chờ đã cho** không; việc đó vẫn do `Tools/level_solver.py` làm.
- **Sắp theo `id`, không theo tên file**: tên file chỉ để dễ tìm; thứ tự chơi do `id` quyết định. Ví dụ AI_LOG ghi lại đã thử
  file tên `level_000.json` có `id: 99` → xếp cuối. Muốn chèn một màn giữa màn 2 và 3 thì đổi `id` là xong.
- **Trùng id là lỗi chặn**: hai file cùng `id` thì không biết màn nào trước; đoán bừa (theo tên) sẽ làm thứ tự đổi khó hiểu.
- **`WarnAboutMisnamedFiles`**: lỗi review tìm ra là "file sai tên bị bỏ im lặng": ai đó tạo `bonus.json` thì nó không khớp `level_*.json`,
  không vào index, không có thông báo nào. Bản `359ba0c` chỉ cảnh báo nếu file đó có trong index cũ; bản hiện tại (`ef78689`) quét mọi `*.json`
  mỗi lần chạy, nên file sai tên luôn bị cảnh báo và luôn làm build dừng.
- **`BuildJson`**: tự viết chuỗi JSON theo đúng định dạng file viết tay (mỗi file một dòng, xuống dòng `\n`), có thoát ký tự `\` và `"`.
  Lựa chọn bị loại: `JsonUtility.ToJson(index, true)`; định dạng khác (thụt lề, dấu cách) so với file hiện có làm git báo thay đổi cả file.
- **`WriteIfChanged`**: so với nội dung cũ (đổi `\r\n` thành `\n` trước khi so, vì Windows/git có thể đổi kiểu xuống dòng).
  Giống nhau thì không ghi: Unity không phải import lại, git không báo file đổi mỗi lần bấm Play. Ghi bằng UTF-8 **không BOM**
  rồi `AssetDatabase.ImportAsset` để Unity biết file đã đổi.
- **Vì sao để trong thư mục `Assets/Editor`**: Unity không đưa thư mục `Editor` vào bản build, nên các API `UnityEditor` không làm lỗi build WebGL.
  Script dùng hằng `LevelLoader.LevelsFolder` và `LevelLoader.IndexFile` để tên thư mục và tên file chỉ khai báo ở một chỗ.

Lựa chọn bị loại cho cả bài toán:
- Sửa `index.json` bằng tay: dễ quên, không có gì báo lỗi.
- Đặt tên file theo số (`1.json`, `2.json`...) và để game thử tải tới khi gặp lỗi 404: chậm, sinh lỗi mạng trong Console, và một lỗ hổng
  (thiếu `3.json`) làm mất mọi màn sau đó.
- Sinh index trong lúc chạy game: không thể, vì WebGL không liệt kê được thư mục; phải sinh trước, trong Editor.

## 4. Ví dụ chạy tay với level_01.json

Thư mục `Assets/StreamingAssets/Levels` hiện có: `index.json`, `level_01.json` … `level_05.json` (và các file `.meta`). Bấm Play:

1. `ExitingEditMode` → `Generate()`.
2. `Directory.GetFiles(dir, "level_*.json")` trả 5 file. Với `level_01.json`: đọc chữ, `FromJson<IdOnly>` chỉ lấy `"id": 1`
   (bỏ qua `name`, `width`, `cars`...). Sau đó `FromJson<LevelData>` + `Validate()`: 6 xe nằm trong lưới 5x5, không chồng nhau,
   red 3 xe và blue 3 xe, nên không có lỗi (chi tiết từng bước kiểm tra ở mục 4 của file 02). Bốn file còn lại cho `id` 2, 3, 4, 5 và cũng hợp lệ.
   Các file `.meta` không khớp mẫu (đuôi là `.meta`), và còn có dòng `EndsWith(".json")` chặn thêm cho chắc.
3. Không có `id` trùng.
4. `WarnAboutMisnamedFiles` quét `*.json`: `index.json` bị bỏ qua, 5 file kia bắt đầu bằng `level_` → không có cảnh báo.
5. Sắp theo id: `level_01.json` (1), `level_02.json` (2) … `level_05.json` (5). `BuildJson` cho ra đúng nội dung `index.json` đang có
   → `WriteIfChanged` thấy giống → **không ghi**, `Written = false`. Console im lặng, Play chạy bình thường.

Thử các tình huống (trên bản sao):
- Thêm `level_06.json` có `"id": 6` → index thêm dòng `"level_06.json"` ở cuối, Console in `Updated Assets/StreamingAssets/Levels/index.json: level_01.json, ..., level_06.json.`
- Chép `level_01.json` thành `level_01_copy.json` (vẫn `"id": 1`) → lỗi `Duplicate id 1: level_01.json, level_01_copy.json.`
  (thứ tự tên trong câu phụ thuộc thứ tự hệ điều hành trả về), Play bị huỷ, index không đổi.
- Chép thành `bonus.json` → cảnh báo `bonus.json is not named like level_*.json, so it is not in the index. Rename the file.`. Play vẫn chạy (5 màn), nhưng bấm Build sẽ dừng.
- Tạo `level_07.json` có một xe `"dir": "upp"` → cảnh báo `Skipped level_07.json: invalid level data (Level 7: Invalid car direction: 'upp'. Use up/down/left/right.)`,
  index vẫn 5 màn, Play vẫn chạy, Build dừng. (Đã thử đúng tình huống này khi làm bản sửa `8d18721`: màn bị loại, index vẫn 5 màn.)
- Xoá dòng `"id": 1` trong `level_01.json` → cảnh báo `Skipped level_01.json: missing "id" field.`, index chỉ còn 4 màn; Build dừng.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|-----|-----------|
| Thêm màn nhưng quên sửa index → màn không xuất hiện | Index sinh tự động mỗi lần Play/Build |
| Hai màn cùng id → thứ tự không rõ | Lỗi chặn: huỷ Play, dừng build, không ghi index |
| Build vẫn qua khi có file màn hỏng (JSON sai, thiếu id) → bản nộp thiếu màn | Khi build, cảnh báo cũng làm build dừng (`359ba0c`) |
| File sai tên (`bonus.json`) bị bỏ im lặng | `WarnAboutMisnamedFiles` cảnh báo mọi lần chạy, build dừng (`359ba0c`, mở rộng ở `ef78689`) |
| File lưu có BOM → `JsonUtility` không đọc được | `TrimStart` BOM khi đọc; khi ghi dùng `UTF8Encoding(false)` |
| Mỗi lần bấm Play git báo `index.json` đổi (do `\r\n` và `\n`) | `WriteIfChanged` chuẩn hoá xuống dòng trước khi so |
| Màn đúng cú pháp nhưng dữ liệu sai (xe chồng nhau, `dir: "upp"`, màu có 4 xe, xe kẹt vĩnh viễn) vẫn vào index và build vẫn qua | Gọi `LevelData.Validate()` cho từng file: màn sai bị loại khỏi index kèm cảnh báo, build dừng (lỗi review tìm ra, đã sửa) |
| "id: 0" bị hiểu nhầm là thiếu id | Giá trị mặc định là `int.MinValue` |
| Đăng ký sự kiện hai lần sau khi biên dịch lại | `-=` trước `+=` |
| Code Editor lọt vào bản build | Đặt trong thư mục `Assets/Editor` |

**Lỗi tìm ra rồi đã sửa (kể được khi phỏng vấn):** bản đầu chỉ đọc `id`, nên một file JSON đúng cú pháp, có `id` nhưng dữ liệu sai
(xe chồng nhau, hướng "upp", màu có 4 xe) vẫn vào index, build vẫn qua, và chỉ lúc chạy `LevelLoader` mới bỏ màn đó. Bản build nộp đi có thể thiếu màn
mà không ai biết. Cách sửa: gọi luôn `LevelData.Validate()` trong `Generate()`. Bài học: kiểm tra dữ liệu càng sớm càng tốt, và dùng chung một hàm kiểm tra.

**Có chủ ý giữ nguyên:** lúc Play, các cảnh báo (kể cả file sai tên) không huỷ Play, để một file lỗi không chặn việc thử các màn khác.
Vì vậy sau khi thêm màn, luôn nhìn Console xem có dòng vàng `[LevelIndexGenerator]` không.

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Sao không để game tự đọc thư mục Levels mà phải có index.json?**
   Gợi ý: trên WebGL, StreamingAssets nằm trên máy chủ web; trình duyệt chỉ tải được file khi biết tên, không liệt kê được thư mục.
   Index được sinh trong Editor (nơi đọc được thư mục) rồi đóng gói theo bản build.

2. **Nếu người phỏng vấn thả `level_06.json` vào và bấm Play mà màn 6 không hiện, bạn kiểm tra gì?**
   Gợi ý: xem Console theo thứ tự: (1) có dòng vàng `[LevelIndexGenerator]` (`is not named like` / `missing "id" field` / `invalid JSON` / `invalid level data`) không;
   (2) có lỗi `Duplicate id` không (Play bị huỷ); (3) mở `index.json` xem đã có `level_06.json` chưa; (4) nếu có rồi mà vẫn không hiện, xem lỗi đỏ `[LevelLoader] Skipped level_06.json: ...`
   (hiếm, vì generator đã chạy cùng phép `Validate()`; thường là file bị sửa sau khi đã bấm Play). Có thể bấm `Tools/Regenerate Level Index` để chạy lại.

3. **Vì sao trùng id là lỗi chặn còn file hỏng chỉ là cảnh báo khi Play?**
   Gợi ý: trùng id thì không có thứ tự đúng để ghi, ghi gì cũng là đoán. File hỏng thì các màn khác vẫn đúng, chặn Play sẽ làm phiền khi đang sửa dở một màn.
   Nhưng khi build (bản nộp) thì không chấp nhận thiếu màn, nên cảnh báo cũng làm dừng build.

4. **Vì sao chỉ ghi file khi nội dung thay đổi?**
   Gợi ý: ghi file trong `Assets` làm Unity import lại và git báo đổi; bấm Play hàng trăm lần mà lần nào cũng ghi thì lịch sử git bẩn
   và dễ xung đột khi làm nhiều máy.

5. **Bạn đã tìm ra và sửa lỗi nào trong phần này?**
   Gợi ý: kể lỗi "màn dữ liệu sai vẫn lọt vào build". Bản đầu chỉ đọc `id`, nên file có `dir: "upp"` vẫn vào index và build vẫn qua; chỉ khi chạy game mới bị bỏ.
   Sửa: trong `Generate()` đọc thêm `JsonUtility.FromJson<LevelData>` và gọi `Validate()`, có lỗi thì thêm vào `Warnings` với câu
   `Skipped <file>: invalid level data (...)`; khi build, `OnPreprocessBuild` thấy cảnh báo nên dừng. Đã thử với `level_07.json` có `dir: "upp"`: màn bị loại, index vẫn 5 màn.
   Nếu được hỏi bước tiếp: chạy solver C# ở đây để chặn cả màn không giải được (điểm cộng của đề).
