# 06. Chơi được 5 màn: lớp hiển thị và điều khiển

File (đều trong `Assets/Scripts/Game/`):

| File | Việc |
|------|------|
| `GameController.cs` | Điều phối: nạp màn, nhận chạm, đưa cho luật, đưa kết quả cho hình và chữ |
| `TapArea.cs` | Báo vị trí người chơi nhấn |
| `BoardView.cs` | Vẽ bãi, tường, đường, garage, xe, thanh chờ; diễn lại một lần chạm |
| `CarView.cs` | Hình một xe và các chuyển động của nó |
| `GarageView.cs` | Hình garage: cửa và số xe còn lại |
| `HoldingBarView.cs` | Thanh chờ trên màn hình |
| `GameHud.cs` | Tiêu đề, gợi ý, nút, bảng kết quả, bảng chọn màn |
| `ShapeSprites.cs` | Vẽ ô bo góc và 6 ký hiệu bằng code (không có file ảnh) |
| `CarPalette.cs` | Đổi tên màu thành màu hiển thị và ký hiệu trên nóc xe |

Scene: `Assets/Scenes/Game.unity`. Viết lần đầu ở `7df3e0a`, đổi theo luật lưới + garage ở `33ec072`.

## 1. Mục đích

Các file 01–04 có luật nhưng chưa nhìn thấy gì. Phần này vẽ bãi xe, nhận chạm, cho xe chạy ra đường rồi bay vào thanh chờ, ghép 3 thì nổ, hiện bảng thắng/thua,
chơi lại và chọn màn. Nguyên tắc xuyên suốt: **lớp hiển thị không tự tính luật**, chỉ hỏi `GameSession` và `GridBoard` rồi diễn lại.

## 2. Luồng chạy

### Khi mở game
1. `GameHud.Awake()` gắn sự kiện cho các nút, ẩn tiêu đề và các bảng.
2. `GameController.Start()` tạo `ShapeSprites`, nghe các nút và `TapArea`, hiện "Loading levels...".
3. `await LevelLoader.LoadAllAsync(...)` ([file 02](02_level_loader.md)). Không có màn nào thì hiện "No playable levels."; file lỗi thì hiện lỗi, các màn khác vẫn chơi được.
4. `hud.BuildLevelButtons(...)`, rồi `StartLevel(0)`: tạo `GameSession`, `BoardView`, chỉnh camera.

### Một lần chạm

```mermaid
sequenceDiagram
    participant T as TapArea
    participant G as GameController
    participant B as BoardView
    participant S as GameSession (luật)
    participant C as CarView
    participant H as HoldingBarView
    T->>G: Pressed → OnPressed(vị trí pixel)
    G->>B: ScreenToWorldPoint, rồi WorldToCell
    B-->>G: Cell
    G->>S: Tap(cell)
    S-->>G: TapResult (luật đã xong)
    G->>B: Play(result, Bar.Count)
    alt Exited
        B->>C: DriveOut(route)
        opt garage nhả xe
            B->>B: GarageView.ShowCount
            B->>C: AddCar(Released).LeaveGarage
        end
        B->>C: RefreshCars → SetCanExit cho mọi xe còn trên bãi
        B->>H: Receive(xe, InsertIndex, bộ ba, số xe trên thanh)
    else Blocked
        B->>C: Shake()
    else NoCar hoặc Ignored
        B->>B: không làm gì
    end
    opt result.EndedGame
        G->>G: ShowResultWhenSettled: đợi hình xong, thêm 0,35 giây, hiện bảng
    end
```

Từ lúc nhấn tới `Play` xong **trong cùng một khung hình**. Phần diễn hình kéo dài nhiều khung hình sau đó.

## 3. Nguyên lý

### Luật tính xong ngay, hình diễn sau
- **Lợi ích:** người chơi chạm liên tiếp được. Xe A đang chạy ra thì xe B phía sau đã được coi là có lối.
- **Cái giá:** hình trễ hơn luật. Luật đã xoá bộ ba nhưng trên màn hình xe thứ ba còn đang bay. Vì vậy `HoldingBarView` có:
  1. **`_cars`**: danh sách hình riêng.
  2. **`_matched`**: các xe luật đã xoá nhưng hình chưa nổ.
  3. **`ToVisualIndex`**: đổi vị trí của luật sang vị trí trên hình bằng cách không đếm các xe trong `_matched` (ví dụ ở mục 4).
  4. **`PopWhenReady`**: đợi đủ cả 3 xe nằm yên rồi mới cho nổ.
- Lựa chọn bị loại: khoá chạm tới khi animation xong. Dễ viết hơn nhưng game bị ì, trái yêu cầu "điều khiển mượt".

### `BoardView`
- Tâm bãi ở gốc (0,0), mỗi ô 1 đơn vị. Đường nằm ở hàng y = -1, ngay dưới bãi.
- **`WorldToCell`** chỉ dời gốc rồi làm tròn xuống. Không cần Collider: ô là ra ngay, và "xe ở đâu" chỉ có một nguồn là `GridBoard`.
- **`Play`** dựng lối đi: ô của chính xe, các ô trong `Path`, rồi **thêm một ô mặt đường** (y = -1) mà luật không biết tới.
  Bắt đầu từ ô của chính xe để xe còn đang chui khỏi garage phải ra hết cửa rồi mới rẽ, không cắt chéo qua tường.
- **`RefreshCars`** chạy sau mỗi nước đi: hỏi `CanExit` từng xe để bật/tắt đèn. Một nước đi có thể mở lối cho nhiều xe.
- Garage tra bằng `Dictionary<Garage, GarageView>`, xe tra bằng `Id`.

### `CarView`
- **Sáng/tối**: xe ra được thì sáng và bật đèn; xe bị chặn thì tối còn 62% và tắt đèn (tương đương xe mở/nhắm mắt ở game gốc). Vừa được mở lối thì phồng nhẹ (`WakeRoutine`).
- **`DriveOut`**: chạy qua từng điểm với tốc độ 16 ô/giây, xoay mũi theo hướng đi, rồi bay vào thanh trong 0,2 giây.
  Lối dài thì chạy nhanh hơn để đoạn chạy không quá 0,45 giây: `max(DriveSpeed, length / MaxDriveTime)`.
  Khi bay, nó đọc `SlotPosition` mỗi khung hình vì chỗ đến có thể bị xe khác đẩy đi.
- **`LeaveGarage`**: xe hiện ra ở garage rồi trượt xuống ô trước cửa. Nó giữ lớp vẽ 10, thấp hơn garage (12), nên trông như chui ra từ dưới mái. Xe đang chạy ra ở lớp 20, trên tất cả.
- **`StartMove`** thay chuyển động cũ và chạy tiếp từ vị trí hiện tại, nên không giật khi chạm xe đang chui khỏi garage.
- **Hai "kênh" chuyển động**: `_move` cho vị trí thật của xe; `_reaction` (lắc, phồng) chỉ tác động lên đối tượng con `_visual`. Nhờ vậy lắc không làm lệch vị trí thật.
- **Trượt trên thanh không phụ thuộc fps**: `Lerp(vị trí, đích, 1 - e^(-16*dt))`. Phần đường còn lại sau mỗi khung hình là `e^(-16*dt)`; nhân dồn lại chỉ phụ thuộc tổng thời gian.
  Cách hay gặp `Lerp(a, b, k*dt)` cho kết quả khác nhau giữa máy 30 fps và 144 fps.
- `SortingGroup`: cả chiếc xe được xếp lớp như một hình. `LateUpdate` giữ ký hiệu trên nóc luôn đứng thẳng.

### `GarageView`
Hiện số xe còn lại, **không** hiện màu. Hết xe thì cửa đổi sang màu đóng, số là 0, nhưng hình vẫn nằm đó vì garage vẫn chắn ô.
Số dùng `TextMesh` với font có sẵn `LegacyRuntime.ttf`; chỉ có chữ số nên không gặp lỗi thiếu dấu tiếng Việt ([file 05](05_boot_webgl.md)).

### `HoldingBarView`: báo nguy hiểm
Thanh chỉ còn 1 chỗ trống hoặc đã đầy thì mọi ô đổi sang đỏ sẫm. Số xe lấy từ luật, không đếm hình, vì hình có thể còn xe chờ nổ.

### `ShapeSprites`
- Vẽ vào texture 64x64, màu trắng, tô màu bằng `SpriteRenderer.color`. Mỗi hình là một hàm trả khoảng cách từ điểm tới rìa; alpha giảm dần trong 1 pixel ở rìa nên cạnh không răng cưa.
- Ô bo góc cắt 9 mảnh: kéo dài mà góc không méo. Mảnh nhỏ thì vẽ ở cỡ gấp 4 rồi thu lại, vì ô 9 mảnh không nhỏ hơn hai góc bo được.
- **Không static**: project tắt nạp lại domain khi bấm Play (`m_EnterPlayModeOptions: 1`), biến static giữ giá trị cũ và trỏ vào texture đã mất.
- **Phải `Dispose`**: texture tạo bằng code không được bộ thu gom rác của C# dọn. `GameController.OnDestroy` gọi.

### `CarPalette`
Mỗi màu có màu hiển thị và một ký hiệu (tròn, tam giác, vuông, thoi, sao, dấu cộng) để người mù màu phân biệt được. Có 10 màu nhưng 6 ký hiệu: 6 màu đầu, cũng là 6 màu của 5 màn chính, mỗi màu một ký hiệu riêng;
bốn màu sau (pink, cyan, brown, white) dùng lại. Ký hiệu trên xe sáng màu thì tối, trên xe tối màu thì trắng.

### `GameController`
- **`StartLevel`**: chơi lại và đổi màn cùng đi qua đây. Huỷ `BoardView` cũ thì mọi xe và coroutine của nó mất theo.
- **Phải dừng `_resultRoutine`**: coroutine này nằm trên `GameController`, không bị huỷ theo `BoardView`. Nếu vừa thua mà bấm Restart ngay, coroutine cũ sẽ hiện "Game Over" đè lên ván mới.
- **`FitCamera`**: `orthographicSize` là nửa chiều cao nhìn thấy. Tính chiều cao cần theo chiều dọc và theo chiều ngang, lấy số lớn hơn. Gọi mỗi khung hình vì cửa sổ trình duyệt có thể đổi cỡ.

### `TapArea` và `GameHud`
- `TapArea` là `Image` trong suốt nằm dưới mọi nút, dùng chung EventSystem. Nút và bảng tự che bãi xe; mỗi ngón tay là một sự kiện riêng. Báo ngay lúc nhấn xuống. Chỉ nhận nút Left, vì trên web chuột phải mở menu trình duyệt.
- `GameHud` chỉ hiện chữ và báo nút nào được bấm. Nút chọn màn sinh theo số màn đọc được, nên có màn 6 thì tự có nút thứ 6.

## 4. Ví dụ chạy tay với level_01.json

**Dựng hình.** Bãi 3x4. Ô (x, y) có tâm ở (x - 1; y - 1,5). Đường: y = -2,65. Thanh chờ 7 ô, tâm y = -4, các ô ở x = -3, -2, ..., 3.
`ContentRect` rộng 8,3, cao 7,55 (từ -5,05 tới 2,5). Chiều rộng do thanh chờ quyết định, không phải do bãi.

**Camera** (tiêu đề cao 150 đơn vị UI):

| Màn hình | Phần tiêu đề | Cần theo chiều dọc | Cần theo chiều ngang | `orthographicSize` |
|---|---|---|---|---|
| 1920x1080 | 150/1080 = 0,139 | 7,55 / 0,861 = **8,77** | 8,3 / 1,778 = 4,67 | 4,38 |
| 1080x1920 | 150/1920 = 0,078 | 7,55 / 0,922 = 8,19 | 8,3 / 0,5625 = **14,76** | 7,38 |

**Chạm xe bị chặn.** Nhấn vào điểm (0; 0,5): x = floor(0 + 1,5) = 1, y = floor(0,5 + 2) = 2 → ô (1,2), xe 4. `Tap` trả `Blocked` → xe lắc 0,18 giây. Xong.

**Nước đầu (2,0).** Nhấn (1; -1,5) → ô (2,0), xe 11. `Path` rỗng, nên lối chỉ gồm ô của xe và điểm mặt đường (1; -2,5): chạy 1 ô, 1/16 = 0,06 giây, rồi bay vào thanh 0,2 giây.
`RefreshCars`: xe 8 ở (2,1) sáng lên và phồng nhẹ.

**Nước 10 (1,3)**, xe đỏ 1: `Path` = (1,2) (1,1) (1,0), thêm mặt đường là 4 ô, 4/16 = 0,25 giây.

**Chạm nhanh ba nước cuối**, khi bộ ba đỏ **chưa kịp nổ** (bảng nước đi ở [file 04](04_game_session.md)):

| Chạm | Thanh của luật sau đó | `InsertIndex` | Vị trí trên hình | Danh sách hình `_cars` |
|---|---|---|---|---|
| (1,3) | [B4] | 2 | 2 | [R5, R3, R1, B4], ba xe đỏ vào `_matched` |
| (2,3) | [B4, B2] | **1** | **4** | [R5, R3, R1, B4, B2] |
| (0,3) | trống | **2** | **5** | [R5, R3, R1, B4, B2, B0], ba xe xanh cũng vào `_matched` |

Luật nói "vị trí 1", nhưng ba xe đỏ chờ nổ còn trên hình. Chèn thẳng vào 1 thì xe xanh chen giữa các xe đỏ. `ToVisualIndex` bỏ qua ba xe đỏ, đếm B4, ra vị trí 4.

Nước cuối có `EndedGame = true`. `ShowResultWhenSettled` đợi `IsBusy` thành `false`, thêm 0,35 giây, rồi hiện "Level Cleared!", "Finished in 12 moves.", nút "Next Level".

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Phải chờ animation mới chạm tiếp được | Luật xong ngay, hình diễn sau |
| Chạm nhanh làm xe chèn sai chỗ | `ToVisualIndex` không đếm xe chờ nổ |
| Bộ ba nổ khi xe thứ ba chưa tới | `PopWhenReady` đợi cả 3 |
| Chạm xe vừa được garage nhả, xe cắt chéo qua tường | `route` bắt đầu từ ô của chính xe |
| Bảng "Game Over" đè lên ván mới | Dừng `_resultRoutine` trong `StartLevel` |
| Bảng kết quả hiện khi xe còn bay | Đợi `IsBusy` |
| Bấm nút mà xe phía dưới cũng chạy | `TapArea` nằm dưới các nút trong cùng EventSystem |
| Xoay màn hình làm bãi bị cắt | `FitCamera` mỗi khung hình |
| Mọi nút chọn màn gửi cùng một chỉ số | `int index = i` riêng từng vòng lặp |
| Lần Play thứ hai mất hình | `ShapeSprites` không static |

**Giới hạn đã biết:** chạm rất nhanh thì danh sách hình có thể tạm dài hơn 7 (xe chờ nổ cộng xe mới), xe cuối nằm lố ra ngoài khay một lúc rồi trượt về. Chỉ là hình, luật không sai.

**Test (nói cho đúng):** 53 trường hợp test EditMode đều của Core, **không** test lớp hiển thị. Trong repo chưa có test tự động nào cho phần hình.

### Nếu phỏng vấn nhờ sửa nhanh

| Muốn | Sửa |
|---|---|
| Xe chạy nhanh/chậm hơn | `DriveSpeed`, `MaxDriveTime` trong `CarView.cs` |
| Bay vào thanh, nổ, chui khỏi garage | `FlyTime`, `PopTime`, `GarageExitTime` |
| Lắc mạnh hơn | `ShakeDistance`, `ShakeTime` |
| Xe bị chặn tối hơn | `BlockedBrightness` |
| Thời gian chờ bảng kết quả | `ResultDelay` trong `GameController.cs` |
| Thêm màu, ví dụ `M` = mint | `CarColors.FromLetter`, `CarPalette.Get`, `COLORS` trong `level_solver.py`. Quên `CarPalette` thì xe hiện màu xám |
| Thêm màn 6 | Chỉ thêm file JSON, xem [file 02](02_level_loader.md) và [file 07](07_solver_va_thiet_ke_man.md) |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Người chơi chạm liên tiếp khi xe đang chạy thì sao?**
   Gợi ý: luật xong trong khung hình chạm nên lần sau luôn dựa trên trạng thái đúng. Hình trễ, nên có danh sách riêng và `ToVisualIndex`. Kể ví dụ (2,3): luật vị trí 1, hình vị trí 4.

2. **Làm sao người chơi biết xe nào ra được?**
   Gợi ý: xe ra được thì sáng và bật đèn. `RefreshCars` hỏi `GridBoard.CanExit`, không tự tính, nên hình không thể lệch luật.

3. **`1 - Mathf.Exp(-k * Time.deltaTime)` để làm gì?**
   Gợi ý: tốc độ trượt như nhau ở mọi fps. `Lerp(a, b, k * dt)` thì phụ thuộc số khung hình.

4. **Làm sao vừa màn hình ngang lẫn dọc?**
   Gợi ý: lấy số lớn hơn giữa chiều cao cần theo hai chiều. Với level_01, màn ngang bị giới hạn bởi chiều cao (4,38), màn dọc bởi chiều rộng thanh chờ (7,38).

5. **Garage che thông tin màu thế nào? Người chơi có thấy được không?**
   Gợi ý: `GarageView` chỉ nhận số lượng qua `ShowCount`; hình xe chỉ được tạo khi xe đã ra. `Garage` cũng không có hàm công khai nào để xem màu kế tiếp.
