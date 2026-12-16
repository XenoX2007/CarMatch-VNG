# 06. Chơi được 5 màn: lớp hiển thị và điều khiển

File (đều trong `Assets/Scripts/Game/`):

| File | Việc |
|------|------|
| `GameController.cs` | Điều phối: nạp màn, nhận chạm, đưa cho luật, đưa kết quả cho hình và chữ |
| `TapArea.cs` | Báo vị trí người chơi nhấn |
| `BoardView.cs` | Vẽ bãi, tường, đường, garage, xe, thanh chờ; diễn lại một lần chạm |
| `CarView.cs` | Hình một xe và các chuyển động của nó |
| `Tween.cs` | `Tween.Run` và các đường cong `Ease` |
| `GarageView.cs` | Hình garage: cửa và số xe còn lại |
| `HoldingBarView.cs` | Thanh chờ trên màn hình |
| `Burst.cs` | Chùm mảnh nhỏ bắn ra khi ghép 3 và khi thắng |
| `GameHud.cs` | Màn hình bắt đầu, HUD, gợi ý, bảng kết quả, bảng chọn màn |
| `BubbleUi.cs`, `BubbleButton.cs`, `BubbleTheme.cs` | Khối dựng sẵn, nút phồng và bảng màu của giao diện, xem [file 09](09_ui_bubble.md) |
| `SkyBubbles.cs` | Bong bóng trôi phía sau bãi xe |
| `GameSounds.cs` | Âm thanh, xem [file 08](08_am_thanh.md) |
| `TapHint.cs` | Mũi tên nhún chỉ vào một xe, chỉ ở màn 1 |
| `ShapeSprites.cs` | Vẽ hình tròn, 6 ký hiệu và 6 icon bằng code (không có file ảnh) |
| `CarPalette.cs` | Đổi tên màu thành màu hiển thị và ký hiệu trên nóc xe |

Scene: `Assets/Scenes/Game.unity`. Viết lần đầu ở `7df3e0a`, đổi theo luật lưới + garage ở `33ec072`, thêm tween, âm thanh, hiệu ứng và màn hình bắt đầu ở `0935b7b`,
hàng đợi trên đường ở `846210a`, giao diện Bubble ở `2e03dc8`, `d9d43d3`, `c8cb5fc`, `cb26845`. Hình dáng, màu và cách xếp HUD giải thích ở [file 09](09_ui_bubble.md); file này nói về điều khiển và chuyển động.
Tên game là **Car Parking**, lấy từ `productName` trong build profile Web.

## 1. Mục đích

Các file 01–04 có luật nhưng chưa nhìn thấy gì. Phần này vẽ bãi xe, nhận chạm, cho xe chạy ra đường rồi bay vào thanh chờ, ghép 3 thì nổ, hiện bảng thắng/thua,
chơi lại và chọn màn. Nguyên tắc xuyên suốt: **lớp hiển thị không tự tính luật**, chỉ hỏi `GameSession` và `GridBoard` rồi diễn lại.

## 2. Luồng chạy

### Khi mở game
1. `GameController.Start()` tạo `ShapeSprites` và `GameSounds`.
2. `hud.Build(...)` dựng mọi nút và bảng bằng code, đang ẩn; tạo `SkyBubbles`; nghe các nút và `TapArea`, hiện "Loading levels...".
3. `await LevelLoader.LoadAllAsync(...)` ([file 02](02_level_loader.md)). Không có màn nào thì hiện "No playable levels."; file lỗi thì hiện lỗi, các màn khác vẫn chơi được.
4. `hud.BuildLevelButtons(...)`, rồi `StartLevel(0)`: tạo `GameSession`, `BoardView`, mũi tên `TapHint` (chỉ màn đầu), chỉnh camera.
5. `hud.ShowStart()` phủ màn hình bắt đầu lên trên: tên game (`Application.productName`) và "Tap to Start". Chạm thì màn hình này tắt, màn 1 đã sẵn bên dưới.
   Lần chạm này cũng giúp trình duyệt cho phép phát tiếng ([file 08](08_am_thanh.md)).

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
    G->>B: IsCarLeavingGarage(cell)? Có thì bỏ qua lần chạm
    G->>S: Tap(cell)
    S-->>G: TapResult (luật đã xong)
    G->>B: Play(result, Bar)
    alt Exited
        B->>C: DriveOut(route, tiếng khi đỗ)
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
        G->>G: ShowResultWhenSettled: đợi hình xong + 0,35 giây<br/>thắng: pháo giấy, đợi 0,9 giây; rồi hiện bảng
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
     Xe mới luôn đứng **sau** bộ ba đang chờ nổ, để bộ ba không bị đẩy sang phải ngay trước khi nổ. Ví dụ bộ ba xanh chờ nổ, luật nói xe đỏ mới ở vị trí 0: trên hình nó vào vị trí 3.
  4. **`PopWhenReady`**: đợi đủ cả 3 xe nằm yên rồi mới cho nổ.
- Lựa chọn bị loại: khoá chạm tới khi animation xong. Dễ viết hơn nhưng game bị ì, trái yêu cầu "điều khiển mượt".

### `Tween.cs`: tự viết, không dùng thư viện
`Tween.Run(seconds, ease, apply)` là một coroutine ngắn: mỗi khung hình tính tiến độ thời gian `t` từ 0 tới 1, uốn qua hàm `ease`, rồi gọi `apply` với kết quả.
`t` bị chặn ở 1 nên lần gọi cuối luôn đúng ở đích, không dừng lưng chừng dù khung hình dài ngắn khác nhau.

| Đường cong | Cảm giác | Dùng ở |
|---|---|---|
| `Ease.Out` | nhanh rồi chậm dần | bay vào thanh, chui khỏi garage, nhấc bộ ba, nhấn nút |
| `Ease.In` | chậm rồi nhanh dần | bộ ba chụm vào giữa, co lại |
| `Ease.SoftIn` | lấy đà, không phanh ở cuối | xe chạy ra đường |
| `Ease.OutBack` | vượt đích một chút rồi lùi lại | bảng kết quả bật ra, nút nảy lại, huy hiệu garage nảy |
| `Ease.Bump` | đi rồi quay về (0 → 1 → 0) | xe phồng, xe lún, thanh chờ báo nguy hiểm |
| `Ease.Linear` | đều | xe lắc (hàm sin tự tính trong `apply`) |

`OutBack` trả giá trị lớn hơn 1, nên chỗ dùng nó phải là `LerpUnclamped`; `Lerp` thường chặn ở 1 và làm mất cú nảy.

**Vì sao không dùng DOTween hay PrimeTween?** Minh chọn giữ bản tự viết: game có ít đối tượng chuyển động, cả file khoảng 50 dòng nên giải thích và sửa tại chỗ được,
và không thêm phụ thuộc khi sát hạn. Đánh đổi: thư viện có sẵn chuỗi tween, trì hoãn, huỷ hàng loạt, và nhiều đường cong hơn; game lớn hơn thì nên dùng.
**Chưa đo bằng Profiler**, nên đừng nói bản tự viết nhanh hơn. Mỗi lần gọi có cấp phát nhỏ (coroutine và hàm lambda).

### `BoardView`
- Tâm bãi ở gốc (0,0), mỗi ô 1 đơn vị. Đường nằm ở hàng y = -1, ngay dưới bãi.
- **`WorldToCell`** chỉ dời gốc rồi làm tròn xuống. Không cần Collider: ô là ra ngay, và "xe ở đâu" chỉ có một nguồn là `GridBoard`.
- **`Play`** dựng lối đi: ô của chính xe, các ô trong `Path`, rồi **thêm một ô mặt đường** (y = -1) mà luật không biết tới.
  Bắt đầu từ ô của chính xe để xe còn đang chui khỏi garage phải ra hết cửa rồi mới rẽ, không cắt chéo qua tường.
- **`RefreshCars`** chạy sau mỗi nước đi: hỏi `CanExit` từng xe để bật/tắt đèn. Một nước đi có thể mở lối cho nhiều xe.
- **`IsCarLeavingGarage`**: xe vừa được garage nhả, còn đang chui ra (0,2 giây), thì `GameController.OnPressed` bỏ qua lần chạm vào nó.
  Lý do: chạm đúp lỡ tay sẽ lấy luôn xe thứ hai khi người chơi chưa kịp thấy màu, mất oan một chỗ trên thanh.
  **Vì sao chặn ở lớp hiển thị chứ không ở Core?** Với luật, xe đã ở ô trước cửa và lấy được ngay; "chưa kịp thấy" là chuyện của hình và thời gian, mà Core không biết thời gian. Nhờ vậy solver và test không đổi.
  Các xe khác vẫn chạm được bình thường trong lúc đó.
- **`ShowTapHint`**: ở màn đầu, một mũi tên nhún dưới cột của xe ra được đầu tiên trong danh sách. Lấy được xe đầu tiên thì mũi tên biến mất.
- Garage tra bằng `Dictionary<Garage, GarageView>`, xe tra bằng `Id`.

### `CarView`
- **Sáng/tối**: xe ra được thì sáng và bật đèn; xe bị chặn thì mọi phần pha 45% về màu ô trống (`BlockedFade` = 0,45, `BubbleTheme.Cell`) và tắt đèn (tương đương xe mở/nhắm mắt ở game gốc).
  Trước đây nhân màu với 0,62 cho tối đi, nhưng vàng thành ô-liu, cam thành nâu, khó nhận màu. Pha về màu ô thì xe như chìm vào nền mà vẫn nhận ra màu, và người chơi cần biết màu để tính trước. Vừa được mở lối thì phồng nhẹ 8% (`Ease.Bump`).
- **`DriveOut`**: tween theo **quãng đường**, không theo từng đoạn. Cộng chiều dài cả lối, `Ease.SoftIn` cho biết đã đi bao nhiêu phần quãng đường, rồi đổi quãng đường đó thành một điểm trên đường gấp khúc.
  Nhờ vậy xe tăng tốc một mạch qua các khúc cua; nếu tween từng đoạn riêng thì tới mỗi góc xe lại lấy đà từ đầu.
  Thời gian chạy = `Clamp(length / DriveSpeed, MinDriveTime, MaxDriveTime)`: trung bình 16 ô/giây, ngắn nhất 0,14 giây (lối 1 ô vẫn kịp nhìn thấy), dài nhất 0,45 giây (lối dài không bắt người chơi đợi).
  Với `SoftIn`, tốc độ lúc đầu bằng 0,4 và lúc cuối bằng 1,6 lần tốc độ trung bình.
- **Bay vào thanh** trong 0,2 giây, đọc `SlotPosition` mỗi khung hình vì chỗ đến có thể bị xe khác đẩy đi.
- **Lún khi đỗ**: vừa tới nơi thì bè ngang 14% và thấp xuống 14% rồi trở lại, và gọi `onParked` để phát tiếng đúng lúc chạm thanh.
- **Ghép 3 (`Pop`)** gồm ba bước: nhấc lên (0,08 giây), chụm về giữa bộ ba nhanh dần (0,14 giây), co lại rồi biến mất (0,08 giây). Tổng 0,3 giây.
- **`LeaveGarage`**: xe hiện ra ở garage rồi trượt xuống ô trước cửa. Nó giữ lớp vẽ 10, thấp hơn garage (12), nên trông như chui ra từ dưới mái. Xe đang chạy ra ở lớp 20, trên tất cả.
- **`StartMove`** thay chuyển động cũ và chạy tiếp từ vị trí hiện tại, nên không giật. Hiện chạm xe đang chui khỏi garage bị bỏ qua, nhưng hàm này vẫn đúng nếu sau này bỏ phần chặn đó.
- **Hai "kênh" chuyển động**: `_move` cho vị trí thật của xe; `_reaction` (lắc, phồng, lún) chỉ tác động lên đối tượng con `_visual`. Nhờ vậy lắc không làm lệch vị trí thật.
- **Trượt trên thanh không phụ thuộc fps** (chỉ khi đã đỗ và không có chuyển động khác). Không dùng tween vì đích đổi liên tục, không có điểm bắt đầu và kết thúc cố định: `Lerp(vị trí, đích, 1 - e^(-16*dt))`. Phần đường còn lại sau mỗi khung hình là `e^(-16*dt)`; nhân dồn lại chỉ phụ thuộc tổng thời gian.
  Cách hay gặp `Lerp(a, b, k*dt)` cho kết quả khác nhau giữa máy 30 fps và 144 fps.
- `SortingGroup`: cả chiếc xe được xếp lớp như một hình. `LateUpdate` giữ ký hiệu đứng thẳng, môi luôn ở phía dưới màn hình và bóng luôn ở góc trên trái, dù xe quay hướng nào ([file 09](09_ui_bubble.md)).

### `GarageView`
Hiện số xe còn lại, **không** hiện màu. Hết xe thì garage nhạt màu đi, số là 0, nhưng hình vẫn nằm đó vì garage vẫn chắn ô.
Mỗi lần nhả xe, huy hiệu số nảy từ cỡ 1,25 về 1. Số dùng `TextMesh` với font Fredoka; màu chữ phải đổi sang linear trước, lý do ở [file 09](09_ui_bubble.md).

### `HoldingBarView`: xếp chỗ và báo nguy hiểm
- **`Layout`**: mỗi xe cách nhau 1 ô, và khay không bao giờ có nhiều xe hơn số chỗ (7). Chạm nhanh thì danh sách hình có thể dài hơn 7 (bộ ba chờ nổ cộng xe mới); xe chưa có chỗ (`HasSlot = false`) chạy ra tới đường rồi xếp hàng trong `_queue`, bộ ba nổ xong mới bay vào. Ai chạm trước vào trước, đúng thứ tự của luật, nên không thể kẹt: khay kín mà còn xe đang đợi thì trong khay chắc chắn có một bộ ba sắp nổ.
  Ví dụ khay có 7 xe, trong đó có một bộ ba chờ nổ, và người chơi chạm thêm 2 xe khác màu: 2 xe đó đợi trên đường. Bộ ba nổ xong, khay còn 4 xe, cả hai bay vào thành 6.
  Hàng đợi dài hơn 7 xe thì các xe trên đường đứng sát lại để không tràn khỏi mặt đường.
- **Báo nguy hiểm**: thanh chỉ còn 1 chỗ trống hoặc đã đầy thì mọi ô đổi sang hồng nhạt, khay có viền đỏ, và thanh phồng nhẹ 5% một lần lúc **vừa vào** vùng này (`_inDanger` nhớ trạng thái cũ).
  Số xe lấy từ luật, không đếm hình, vì hình có thể còn xe chờ nổ.
- **`TrioPopped`**: báo bộ ba vừa biến mất ở đâu, màu gì. `BoardView` nghe để phát tiếng và bắn `Burst`.

### `Burst`
Một chùm mảnh nhỏ: bong bóng tròn khi ghép 3, giấy vuông khi thắng màn. Vị trí mỗi mảnh tính thẳng từ tuổi của chùm: `vận tốc × t - ½ × trọng lực × t²`, không cộng dồn từng khung hình và không cần physics.
Góc bắn chia đều quanh vòng tròn rồi lệch ngẫu nhiên, để chùm không dồn về một phía. Nửa sau các mảnh nhỏ dần, hết giờ thì tự huỷ.
Ghép 3: 8 bong bóng cùng màu xe. Thắng màn (`Celebrate`): 60 mảnh sáu màu. `Random` ở đây chỉ dùng cho hình, không ảnh hưởng luật.

### `ShapeSprites`
- Vẽ vào texture màu trắng (hình tròn 256x256, ký hiệu và icon 64x64), tô màu khi dùng. Mỗi hình là một hàm trả khoảng cách từ điểm tới rìa; alpha giảm dần trong 1 pixel ở rìa nên cạnh không răng cưa.
- Mọi khối bo góc dùng chung một hình tròn cắt 9 mảnh. Cách hoạt động và công thức có ví dụ số ở [file 09](09_ui_bubble.md).
- Có mipmap (các bản thu nhỏ sẵn) để hình to thu thành đèn xe bé tí vẫn mịn.
- **Không static**: project tắt nạp lại domain khi bấm Play (`m_EnterPlayModeOptions: 1`), biến static giữ giá trị cũ và trỏ vào texture đã mất.
- **Phải `Dispose`**: texture tạo bằng code không được bộ thu gom rác của C# dọn. `GameController.OnDestroy` gọi.

### `CarPalette`
Mỗi màu có màu thân, màu môi và một ký hiệu (tròn, tam giác, vuông, thoi, sao, dấu cộng) để người mù màu phân biệt được. Có 10 màu nhưng 6 ký hiệu: 6 màu đầu, cũng là 6 màu của 5 màn chính, mỗi màu một ký hiệu riêng;
bốn màu sau (pink, cyan, brown, white) dùng lại. Ký hiệu luôn trắng, có viền màu môi để đọc được cả trên xe vàng.

### `GameController`
- **`StartLevel`**: chơi lại và đổi màn cùng đi qua đây. Huỷ `BoardView` cũ thì mọi xe và coroutine của nó mất theo.
- **Phải dừng `_resultRoutine`**: coroutine này nằm trên `GameController`, không bị huỷ theo `BoardView`. Nếu vừa thua mà bấm Restart ngay, coroutine cũ sẽ hiện "Game Over" đè lên ván mới.
- **`ShowResultWhenSettled`**: thắng thì pháo giấy và tiếng thắng trước, 0,9 giây sau mới hiện bảng, vì bảng nằm trên sẽ che mất pháo giấy. Thua thì phát tiếng thua và hiện bảng luôn.
- **Thua** thì bảng hiện lý do ("The bar is full!") và số xe còn lại ("Cars left"), tính cả xe trong garage.
- **`FitCamera`**: `orthographicSize` là nửa chiều cao nhìn thấy. `hud.Arrange` trả về phần màn hình mà HUD chừa ra; `FitCamera` tính chiều cao cần theo chiều dọc và theo chiều ngang **của phần đó**, lấy số lớn hơn, rồi dời camera cho nội dung nằm giữa phần đó. Gọi mỗi khung hình vì cửa sổ trình duyệt có thể đổi cỡ.

### `TapArea`, `GameHud`, `BubbleButton`
- `TapArea` là `Image` trong suốt nằm dưới mọi nút (có sẵn trong scene; HUD được thêm sau nên nằm trên), dùng chung EventSystem. Nút và bảng tự che bãi xe; mỗi ngón tay là một sự kiện riêng. Báo ngay lúc nhấn xuống. Chỉ nhận nút Left, vì trên web chuột phải mở menu trình duyệt.
- `GameHud` chỉ hiện chữ và báo nút nào được bấm. Trên HUD có nút Menu (mở bảng Levels), loa và Restart; trong bảng kết quả có nút "Levels". Hàm `OnClick` gắn chung tiếng bấm, làm việc trước rồi mới phát tiếng. Nút chọn màn sinh theo số màn đọc được, nên có màn 6 thì tự có nút thứ 6.
- `BubbleButton`: nhấn thì mặt nút lún xuống và nhỏ còn 96%, thả thì nảy lại. Nút có thể bị tắt ngay khi được bấm (ví dụ "Next Level"), coroutine dừng theo, nên `OnDisable` trả về trạng thái gốc.

## 4. Ví dụ chạy tay với level_01.json

**Dựng hình.** Bãi 3x4. Ô (x, y) có tâm ở (x - 1; y - 1,5). Đường: y = -2,65. Thanh chờ 7 ô, tâm y = -4, các ô ở x = -3, -2, ..., 3.
`ContentRect` rộng 8,3, cao 7,55 (từ -5,05 tới 2,5). Chiều rộng do thanh chờ quyết định, không phải do bãi.

**Camera.** Vùng trống là phần màn hình `hud.Arrange` chừa cho bãi xe (cách tính ở [file 09](09_ui_bubble.md)):

| Màn hình | HUD | Vùng trống (rộng x cao) | Cần theo chiều dọc | Cần theo chiều ngang | `orthographicSize` |
|---|---|---|---|---|---|
| 1920x1080 | ở hai góc | 0,603 x 1 | 7,55 / 1 = 7,55 | 8,3 / (0,603 × 1,778) = **7,74** | 3,87 |
| 1080x1920 | một hàng trên | 1 x 0,855 | 7,55 / 0,855 = 8,83 | 8,3 / 0,5625 = **14,76** | 7,38 |

**Chạm xe bị chặn.** Nhấn vào điểm (0; 0,5): x = floor(0 + 1,5) = 1, y = floor(0,5 + 2) = 2 → ô (1,2), xe 4. `Tap` trả `Blocked` → xe lắc ngang 0,12 ô trong 0,18 giây và có tiếng trầm. Xong.

**Mũi tên chỉ dẫn.** `GetMovableCars()` trả xe 9, 10, 11; xe đầu tiên là 9 ở (0,0), nên mũi tên nằm trên mặt đường ở (-1; -2,5), nhún lên tối đa 0,22 ô. Người chơi không bắt buộc lấy đúng xe đó.

**Nước đầu (2,0).** Nhấn (1; -1,5) → ô (2,0), xe 11. `Path` rỗng, nên lối chỉ gồm ô của xe và điểm mặt đường (1; -2,5): dài 1 ô. 1/16 = 0,06 giây, nhỏ hơn mức thấp nhất nên chạy 0,14 giây, rồi bay vào thanh 0,2 giây và lún nhẹ.
`RefreshCars`: xe 8 ở (2,1) sáng lên và phồng nhẹ.

**Nước 10 (1,3)**, xe đỏ 1: `Path` = (1,2) (1,1) (1,0), thêm mặt đường là 4 ô, 4/16 = 0,25 giây. Nửa thời gian đầu xe mới đi được `SoftIn(0,5)` = 0,35 quãng đường, tức 1,4 ô; nửa sau đi 2,6 ô.

**Chạm nhanh ba nước cuối**, khi bộ ba đỏ **chưa kịp nổ** (bảng nước đi ở [file 04](04_game_session.md)):

| Chạm | Thanh của luật sau đó | `InsertIndex` | Vị trí trên hình | Danh sách hình `_cars` |
|---|---|---|---|---|
| (1,3) | [B4] | 2 | 2 | [R5, R3, R1, B4], ba xe đỏ vào `_matched` |
| (2,3) | [B4, B2] | **1** | **4** | [R5, R3, R1, B4, B2] |
| (0,3) | trống | **2** | **5** | [R5, R3, R1, B4, B2, B0], ba xe xanh cũng vào `_matched` |

Luật nói "vị trí 1", nhưng ba xe đỏ chờ nổ còn trên hình. Chèn thẳng vào 1 thì xe xanh chen giữa các xe đỏ. `ToVisualIndex` bỏ qua ba xe đỏ, đếm B4, ra vị trí 4.

Nước cuối có `EndedGame = true`. `ShowResultWhenSettled` đợi `IsBusy` thành `false`, thêm 0,35 giây, bắn pháo giấy, 0,9 giây sau hiện "Level Complete!", "All cars parked!", nút "Next Level".
Nếu thua, bảng hiện "Game Over", "The bar is full!" và ví dụ "8 / Cars left" (tính cả xe trong garage).

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Phải chờ animation mới chạm tiếp được | Luật xong ngay, hình diễn sau |
| Chạm nhanh làm xe chèn sai chỗ | `ToVisualIndex` không đếm xe chờ nổ |
| Bộ ba nổ khi xe thứ ba chưa tới | `PopWhenReady` đợi cả 3 |
| Chạm đúp lấy luôn xe garage vừa nhả khi chưa kịp thấy màu | `IsCarLeavingGarage` trong `OnPressed` |
| Xe bắt đầu chạy khi chưa đúng tâm ô thì cắt chéo qua tường | `route` bắt đầu từ ô của chính xe |
| Xe mới đẩy bộ ba sang bên ngay trước khi nổ | `ToVisualIndex` xếp xe mới sau bộ ba |
| Xe bị chặn khó nhận ra màu | Pha về màu ô trống thay vì nhân tối |
| Bảng "Game Over" đè lên ván mới | Dừng `_resultRoutine` trong `StartLevel` |
| Bảng kết quả hiện khi xe còn bay | Đợi `IsBusy` |
| Bấm nút mà xe phía dưới cũng chạy | `TapArea` nằm dưới các nút trong cùng EventSystem |
| Pháo giấy bị bảng kết quả che | Đợi `CelebrateTime` rồi mới hiện bảng |
| Chạm nhanh làm khay có nhiều xe hơn số chỗ | Xe mới xếp hàng trên đường, có chỗ mới vào (`HoldingBarView.Layout`) |
| Nút bị tắt giữa lúc đang lún, lần sau hiện ra vẫn lún | `BubbleButton.OnDisable` |
| Xoay màn hình làm bãi bị cắt | `FitCamera` và `GameHud.Arrange` mỗi khung hình |
| Mọi nút chọn màn gửi cùng một chỉ số | `int index = i` riêng từng vòng lặp |
| Lần Play thứ hai mất hình | `ShapeSprites` không static |

**Test (nói cho đúng):** 53 trường hợp test EditMode đều của Core, **không** test lớp hiển thị. Trong repo chưa có test tự động nào cho phần hình.

### Nếu phỏng vấn nhờ sửa nhanh

| Muốn | Sửa |
|---|---|
| Xe chạy nhanh/chậm hơn | `DriveSpeed` (lớn là nhanh) trong `CarView.cs`. Lối ngắn và dài bị chặn bởi `MinDriveTime`, `MaxDriveTime`, nên có khi phải sửa cả hai |
| Đổi kiểu tăng tốc | Đổi `Ease.SoftIn` trong `DriveOutRoutine`, ví dụ sang `Ease.Linear` (đều) hoặc `Ease.In` (lấy đà mạnh hơn). Đừng dùng `OutBack` ở đây: `Lerp` sẽ chặn phần vượt đích |
| Thêm đường cong mới | Thêm một hàm vào `Ease`: nhận 0..1, trả 0 ở đầu và 1 ở cuối |
| Bay vào thanh, chui khỏi garage, lún | `FlyTime`, `GarageExitTime`, `SquashTime` |
| Ghép 3 | `LiftTime`, `LiftHeight`, `GatherTime`, `PopTime` |
| Thanh dồn nhanh hơn | `SlideSharpness` (lớn là nhanh) |
| Nhiều hay ít mảnh pháo giấy | Các số trong `Burst.Play(...)` ở `BoardView.Celebrate` và `OnTrioPopped`: số mảnh, tốc độ, thời gian, trọng lực |
| Âm lượng, cao độ một tiếng | Các `Note` trong `GameSounds.Awake`, xem [file 08](08_am_thanh.md) |
| Lắc mạnh hơn | `ShakeDistance`, `ShakeTime` |
| Xe bị chặn nhạt hơn hay rõ hơn | `BlockedFade` (0 = giữ nguyên màu, 1 = trùng màu ô trống) |
| Cho chạm ngay cả khi xe đang chui khỏi garage | Bỏ điều kiện `IsCarLeavingGarage` trong `GameController.OnPressed`, hoặc giảm `GarageExitTime` |
| Mũi tên chỉ dẫn ở màn khác | Điều kiện `index == 0` trong `StartLevel`; kiểu nhún ở đầu `TapHint.cs` |
| Thời gian chờ bảng kết quả | `ResultDelay`, `CelebrateTime` trong `GameController.cs` |
| Đổi sắc một màu có sẵn | Màu xe: hai số hex (thân, môi) trong `CarPalette.Get`. Nền, tường, đường, garage, nút: `BubbleTheme.cs` |
| Đổi tên game | `productName` trong build profile Web |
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
   Gợi ý: lấy số lớn hơn giữa chiều cao cần theo hai chiều. HUD chừa ra bao nhiêu thì tính trong bấy nhiêu: màn ngang HUD nằm ở hai góc, màn dọc thành một hàng trên cùng. Với level_01, 1920x1080 ra 3,87 và 1080x1920 ra 7,38; cả hai do bề rộng thanh chờ quyết định.

5. **Garage che thông tin màu thế nào? Người chơi có thấy được không?**
   Gợi ý: `GarageView` chỉ nhận số lượng qua `ShowCount`; hình xe chỉ được tạo khi xe đã ra. `Garage` cũng không có hàm công khai nào để xem màu kế tiếp.

Câu hỏi thêm hay gặp: **"Sao không dùng DOTween?"** Trả lời theo phần `Tween.cs` ở mục 3: ít đối tượng chuyển động, tự viết thì hiểu và sửa được ngay, không thêm phụ thuộc sát hạn. Nói thật là chưa đo hiệu năng so với thư viện.
