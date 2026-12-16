# 06. Chơi được 5 màn: lớp hiển thị và điều khiển

File (đều trong `Assets/Scripts/Game/`):

| File | Việc |
|------|------|
| `GameController.cs` | Điều phối: nạp màn, nhận chạm, đưa cho luật, đưa kết quả cho hình và chữ |
| `TapArea.cs` | Báo vị trí người chơi nhấn |
| `BoardView.cs` | Vẽ bãi, vật cản, xe, thanh chờ; diễn lại một lần chạm |
| `CarView.cs` | Hình một xe và các chuyển động của nó |
| `HoldingBarView.cs` | Thanh chờ trên màn hình |
| `GameHud.cs` | Tiêu đề, gợi ý, nút, bảng kết quả, bảng chọn màn |
| `ShapeSprites.cs` | Vẽ hai hình cơ bản bằng code (không có file ảnh) |
| `CarPalette.cs` | Đổi tên màu trong JSON thành màu hiển thị |

Scene: `Assets/Scenes/Game.unity` (scene duy nhất được build). Commit: `7df3e0a`.

## 1. Mục đích

Các file 01–04 đã có luật chơi nhưng chưa nhìn thấy gì. Phần này biến luật thành game: vẽ bãi xe, nhận chạm, cho xe chạy ra rồi bay vào thanh chờ,
ghép 3 thì nổ, hiện bảng thắng/thua, chơi lại và chọn màn. Nguyên tắc xuyên suốt: **lớp hiển thị không tự tính luật**.
Nó chỉ hỏi `GameSession`, nhận `TapResult` rồi diễn lại.

## 2. Luồng chạy

### Khi mở game
1. `GameHud.Awake()` gắn sự kiện cho các nút, ẩn tiêu đề và các bảng.
2. `GameController.Start()` tạo `ShapeSprites`, đăng ký nghe nút và `TapArea`, hiện "Loading levels...".
3. `await LevelLoader.LoadAllAsync(...)` (file 02). Không có màn nào thì hiện "No playable levels." và dừng. File nào lỗi thì hiện lỗi ở góc dưới, các màn khác vẫn chơi được.
4. `hud.BuildLevelButtons(...)` tạo mỗi màn một nút, rồi `StartLevel(0)`.

### Một lần chạm

```mermaid
sequenceDiagram
    participant T as TapArea
    participant G as GameController
    participant B as BoardView
    participant S as GameSession (luật)
    participant C as CarView
    participant H as HoldingBarView
    T->>G: OnPointerDown -> Pressed -> OnPressed(vị trí pixel)
    G->>B: ScreenToWorldPoint, rồi WorldToCell
    B-->>G: ô (x, y)
    G->>S: Board.GetCarAt(ô)
    S-->>G: xe, hoặc null (bỏ qua)
    G->>S: Tap(car.Id)
    S-->>G: TapResult (luật đã xong)
    G->>B: Play(result, Bar.Count)
    alt Exited
        B->>C: DriveOut(số ô trống)
        B->>H: Receive(xe, InsertIndex, bộ ba, số xe trên thanh)
    else Blocked
        B->>C: Bump(số ô trống), chạm thì xe chặn Shake
    end
    opt result.EndedGame
        G->>G: ShowResultWhenSettled: đợi hình xong, thêm 0,35 giây, hiện bảng
    end
```

Cả chuỗi từ `OnPointerDown` tới `Play` chạy xong **trong cùng một khung hình**. Phần diễn hình kéo dài nhiều khung hình sau đó.

## 3. Nguyên lý

### Luật tính xong ngay, hình diễn sau
Khi chạm, `GameSession` gỡ xe khỏi bãi, thêm vào thanh, xoá bộ ba và xét thắng/thua ngay lập tức. Hình chạy theo sau.
- **Lợi ích:** người chơi chạm liên tiếp được. Xe A đang chạy ra thì xe B phía sau đã được coi là thông đường, không phải chờ.
- **Cái giá:** hình luôn "trễ" hơn luật. Luật đã xoá bộ ba, nhưng trên màn hình xe thứ ba còn đang bay tới. Vì vậy `HoldingBarView` cần ba thứ:
  1. **Danh sách hình riêng `_cars`**: không dùng thẳng danh sách của luật, vì danh sách đó đã mất bộ ba.
  2. **Tập `_matched`**: các xe luật đã xoá nhưng hình chưa nổ.
  3. **`ToVisualIndex`**: luật nói "chèn vào vị trí 2", nhưng trên hình còn xe chờ nổ. Hàm này đếm và bỏ qua các xe trong `_matched` để ra đúng chỗ trên hình (ví dụ ở mục 4).
- **`PopWhenReady`**: đợi cả 3 xe của bộ ba nằm yên trên thanh rồi mới cho nổ. Chạm nhanh thì xe chạm sau có thể tới trước (đường ngắn hơn), nên phải đợi đủ 3.
- Lựa chọn bị loại: khoá chạm cho tới khi animation xong. Code dễ hơn nhưng game có cảm giác ì, trái với yêu cầu "điều khiển mượt" của đề.

### `GameController`
- **`StartLevel(index)`**: chơi lại và đổi màn đều đi qua hàm này. Nó huỷ `BoardView` cũ, rồi tạo `GameSession` mới và `BoardView` mới.
  Không cần dọn từng xe hay dừng từng chuyển động: huỷ đối tượng cha thì các coroutine trên `BoardView`, `CarView`, `HoldingBarView` dừng theo.
  (`GameSession` có `Restart()`, nhưng ở đây tạo mới luôn để chơi lại và đổi màn dùng chung một đường code.)
- **Vì sao phải dừng `_resultRoutine`**: coroutine chờ hiện bảng kết quả nằm trên `GameController`, đối tượng **không** bị huỷ khi đổi màn.
  Giả sử thua, bấm Restart ngay trước khi bảng hiện: nếu không dừng, coroutine cũ chạy tiếp, đọc ván **mới** (đang `Playing`),
  rơi vào nhánh "không thắng" và hiện "Game Over" đè lên ván vừa bắt đầu.
- **`OnResultClicked`**: thắng thì sang màn sau, màn cuối thì quay về màn 1 (`(_levelIndex + 1) % số màn`); thua thì chơi lại màn đó.
- **`async void Start`** bọc `try/catch` và dùng `destroyCancellationToken`, lý do giống `BootScreen` (file 05).

### `FitCamera`: vừa cả màn ngang lẫn màn dọc
Camera orthographic có `orthographicSize` bằng **nửa chiều cao** nhìn thấy; chiều rộng nhìn thấy = chiều cao × tỉ lệ màn hình (`aspect`).
`ContentRect` là khung phải nhìn thấy (bãi + thanh chờ + lề). Tính hai chiều cao cần có rồi lấy số lớn hơn:
- đủ chỗ theo chiều dọc: `chiều cao nội dung / (1 - phần tiêu đề che)`
- đủ chỗ theo chiều ngang: `chiều rộng nội dung / aspect`

Màn ngang thường bị giới hạn bởi chiều cao, màn dọc bởi chiều rộng. Sau đó đẩy camera lên nửa chiều cao tiêu đề để nội dung nằm giữa phần còn lại.
Gọi lại trong `Update` vì cửa sổ trình duyệt có thể đổi cỡ bất cứ lúc nào; đây chỉ là vài phép tính nên không đáng kể.

### `TapArea`: dùng EventSystem thay vì `Pointer.current`
`TapArea` là một `Image` trong suốt phủ cả màn hình, nằm **dưới** mọi nút trong Canvas.
- **Nút và bảng tự che bãi xe.** Bấm nút Restart thì EventSystem chỉ báo cho nút, không báo cho `TapArea`. Nếu đọc `Pointer.current`, phải tự kiểm "con trỏ có đang ở trên UI không".
- **Nhiều ngón tay.** EventSystem báo mỗi ngón một lần; `Pointer.current` chỉ cho con trỏ đang hoạt động gần nhất, dễ sót khi chạm nhanh bằng hai ngón.
- **Chỉ nhận nút Left.** Chạm ngón tay cũng được tính là Left. Chuột phải và chuột giữa bị bỏ qua: trên web, chuột phải mở menu của trình duyệt, không nên làm xe chạy. Đây là lỗi review tìm ra.
- Báo ngay lúc **nhấn xuống** (`OnPointerDown`), không đợi nhả tay như nút bấm, nên phản hồi nhanh hơn.

### Vì sao chạm không cần Collider
`WorldToCell` chỉ dời gốc toạ độ rồi làm tròn xuống (`FloorToInt`): tâm bãi ở (0,0), mỗi ô 1 đơn vị. Có ô rồi thì `GridBoard.GetCarAt` trả lời ngay.
Chạm ra ngoài bãi thì ra ô không có xe, hàm trả `null`. Không cần physics, và "xe ở đâu" chỉ có một nguồn sự thật là `GridBoard`.

### `CarView`: chuyển động
- **`DriveOut`**: chạy thẳng, nhanh dần (tốc độ đầu 5, tăng 45 mỗi giây, tối đa 24 ô/giây), đi hết các ô trống cộng thêm 1 ô, rồi bay vào thanh trong 0,26 giây.
  Trong lúc bay, nó đọc lại `SlotPosition` mỗi khung hình, vì chỗ đến có thể bị dời khi xe khác chen vào.
- **`Bump`**: chạy qua các ô trống, lấn thêm 0,18 ô để mũi chạm vật chặn, gọi `onHit` (xe chặn rung), rồi lùi về chỗ cũ.
  Khi chạm tới, xe chặn có thể đã chạy đi hoặc đã bị huỷ, nên `BoardView` kiểm `blocker != null && !IsAnimating && !IsParked` rồi mới cho rung.
- **`StartMove`** dừng chuyển động cũ trước khi bắt đầu cái mới, và chạy tiếp từ vị trí hiện tại, nên chạm lại giữa lúc xe đang lùi thì không bị giật.
- **Trượt trên thanh, không phụ thuộc fps:** xe đã đậu luôn trượt về `SlotPosition` bằng `Lerp(vị trí, đích, 1 - e^(-k*dt))`, với k = 16.
  Cách viết hay gặp là `Lerp(a, b, k * dt)`: kết quả sau 1 giây khác nhau giữa máy 30 fps và 144 fps. Với công thức mũ, phần đường **còn lại** sau mỗi khung hình là `e^(-k*dt)`;
  nhân qua nhiều khung hình ra `e^(-k * tổng thời gian)`, chỉ phụ thuộc thời gian. Ví dụ một khung hình đi được 41% đoạn còn lại ở 30 fps, 23% ở 60 fps,
  11% ở 144 fps, nhưng sau cùng một khoảng thời gian thì xe ở cùng một chỗ.
- `_visual` là đối tượng con: rung và phồng làm ở đó, nên không đụng tới vị trí thật của xe.

### `HoldingBarView`: báo nguy hiểm
Thanh chỉ còn 1 chỗ trống (hoặc đã đầy) thì mọi ô đổi sang màu đỏ sẫm. Số xe lấy từ luật (`Bar.Count`), không đếm hình, vì hình có thể còn xe chờ nổ.

### `ShapeSprites`: không để static, và phải `Dispose`
- Game chỉ dùng hai hình: ô vuông bo góc và tam giác, vẽ bằng code vào texture 64x64. Hình trắng, tô màu bằng `SpriteRenderer.color`. Ô bo góc cắt 9 mảnh nên kéo dài mà góc không méo.
- **Không static:** project bật Enter Play Mode Options với tuỳ chọn không nạp lại domain (`m_EnterPlayModeOptions: 1`) để bấm Play nhanh. Khi đó biến `static` **giữ nguyên giá trị** giữa hai lần Play,
  nhưng texture tạo lúc chạy có thể đã bị huỷ, nên biến static trỏ vào một đối tượng chết.
- **Phải `Dispose`:** texture và sprite tạo bằng code không tự mất khi không ai dùng, bộ thu gom rác của C# không dọn phần bộ nhớ của Unity.
  `GameController.OnDestroy` gọi `Dispose()` để huỷ chúng.

### `CarPalette`: màu mới không phải sửa code
Thứ tự tìm: (1) 12 màu đã chỉnh sẵn (red, blue, green, yellow, purple, orange, pink, cyan, brown, white, gray/grey, black);
(2) `"#rrggbb"` hoặc tên màu HTML mà Unity hiểu; (3) không có thì chọn một trong 5 màu dự phòng theo tên.
Màu dự phòng cố ý khác tông với màu có sẵn: hai xe nhìn giống màu mà không ghép được sẽ làm người chơi khó hiểu (lỗi review tìm ra).
Giới hạn: hai tên lạ có thể rơi vào cùng một màu dự phòng; muốn chắc thì ghi `"#rrggbb"`.

### `GameHud`
Chỉ hiện chữ và báo "nút nào vừa được bấm" qua sự kiện; làm gì tiếp là việc của `GameController`. Canvas tham chiếu 1080x1080, chế độ **Expand**: vùng UI luôn ít nhất 1080x1080,
nên bảng không bị cắt ở màn ngang hay dọc. Nút chọn màn sinh theo số màn đọc được, nên có màn 6 thì tự có nút thứ 6.

## 4. Ví dụ chạy tay với level_01.json

Bãi lúc đầu (Id = vị trí trong mảng `cars`, R = red, B = blue):

```
y4:  .   .   B4  B4  .
y3:  .   B2  B2  .   .
y2:  R0  .   .   .   .
y1:  R0  .   R1  B5  R3
y0:  .   .   R1  B5  R3
     x0  x1  x2  x3  x4
```

Lúc đầu **chỉ xe 1 bị chặn** (bởi xe 2, ở ô (2,3)); năm xe còn lại ra được ngay.

**Dựng hình.** Bãi 5x5 tâm ở gốc. Thanh chờ 7 ô, tâm ở y = -2,5 - 0,5 - 0,8 = -3,8; các ô ở x = -3, -2, ..., 3.
`ContentRect` rộng 8 (thanh 7 ô + lề 2 × 0,5), cao 8,1 (từ -5,1 tới 3), tâm y = -1,05.

**Camera** (tiêu đề cao 150 đơn vị UI):

| Màn hình | Phần tiêu đề | Cần theo chiều dọc | Cần theo chiều ngang | `orthographicSize` |
|----------|--------------|--------------------|----------------------|--------------------|
| 1920x1080 | 150/1080 = 0,139 | 8,1 / 0,861 = **9,41** | 8 / 1,778 = 4,5 | 4,70 |
| 1080x1920 | 150/1920 = 0,078 | 8,1 / 0,922 = 8,79 | 8 / 0,5625 = **14,22** | 7,11 |

**Chạm xe bị chặn.** Nhấn vào điểm có toạ độ thế giới (0; -1,5):
1. `WorldToCell`: x = floor(0 + 2,5) = 2, y = floor(-1,5 + 2,5) = 1 → ô (2,1) → xe 1.
2. `Tap(1)` → `Blocked`, `Path = [(2,2)]`, xe chặn là xe 2.
3. `Bump(1)`: xe 1 có tâm ở (0; -1,5), chạy lên 1 + 0,18 ô tới (0; -0,32). Mũi xe cách tâm 0,92 nên tới y = 0,60, đúng mép dưới của xe 2 (tâm y = 1, nửa bề rộng 0,4). Xe 2 rung, xe 1 lùi về.
4. Thanh chờ không đổi, `MoveCount` vẫn 0.

**Chơi theo lời giải** `Tap(0), Tap(2), Tap(3), Tap(4), Tap(1), Tap(5)`, **chạm thật nhanh** ở hai bước cuối:

| Chạm | Hình xe chạy ra (số ô trống + 1) | InsertIndex (luật) | Vị trí trên hình | Danh sách hình `_cars` |
|------|----------------------------------|--------------------|------------------|------------------------|
| `Tap(0)` | lên 3 ô, tới (-2; 2,5) | 0 | 0 | [R0] |
| `Tap(2)` | sang phải 3 ô, tới (2,5; 1) | 1 | 1 | [R0, B2] |
| `Tap(3)` | lên 4 ô, tới (2; 2,5) | 1 | 1 | [R0, R3, B2], B2 trượt sang phải |
| `Tap(4)` | sang trái 3 ô, tới (-2,5; 2) | 3 | 3 | [R0, R3, B2, B4] |
| `Tap(1)` | lên 4 ô, tới (0; 2,5) | 2 | 2 | [R0, R3, R1, B2, B4], ba xe đỏ vào `_matched` |
| `Tap(5)`, chạm khi bộ đỏ **chưa nổ** | xuống 1 ô | **2** | **5** | [R0, R3, R1, B2, B4, B5], ba xe xanh cũng vào `_matched` |

Dòng cuối là lý do có `ToVisualIndex`. Với luật, thanh lúc đó chỉ còn [B2, B4] nên xe 5 vào vị trí 2. Trên hình vẫn còn ba xe đỏ chờ nổ;
nếu chèn thẳng vào vị trí 2 thì xe xanh chen vào giữa các xe đỏ. Hàm bỏ qua ba xe đỏ, đếm B2, B4, và ra vị trí 5. Nếu chạm chậm, bộ đỏ đã nổ, thì vị trí trên hình cũng là 2.

`Tap(5)` trả `EndedGame = true`, `State = Won`. `ShowResultWhenSettled` đợi `_board.IsBusy` thành `false` (mọi xe đã đậu, hai bộ ba đã nổ), đợi thêm 0,35 giây, rồi hiện
"Level Cleared!", "Finished in 6 moves.", nút "Next Level". Thanh đông nhất chỉ 4/7 nên không lần nào chuyển đỏ.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|-----|-----------|
| Phải chờ animation mới chạm tiếp được | Luật tính xong ngay, hình diễn sau |
| Chạm nhanh làm xe chèn sai chỗ trên thanh | `ToVisualIndex` bỏ qua các xe chờ nổ |
| Bộ ba nổ khi xe thứ ba chưa tới | `PopWhenReady` đợi cả 3 xe đậu |
| Bấm Restart ngay sau khi thua, bảng "Game Over" hiện đè ván mới | Dừng `_resultRoutine` trong `StartLevel` |
| Bảng kết quả hiện khi xe còn đang bay | Đợi `IsBusy` rồi mới hiện |
| Sót xe hoặc chuyển động của ván cũ | Huỷ cả `BoardView`, tạo cái mới |
| Bấm nút mà xe phía dưới cũng chạy | `TapArea` nằm dưới các nút trong cùng EventSystem |
| Chuột phải cũng làm xe chạy (review tìm ra) | Chỉ nhận `InputButton.Left` |
| Màu lạ trùng tông với màu có sẵn (review tìm ra) | Màu dự phòng khác tông |
| "Red" và "red" nhìn giống nhau mà không ghép (review tìm ra) | `NormalizeColor` trong `LevelData` (file 02) |
| Xoay màn hình hoặc kéo cửa sổ làm bãi bị cắt | `FitCamera` chạy mỗi khung hình |
| Xe trượt nhanh chậm khác nhau theo máy | `1 - e^(-k*dt)` |
| Mọi nút chọn màn đều gửi cùng một chỉ số, bằng số màn, nên bấm là lỗi vượt chỉ số (vòng `for` dùng chung một biến `i`) | `int index = i` riêng cho từng vòng lặp |
| Lần Play thứ hai mất hình | `ShapeSprites` không static |

**Đã kiểm thử thế nào (nói cho đúng):** 31 test EditMode là test của **Core** (luật và dữ liệu), **không** test lớp hiển thị.
Lớp hiển thị được chơi thử trên bản WebGL bằng một script bấm chuột trong Edge headless. Chưa có test tự động nào trong repo cho phần hình.

### Nếu phỏng vấn nhờ sửa nhanh

**Chỉnh cảm giác chơi:** các hằng số ở đầu `CarView.cs`.

| Muốn | Sửa |
|------|-----|
| Xe chạy nhanh/chậm hơn | `StartSpeed`, `Acceleration`, `MaxSpeed` |
| Bay vào thanh nhanh/chậm hơn | `FlyTime` (số nhỏ là nhanh) |
| Húc rồi lùi nhanh/chậm hơn | `BumpReturnTime` |
| Nổ bộ ba nhanh/chậm hơn | `PopTime` |
| Thanh dồn gọn hơn | `SlideSharpness` (số lớn là nhanh) |

Thời gian chờ bảng kết quả là `ResultDelay` ở đầu `GameController.cs`.

**Thêm màu:** cách nhanh nhất là ghi thẳng `"color": "#00c8a0"` trong JSON, không sửa code. Muốn có tên riêng thì thêm một dòng `case "mint": return new Color32(...);` trong `CarPalette.Get`.

**Thêm màn 6:** tạo `Assets/StreamingAssets/Levels/level_06.json`. Mẫu dưới đây đã chạy qua solver (giải được, 6 lần chạm). Bỏ được `length` (mặc định 2) và `obstacles`:

```json
{
  "id": 6,
  "name": "Bonus",
  "width": 4,
  "height": 4,
  "barSize": 5,
  "hint": "The corner car goes first.",
  "cars": [
    {"x": 0, "y": 3, "dir": "right", "color": "pink"},
    {"x": 3, "y": 2, "dir": "up", "color": "pink"},
    {"x": 3, "y": 0, "dir": "up", "color": "pink"},
    {"x": 0, "y": 0, "dir": "up", "color": "#00c8a0"},
    {"x": 1, "y": 0, "dir": "up", "color": "#00c8a0"},
    {"x": 2, "y": 0, "dir": "up", "color": "#00c8a0"}
  ]
}
```

Rồi: (1) chạy `python Tools/level_solver.py Assets/StreamingAssets/Levels/level_06.json`; (2) bấm Play; (3) nhìn Console xem có dòng vàng `[LevelIndexGenerator]` không;
(4) bấm nút Levels, màn 6 phải có trong danh sách. Nhớ chữ trong game là tiếng Anh.

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Người chơi chạm liên tiếp khi xe đang chạy thì sao?**
   Gợi ý: luật xử lý xong trong khung hình chạm, nên lần chạm sau luôn dựa trên trạng thái đúng. Hình diễn sau và có thể trễ, vì vậy thanh chờ trên hình có danh sách riêng
   và `ToVisualIndex`. Kể ví dụ `Tap(5)` ở level_01: luật nói vị trí 2, hình là vị trí 5.

2. **Vì sao dùng EventSystem mà không đọc chuột trực tiếp trong `Update`?**
   Gợi ý: nút và bảng tự che bãi xe, mỗi ngón tay là một sự kiện riêng, cùng một code cho chuột và cảm ứng. Chỉ nhận Left để chuột phải trên web không làm xe chạy.

3. **`1 - Mathf.Exp(-k * Time.deltaTime)` để làm gì?**
   Gợi ý: để tốc độ trượt như nhau ở mọi fps. Phần còn lại mỗi khung hình là `e^(-k*dt)`, nhân dồn lại chỉ phụ thuộc tổng thời gian.
   `Lerp(a, b, k * dt)` thì phụ thuộc số khung hình.

4. **Làm sao game vừa màn hình ngang lẫn dọc?**
   Gợi ý: tính chiều cao cần theo chiều dọc và theo chiều ngang, lấy số lớn hơn. Nêu số của level_01: màn ngang bị giới hạn bởi chiều cao (4,70), màn dọc bởi chiều rộng (7,11).
   UI dùng CanvasScaler chế độ Expand.

5. **Phần hình ảnh có test không? Nếu có thêm thời gian bạn làm gì?**
   Gợi ý: trả lời thật: 31 test là của Core; phần hình được chơi thử trên bản WebGL bằng script bấm chuột. Vì lớp hiển thị không chứa luật nên lỗi ở đó không làm sai kết quả ván.
   Làm tiếp: test PlayMode chạm nhanh theo lời giải rồi kiểm bảng thắng hiện ra, và tách `ToVisualIndex` thành hàm thuần để test riêng.
