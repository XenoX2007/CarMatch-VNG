# 09. Giao diện Bubble

Đặc tả: `Docs/UI_BUBBLE.md`. Code (đều trong `Assets/Scripts/Game/`):

| File | Việc |
|------|------|
| `BubbleTheme.cs` | Mọi màu của giao diện |
| `ShapeSprites.cs` | Vẽ texture: một hình tròn, 6 ký hiệu, 6 icon; dựng khối bo góc từ hình tròn |
| `BubbleUi.cs` | Dựng phần uGUI: khối, chữ, nút |
| `BubbleButton.cs` | Nút lún khi nhấn, nảy khi thả |
| `GameHud.cs` | HUD, bảng thắng/thua/chọn màn, màn bắt đầu; tự vừa màn hình (`Arrange`) |
| `CarPalette.cs`, `CarView.cs` | Màu và hình xe |
| `GarageView.cs`, `HoldingBarView.cs` | Garage, thanh chờ |
| `SkyBubbles.cs` | Bong bóng trôi phía sau |

Commit: `2e03dc8` (nền tảng), `d9d43d3` (HUD và bảng), `c8cb5fc` (bãi xe), `cb26845` (bong bóng trôi, màn bắt đầu).

## 1. Mục đích

Đổi vẻ ngoài sang kiểu "bong bóng": tròn, phồng, bóng, vui mắt. Không đổi luật, không đổi dữ liệu màn. Mọi hình vẫn vẽ bằng code nên không có file ảnh; thứ duy nhất tải về là font Fredoka (giấy phép OFL).

## 2. Luồng chạy

```mermaid
flowchart TD
    A["GameController.Start"] --> B["new ShapeSprites:<br/>vẽ 13 texture, một lần"]
    B --> C["hud.Build: dựng HUD, 3 bảng, màn bắt đầu<br/>(đang ẩn)"]
    C --> D["SkyBubbles.Init: 10 bong bóng"]
    D --> E["nạp màn → BuildLevelButtons → StartLevel(0)"]
    E --> F["BoardView.Create: bãi, tường, garage, xe, khay"]
    F --> G["ShowStart: hiện Tap to Start"]
    G --> H["Mỗi khung hình"]
    H --> I["Update → FitCamera → hud.Arrange<br/>trả vùng trống, chỉnh camera"]
    H --> J["CarView.LateUpdate: đặt lại môi và bóng"]
    H --> K["SkyBubbles.LateUpdate: bong bóng trôi"]
```

## 3. Nguyên lý

### Môi + Thân + Bóng: vì sao trông phồng
Mắt đoán hình khối từ ánh sáng, và quen với ánh sáng chiếu từ trên xuống. Ba lớp phẳng là đủ giả khối:
1. **Môi**: bản đậm hơn, lệch xuống dưới. Mắt đọc nó là cạnh bên khuất sáng, nên khối có **bề dày**.
2. **Thân**: màu chính, đè lên môi.
3. **Bóng**: vệt trắng mờ 50% ở góc trên trái. Mắt đọc nó là ánh đèn phản chiếu trên mặt **cong và nhẵn**.

Điều kiện là mọi khối phải theo **cùng một hướng sáng**. Một chiếc xe có môi nằm ngang là lộ ngay.
Mảng lớn như bãi, đường, khay chỉ có môi + thân (`AddSlab`), không có bóng. Lựa chọn bị loại: gradient hoặc shader riêng. Đẹp hơn được, nhưng thêm thứ phải viết và giải thích.

### Sprite 9 mảnh: một hình tròn vẽ mọi khối
Cắt hình tròn 256x256 bằng 4 đường, viền rộng 127 pixel, được 9 mảnh:

```
góc | cạnh | góc      góc:  giữ nguyên hình (một phần tư hình tròn)
cạnh| giữa | cạnh     cạnh: chỉ kéo dài theo một chiều
góc | cạnh | góc      giữa: kéo cả hai chiều
```

Phần giữa chỉ có 2 pixel (256 - 2 × 127) nhưng đặc màu, nên kéo dài bao nhiêu cũng không vỡ. Vì vậy:
- hình vuông, góc nhỏ → khối bo góc (xe, ô);
- góc bằng nửa cạnh ngắn → **viên thuốc** (nút, dải tiêu đề);
- rộng = cao = 2 lần góc → **hình tròn** (đèn xe, bong bóng).

Nếu kéo giãn hình tròn bình thường, không cắt, nó thành hình bầu dục.

### `AddRound`: khối trong thế giới game (SpriteRenderer)
Sprite được tạo với 127 pixel = 1 đơn vị, nên **góc luôn rộng đúng 1 đơn vị**. Muốn góc rộng `radius` thì thu cả hình lại `radius` lần, và tăng `size` lên bấy nhiêu để cỡ cuối không đổi:

`size = (width, height) / radius`, `localScale = radius`

**Ví dụ thân xe** rộng 0,86, cao 0,8, góc 0,86 × 0,34 = 0,2924:
- `size` = (2,94; 2,74), `localScale` = 0,2924
- rộng thật: 2,94 × 0,2924 = 0,86. Góc thật: 1 × 0,2924 = 0,2924. Đúng.

**Ví dụ đèn xe** 0,14 x 0,14, góc 0,07: `size` = (2; 2), vừa đủ hai góc nên ra hình tròn.
Dòng `Mathf.Min(radius, cạnh ngắn / 2)` chặn góc lớn quá: `size` nhỏ hơn 2 thì hai góc không đủ chỗ. Nhờ đó có thể truyền góc "thật to" để lấy viên thuốc.

### `MakeRound`: khối trên giao diện (uGUI Image)
`Image` có sẵn một số để chỉnh bề rộng viền: `pixelsPerUnitMultiplier`.

`bề rộng viền = 127 / ((127 / 100) × multiplier) = 100 / multiplier`

(127/100: sprite có 127 pixel mỗi đơn vị, canvas tính 100.) Muốn viền bằng `radius` thì `multiplier = 100 / radius`.

**Ví dụ** ô chữ "Level 1" cao 120, góc 60: `multiplier` = 1,667; viền = 127 / (1,27 × 1,667) = 60. Bảng trắng góc 88: `multiplier` = 1,136.
Số 127 tự triệt tiêu, nên đổi cỡ texture không phải sửa công thức. Số 100 phải khớp `Reference Pixels Per Unit` của `CanvasScaler` trong scene (đang là 100).

### Vì sao `TextMesh` cần `.linear`
Project dùng không gian màu **Linear**: màu trong bảng màu là sRGB (cách máy lưu màu), phải đổi sang linear trước khi GPU tính toán, rồi đổi ngược lại khi hiện lên màn hình.
`SpriteRenderer` và uGUI tự đổi bước đầu. `TextMesh` thì không: nó đưa thẳng số sRGB cho GPU, nên màu chỉ bị đổi ở bước sau và **sáng lên**.

Ví dụ kênh đỏ của `Ink` là 0x24 = 36/255 = 0,141. Đáng lẽ GPU nhận 0,018. Nhận 0,141 thì màn hình hiện ra 105/255: chữ xanh đen `#24265A` thành xám xanh `#696CA0`.
Gán `color = Ink.linear` là đổi sẵn bước đầu. Chỉ số trên garage dùng `TextMesh`, vì nó nằm trong bãi xe chứ không trên canvas.

### Xe: môi và bóng tính lại mỗi khung hình
Xe quay (mũi xuống khi đỗ ở bãi, quẹo khi chạy, mũi lên khi vào khay) còn ánh sáng thì đứng yên. Nếu đặt môi một lần lúc tạo, xe vào khay sẽ có môi ở **trên đầu**.
`CarView.LateUpdate`:
- **Môi**: `InverseTransformDirection(Vector3.down)` trả lời câu "hướng xuống của màn hình, nhìn từ chiếc xe, là hướng nào?". Nhân với 0,06 ô là chỗ đặt môi.

| Xe quay | Vị trí môi tính theo xe | Trên màn hình |
|---|---|---|
| mũi xuống (180°) | (0; 0,06) | xuống 0,06 |
| mũi sang trái (90°) | (-0,06; 0) | xuống 0,06 |
| mũi lên (0°) | (0; -0,06) | xuống 0,06 |

- **Bóng và ký hiệu** là con của `_upright`; mỗi khung hình đặt `rotation = Quaternion.identity` nên luôn đứng thẳng.
- **Vì sao `LateUpdate`?** Nó chạy sau `Update` và các coroutine chuyển động, nên dùng đúng góc quay vừa đặt. Đặt trong `Update` thì trễ một khung hình.
- Môi cao hơn thân một chút (0,86 so với 0,8) và cùng tâm với thân, nên khi xe đứng, môi lộ ra khoảng 0,06 + 0,03 = 0,09 ô ở dưới; khi xe nằm ngang thì lộ 0,06 ô.

Cái giá là mỗi xe vài phép tính mỗi khung hình, màn nhiều nhất có 39 xe. Chưa đo bằng Profiler.

**`SetCanExit`**: xe ra được có đèn và quầng sáng nhấp nháy (độ đậm 0,35 ↔ 0,6, chu kỳ 0,8 giây). Xe bị chặn thì mỗi phần pha 45% về màu ô trống, đèn xám, tắt quầng. Màu gốc từng phần được nhớ trong `_parts` để trả lại được.

### Garage, khay, bong bóng
- **Garage**: vòm = một khối bo nhiều ở trên + một khối bo ít ở dưới, cùng màu nên liền thành một hình. Huy hiệu trắng ghi số xe.
- **Khay**: còn 1 chỗ thì ô đổi sang hồng nhạt và hiện viền đỏ. Viền là một khối đỏ to hơn khay một chút, nằm giữa lớp môi và lớp thân.
- **`SkyBubbles`**: vị trí lưu theo tỉ lệ màn hình (0..1), không theo toạ độ, nên camera phóng to thu nhỏ thế nào bong bóng vẫn rải đều. `Mathf.Repeat` đưa bong bóng ra khỏi mép trên về lại mép dưới.

### `CanvasScaler` và `GameHud.Arrange`
`CanvasScaler` cho phép viết kích thước bằng "đơn vị canvas"; nó tự nhân ra pixel. `Arrange` chọn cách nhân:
- **Dọc**: bề rộng luôn là 1080 đơn vị, `scale = rộng / 1080`, `matchWidthOrHeight = 0`.
- **Ngang**: chiều cao luôn là 1400 đơn vị, `scale = cao / 1400`, `matchWidthOrHeight = 1`.

Cạnh còn lại dài bao nhiêu tuỳ máy. Sau đó `Arrange` thử **hai cách xếp HUD** và chọn cách cho bãi xe to hơn:
1. **Hai góc**: mỗi bên mất 494 đơn vị (`CornerWidth`), cao nguyên màn hình.
2. **Một hàng trên**: mất 278 đơn vị chiều cao (`RowHeight`), rộng nguyên màn hình.

"To hơn" là chiều cao bãi xe vẽ được: `min(cao vùng, rộng vùng / tỉ lệ bãi)`.
Đo trực tiếp như vậy thì cửa sổ gần vuông cũng chọn đúng, không cần quy tắc riêng cho từng loại máy.

**Vì sao trả về `Rect` theo tỉ lệ 0..1?** HUD biết mình che chỗ nào nhưng không biết camera; camera biết bãi xe rộng mấy ô nhưng không biết nút ở đâu. `Rect` là câu trả lời ngắn nhất giữa hai bên: "phần này của màn hình còn trống".
Dùng tỉ lệ nên không bên nào phải đổi đơn vị của bên kia, và sửa cỡ nút thì camera tự theo.

`FitCamera` dùng `Rect` đó: tính chiều cao cần nhìn theo hai chiều, lấy số lớn hơn, rồi dời camera cho nội dung nằm giữa vùng trống. Ví dụ số ở mục 4.
`Arrange` được gọi mỗi khung hình nhưng trả ngay kết quả cũ nếu cỡ màn hình và tỉ lệ bãi không đổi.

### `BubbleButton`: ba trạng thái

| Trạng thái | Hình |
|---|---|
| Thường | mặt nút nổi trên môi |
| Nhấn | mặt nút lún xuống tới khi môi còn 4 đơn vị, cả nút nhỏ còn 96%; 0,06 giây |
| Tắt (`Interactable = false`) | màu xám, chữ xám, không viền chữ |

Thả ra thì nảy về trong 0,16 giây với `Ease.OutBack`. Môi nằm yên, chỉ `Face` (thân + bóng + chữ) di chuyển, nên có cảm giác ấn xuống thật. Nút gốc là `Image` trong suốt để nhận chạm.
`_pressed` nhớ đang lún bao nhiêu (0..1), nên thả giữa chừng thì nảy từ đúng chỗ đó, không giật.

**Nói cho đúng:** trạng thái "tắt" đã viết nhưng hiện chưa có nút nào trong game dùng tới.

**Vì sao cần `OnDisable`?** Bấm "Next Level" thì bảng chứa nút bị tắt ngay. Đối tượng bị tắt thì coroutine của nó dừng giữa đường, nút kẹt ở trạng thái lún, và lần sau bảng mở ra nút vẫn lún. `OnDisable` đặt `SetPressed(0)`.
`PressTo` cũng phải kiểm `isActiveAndEnabled`, vì gọi `StartCoroutine` trên đối tượng đã tắt thì Unity báo lỗi.

### Vì sao dựng giao diện bằng code, không dựng trong scene

| Được | Mất |
|---|---|
| Mọi nút đi qua một hàm: sửa `AddBlankButton` là đổi hết | Không thấy hình khi chưa bấm Play |
| Git hiện rõ đã đổi gì; file scene thì rất khó đọc | Chỉnh vị trí phải sửa số, biên dịch, chạy lại |
| Scene chỉ có 5 đối tượng, ít tham chiếu để đứt | Hoạ sĩ, designer không tự sửa được |
| Nút màn sinh theo số file JSON | Tốn thêm chút thời gian lúc mở game (chưa đo) |

Với game nhỏ, một người làm, hình toàn khối lặp lại thì cách này hợp. Dự án có hoạ sĩ thì nên dùng **prefab**: vẫn sửa một chỗ đổi mọi nơi, mà kéo thả được.
Vẫn còn trong scene: Canvas, `TapArea`, EventSystem, và font, `CanvasScaler` được kéo vào `GameHud`.

### Chỗ khác đặc tả và lý do

| Đặc tả | Code | Lý do |
|---|---|---|
| Canvas ngang cao 1920 | 1400 | Khung ngang thường thấp. Ở 960x600, nút 132 đơn vị chỉ còn 41 pixel nếu chia cho 1920; chia cho 1400 được 57 pixel. Lý do chính là chữ: gợi ý cỡ 40 chỉ còn khoảng 12 pixel nếu chia cho 1920, chia cho 1400 được 17 pixel |
| Nút phụ trắng | Trên bảng thì nền `#EAF6FF` | Thân trắng trên bảng trắng chìm mất, chỉ còn thấy môi |
| Ký hiệu xe trắng trơn | Có viền màu môi | Trắng trên vàng gần như không thấy: độ tương phản 1,4; trắng với màu môi là 2,2 |
| Kính 0,55 x 0,18; bóng như mọi khối | Kính 0,5 x 0,1; bóng 0,36 x 0,06 sát mép | Ở bãi xe quay mũi xuống nên kính (phía đuôi) nằm trên cùng, trùng chỗ của bóng. Cỡ này thì kính, bóng và ký hiệu đều có chỗ |
| Viền đỏ khay nháy 0,3 giây | Hiện liên tục; thanh phồng một lần 0,3 giây | Cảnh báo còn đúng thì viền còn đó, không kéo mắt khỏi bãi xe |
| Bong bóng trôi trên nền trời | Ở màn bắt đầu thì đứng yên | Bong bóng trôi nằm trong thế giới game, bị lớp trời của màn bắt đầu che mất, nên vẽ thêm 7 cái tĩnh trên canvas |
| Hướng môi tính một lần | Tính mỗi khung hình | Xe quay |
| Texture tròn 64 | 256, viền 127 | Nút lớn trên điện thoại vẫn nét |
| Ngang/dọc chọn cách xếp HUD | So hai cách, chọn cách cho bãi to hơn | Đúng cả với cửa sổ gần vuông |

## 4. Ví dụ chạy tay với level_01.json

Nội dung cần thấy rộng 8,3 ô, cao 7,55 ô ([file 06](06_choi_duoc_5_man.md)), tỉ lệ 1,099.

| Bước | 960x600 (khung itch.io) | 390x844 (điện thoại dọc) |
|---|---|---|
| `scale` | 600 / 1400 = 0,4286 | 390 / 1080 = 0,3611 |
| Canvas | 2240 x 1400 | 1080 x 2337 |
| Vùng "hai góc" | rộng 2240 - 988 = 1252 | rộng 1080 - 988 = 92 |
| → bãi cao | min(1400; 1252/1,099) = **1139** | min(2337; 92/1,099) = 84 |
| Vùng "một hàng" | cao 1400 - 278 = 1122 | cao 2337 - 278 = 2059 |
| → bãi cao | min(1122; 2240/1,099) = 1122 | min(2059; 1080/1,099) = **982** |
| Chọn | hai góc | một hàng |
| `Rect` trả về | x 0,221; y 0; rộng 0,559; cao 1 | x 0; y 0; rộng 1; cao 0,881 |
| Cần theo chiều dọc | 7,55 / 1 = 7,55 | 7,55 / 0,881 = 8,57 |
| Cần theo chiều ngang | 8,3 / (0,559 × 1,6) = **9,28** | 8,3 / 0,462 = **17,96** |
| `orthographicSize` | 4,64 | 8,98 |
| Một ô | 600 / 9,28 = 64,6 pixel | 844 / 17,96 = 47 pixel |

**Dời camera:** nội dung có tâm y = -1,275.
- 960x600: vùng trống nằm giữa màn hình, không dời. Camera y = -1,275.
- 390x844: vùng trống có tâm ở 0,4405 chiều cao, thấp hơn giữa màn hình 0,0595. 0,0595 × 17,96 = 1,07 ô, nên camera lên cao 1,07: y = -0,21. Camera lên thì bãi xe xuống, tránh HUD.

Điện thoại thật có mật độ pixel 2 thì `Screen` là 780x1688; `scale` gấp đôi, các tỉ lệ giữ nguyên.

**Nhấn nút Restart ở 960x600:** nút 132 đơn vị = 57 pixel. Môi 16, lún 16 - 4 = 12 đơn vị, khoảng 5 pixel.

**Xe 4 (xanh dương, bị chặn lúc đầu):** thân `#3FA9FF` pha 45% về `#D2EAFB`. Kênh đỏ: 63 + 0,45 × (210 - 63) = 129. Cả ba kênh ra `#81C6FD`: xanh nhạt, vẫn nhận ra là xanh.

**Xe 11 ở (2,0) chạy ra:** ở bãi mũi xuống, môi tính theo xe là (0; 0,06). Bay vào khay trong 0,2 giây thì quay 180° cho mũi lên; giữa đường xe nằm ngang, tới nơi môi là (0; -0,06). Người chơi luôn thấy môi ở phía dưới.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Góc bo bị méo khi kéo dài khối | Sprite 9 mảnh; `localScale` như nhau ở hai chiều |
| Góc to hơn nửa cạnh | `AddRound` tự chặn. **`MakeRound` thì không**: người gọi phải truyền đúng |
| Xe quay thì môi và bóng quay theo | `LateUpdate` |
| Số trên garage bị nhạt | `.linear` |
| Nút kẹt ở trạng thái lún | `OnDisable` |
| Lún rồi nảy bị mất cú nảy | `LerpUnclamped`, vì `OutBack` vượt quá 1 |
| Chữ dài tràn khung | `resizeTextForBestFit`: chữ tự nhỏ lại, tối thiểu nửa cỡ |
| Bóng hoặc chữ chặn mất lần bấm | `raycastTarget = false`, chỉ nút gốc nhận chạm |
| Nhiều màn làm bảng Levels dài quá màn hình | Danh sách cuộn được, chiều cao bảng bị chặn trong `Arrange` |
| Lần Play thứ hai mất hình | `ShapeSprites` không static, có `Dispose`. `BubbleTheme` static được vì chỉ chứa màu |

Không có test tự động cho giao diện; kiểm bằng mắt ở nhiều cỡ màn hình.

### Bài tự sửa

**Bài 1. Đổi nút xanh lá thành xanh ngọc.** Sửa ba màu của `BubbleTheme.Primary` (thân, môi, viền chữ). Chạy: nút "Tap to Start", "Next Level" và dải "Level Complete!" cùng đổi. Xe xanh lá không đổi, vì màu xe nằm ở `CarPalette`.

**Bài 2. Thêm một nút lên HUD.** Trong `BuildHud`, gọi `AddIconButton(...)` rồi `OnClick(nút, hành động)`.
Thử đặt bên trái nút loa: ở màn dọc nó đè lên chữ "Level 1". Ba nút chiếm 44 + 3 × 132 + 2 × 28 = 496 đơn vị, tức tới x = 584, còn ô chữ kéo tới x = 685.
Đặt **dưới** nút Restart và dòng gợi ý thì vừa: vị trí `(-Edge, -RowHeight)`, neo `TopRight`.
Muốn icon mới: thêm tên vào `enum Icon` và một `case` trong `IconAlpha`; quên `case` thì hiện hình loa.

**Bài 3. Thêm màu xe `M` = mint.** Ba chỗ: `CarColors.FromLetter` (Core), `CarPalette.Get` (thân, môi, ký hiệu), `COLORS` trong `level_solver.py`. Quên `CarPalette` thì xe màu xám. Nhớ số xe mint chia hết cho 3.

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Không có file ảnh thì vẽ nút bo tròn mọi kích thước thế nào?**
   Gợi ý: một hình tròn cắt 9 mảnh: góc giữ nguyên, giữa kéo dài. Đưa ví dụ thân xe: góc gốc rộng 1 đơn vị, thu 0,2924 lần và tăng `size` bấy nhiêu. Nói thêm: vẽ một lần lúc mở game, dùng lại cho mọi khối, phải `Dispose`.

2. **Giao diện vừa màn hình ngang lẫn dọc bằng cách nào?**
   Gợi ý: `CanvasScaler` khớp theo cạnh ngắn; `Arrange` so hai cách xếp HUD và chọn cách cho bãi xe to hơn, rồi trả về vùng trống để camera tự vừa. Kể 960x600: hai góc 1139, một hàng 1122.

3. **Sao dựng UI bằng code mà không dùng scene hay prefab?**
   Gợi ý: hình toàn khối lặp lại nên một hàm là đủ, diff dễ đọc, số nút theo JSON. Nói luôn cái mất: không xem trước được, người khác khó chỉnh. Làm nhóm thì chuyển sang prefab.
