# Car Parking – Đặc tả UI phong cách Bubble

Ngày 16/12/2026. Mockup: https://claude.ai/artifact/87awi1s5WqLNxtC9G8ewYN (bộ thành phần + 6 màn).
Mục tiêu: đổi giao diện sang kiểu "bubble" (tròn, phồng, bóng, mềm, vui) trong 2–3 giờ, **không đổi luật, không đổi dữ liệu màn**, vẫn vẽ bằng code, nhẹ cho WebGL.

## 1. Ba quy tắc tạo cảm giác "bubble"

1. **Mọi khối = Môi + Thân + Bóng.** Môi (lip) là bản sao màu đậm hơn, nằm lệch xuống dưới màn hình 0,06 ô (UI: 8 px ở canvas 1080×1920). Thân màu chính đè lên. Bóng là viên thuốc trắng alpha 0,5 ở góc trên trái (rộng 44%, cao 20% của thân).
2. **Bo tròn nhiều.** Xe và tường bo 34% cạnh; nút, pill, thanh chờ bo tròn hẳn (pill); panel bo 32 px.
3. **Chữ Fredoka, chữ trắng trên nền màu luôn có viền** (uGUI `Outline`, effectDistance (3, -3), màu = màu viền chữ ở bảng dưới). Chữ trên nền trắng dùng Ink.

Không dùng gradient, shader riêng, post-processing hay ảnh tải về.

## 2. Bảng màu (sRGB, hex)

| Token | Thân | Môi | Viền chữ | Dùng cho |
|---|---|---|---|---|
| Sky (nền camera) | #8ED6FF | #5DBDF5 | | Nền, đồi dưới màn Start |
| Bubble nền | trắng α 0,22–0,30 | | | 8–12 vòng tròn trôi chậm |
| Lot (bãi) | #EAF6FF | #B4DAF2 | | Khung bãi |
| Cell (ô trống) | #D2EAFB | | | Ô không có gì |
| Wall | #6B7AA8 | #48568A | | Tường (khối xanh xám đậm; bản đầu màu trắng bị chìm vào bãi) |
| Road | #4B5A92 | #344071 | | Đường, vạch #FFE27A |
| Ink | #24265A | | | Chữ thường, icon |
| Ink nhạt | #4A4E86 | | | Chữ phụ |
| Primary (Next, Start) | #3DD47D | #1FA65A | #137A3F | |
| Accent (Try Again, màn đang chơi) | #FF9F3D | #E0761A | #A44F0A | |
| Danger (Game Over, nút đóng) | #FF5D73 | #D63A55 | #A1243C | |
| Info (ribbon Levels, nút màn) | #3FA9FF | #1F7FD6 | #145A9E | |
| Secondary (Levels, Sound, HUD) | #FFFFFF | #B9D3EA (trên nền trời: #6FB8E6) | | chữ Ink |
| Disabled | #D5DCE8 | #B3BDCC | | chữ #7D879B, không viền |
| Garage | #B79CFF | #8B6BE8 | | hết xe: #D8D3EC / #A9A2C6 |
| Overlay | #24265A α 0,55 | | | sau panel |

Xe (giữ tên màu và ký hiệu cũ trong `CarPalette`, chỉ đổi màu):

| Màu | Thân | Môi | Ký hiệu |
|---|---|---|---|
| red | #FF5D73 | #D63A55 | tròn |
| blue | #3FA9FF | #1F7FD6 | tam giác |
| green | #3DD47D | #1FA65A | vuông |
| yellow | #FFD23F | #E0A61A | thoi |
| purple | #A77BFF | #7A4FE0 | sao |
| orange | #FF9F3D | #E0761A | cộng |

Màu phụ (pink, cyan, brown, white) giữ như cũ, môi = `Color.Lerp(thân, đen, 0,2)`.

## 3. Chữ

Font **Fredoka** (SIL OFL 1.1, Google Fonts, không có Reserved Font Name). Thêm `Assets/Fonts/Fredoka/` gồm file .ttf và `OFL.txt`; ghi credit trong README.
File gốc là font biến thiên (`Fredoka[wdth,wght].ttf`). Unity có thể chỉ lấy độ đậm mặc định, nên tạo bản tĩnh SemiBold bằng Python (Minh đã cài):
`pip install fonttools` rồi `fonttools varLib.instancer "Fredoka[wdth,wght].ttf" wght=600 wdth=100 -o Fredoka-SemiBold.ttf`.
**Đã tạo sẵn** `Assets/Fonts/Fredoka/Fredoka-SemiBold.ttf` (50 KB) + `OFL.txt`. Fredoka không có dấu tiếng Việt, nên mọi chữ trong game (kể cả `name`, `hint` trong JSON) phải là tiếng Anh như hiện tại. Dùng một file này cho mọi chữ; chỗ cần đậm hơn bật `FontStyle.Bold` (Unity tự làm đậm).

Cỡ chữ theo canvas tham chiếu 1080×1920:

| Vai trò | Cỡ | Ghi chú |
|---|---|---|
| Tên game (Start) | 120 | trắng, Outline Ink 4 px, thêm Shadow (0, -8) Ink α 0,25 |
| Ribbon panel | 84 | trắng + viền |
| Nút lớn | 56 | trắng + viền |
| Nút phụ, pill "Level 3" | 48 | Ink |
| Nội dung, gợi ý | 40 | Ink |
| Số garage | 0,3 ô (TextMesh) | Ink trên huy hiệu trắng |

TextMesh không tự đổi màu sang linear: gán `color = Ink.linear` để chữ không bị nhạt (ghi chú đã có trong `GarageView`).

## 4. Kích thước (canvas 1080×1920)

- Nút lớn: cao 176, rộng ≥ 70% panel. Nút phụ: cao 144. Nút tròn HUD: 132×132. Môi nút: 22 (nút lớn), 16 (nút tròn). Vùng chạm ≥ 120.
- HUD: lề 44, nút cách nhau 28. Pill "Level N": cao 120, đệm ngang 64.
- Panel: rộng 86% chiều ngắn màn hình, tối đa 900; bo 88; môi 28; đệm 64. Ribbon đè mép trên 50%.
- Ô bãi: 1 đơn vị thế giới như hiện tại; xe 0,94 ô; khe giữa ô 0,08.

## 5. Từng thành phần

**Nút (uGUI)** – component mới `BubbleButton` (thay `PressScale`), cấu trúc: Button (gốc, Image trong suốt nhận chạm) → `Lip` (Image, lệch xuống) → `Body` (Image) → `Gloss` (Image) → `Label` (Text + Outline) hoặc `Icon`.
- Thường: như trên.
- Nhấn: `Body`, `Gloss`, `Label` dời xuống (môi − 4 px); scale gốc 0,96; tween 0,06 s Out. Thả: về chỗ, 0,16 s OutBack.
- Tắt (`interactable = false`): đổi sang màu Disabled, chữ #7D879B, tắt Outline.
- Sprite nút: hình tròn 64 px cắt 9 mảnh border 31 → `Image.type = Sliced` cho ra pill mọi kích thước.

**Icon HUD** (Menu, Restart, Sound, Sound off, X đóng): vẽ bằng code thành sprite 64 px như ký hiệu xe, hoặc ghép từ các khối nhỏ. Nếu tốn thời gian, dùng chữ ký hiệu tạm (≡, ↻) bằng Fredoka.

**Xe** (`CarView.Draw`): bỏ 4 bánh. Lip (0,86×0,86, môi, lệch xuống màn hình 0,06) → Body (0,86×0,8) → Gloss → Kính (0,55×0,18, Ink α 0,5, ở phía đuôi xe) → 2 đèn tròn (0,14 ô, phía đầu xe) → ký hiệu trắng 0,44 ô ở giữa.
- Ra được: đèn #FFF6B0 + quầng sáng (vòng tròn cùng màu α 0,5, to gấp 2,2, nhấp nháy α 0,35↔0,6 mỗi 0,8 s).
- Bị chặn: mọi phần pha 45% về màu Cell (#D2EAFB) (thay cho pha xám tối hiện tại), đèn #8E94AC, không quầng.
- Hướng "xuống màn hình" khi dựng: `transform.InverseTransformDirection(Vector3.down)`, tính một lần lúc tạo xe.

**Tường**: khối xanh xám đậm có môi #48568A và vệt bóng #98A5CC; đậm hơn hẳn bãi và mọi xe bị chặn để đọc ngay là "không đi được".

**Garage**: vòm tròn (bo 48% trên, 22% dưới) màu Garage, cửa Ink phía miệng, huy hiệu pill trắng ở giữa chứa số (Ink, Fredoka đậm). Hết xe: màu nhạt, số #6E6A8A. Khi nhả xe: huy hiệu nảy scale 1,25→1 (0,2 s OutBack).

**Đường**: dải bo tròn #4B5A92, vạch đứt #FFE27A.

**Thanh chờ**: khay trắng có môi #6FB8E6; ô #E1EFFB bo 15/48; xe trong ô thu 0,8.
- Còn 1 chỗ: ô #FFE0E5, viền khay #FF5D73 nhấp nháy 0,3 s (giữ logic cảnh báo hiện có, chỉ đổi màu).
- Ghép 3: 3 xe scale 1→1,2→0, nổ 8 bong bóng nhỏ cùng màu (dùng lại `Burst`).

**Nền**: màu Sky + 8–12 bong bóng trắng (sprite tròn) kích thước 0,3–1,5 ô, trôi lên 0,2 ô/s, lắc ngang nhẹ, ra khỏi màn thì quay lại dưới. Sorting order thấp nhất. Ở màn bắt đầu bong bóng đứng yên, vào chơi mới trôi.

**Panel (thắng, thua, chọn màn)**: overlay Ink α 0,55 → panel trắng (môi #B9D3EA) → ribbon (nút Primary/Danger/Info không bấm được) đè mép trên. Bật lên scale 0,7→1, OutBack, 0,25 s (đã có).
- Thắng: ribbon "Level Complete!" xanh lá, huy hiệu tròn vàng có dấu tích, chữ "All cars parked!", nút "Next Level" (màn cuối: "Play Again"), nút phụ "Levels". Pháo giấy dùng 6 màu xe.
- Thua: ribbon "Game Over" đỏ, "The bar is full!", ô "N / Cars left", nút cam "Try Again", nút phụ "Levels".
- Chọn màn: ribbon "Levels" xanh dương, nút X đỏ tròn ở góc, lưới nút tròn 3 cột (số + tên màn bên dưới), màn đang chơi màu Accent + vòng sáng, nút "Sound: On/Off". Số nút theo số màn đọc từ JSON như hiện tại.

**Tap to Start**: nền Sky + đồi #5DBDF5 ở dưới, tên game 2 dòng, 3 xe, nút Primary "Tap to Start" có vòng sáng thở (scale 1→1,06, 0,9 s, lặp). Chạm bất kỳ đâu vẫn bắt đầu.

## 6. Tự vừa màn dọc/ngang

- `CanvasScaler`: Scale With Screen Size, tham chiếu 1080×1920, `matchWidthOrHeight = Screen.width > Screen.height ? 1 : 0`, cập nhật khi đổi kích thước cửa sổ.
- Dọc: HUD một hàng trên cùng (Menu trái, pill giữa, Restart + Sound phải), gợi ý ngay dưới HUD.
- Ngang: Menu + pill ở góc trên trái, Restart + Sound góc trên phải, gợi ý góc dưới trái (rộng tối đa 30% màn hình). Bãi và thanh chờ vẫn do camera tự vừa như hiện tại (`HeaderFraction`).
- Panel: rộng `min(86% chiều ngắn, 900)`.

## 7. Hiệu năng WebGL

- Mọi sprite dựng một lần trong `ShapeSprites` (thêm: Circle, Pill, RoundBox bo 34%, icon HUD): khoảng 10 texture 64×64, không tạo lại mỗi khung hình.
- Không biến static giữ texture (dự án tắt domain reload).
- Bong bóng nền ≤ 12, không collider, không vật lý.
- Không thêm package. Font 50 KB.

## 8. Giấy phép và khác game gốc

- Không dùng ảnh, font hay âm thanh tải về ngoài Fredoka (OFL). Repo public vẫn hợp lệ, kèm `OFL.txt`.
- Khác hình game gốc: bảng màu trời và kẹo riêng, xe khối tròn có ký hiệu, garage là vòm tím có huy hiệu số, tường là khối xanh xám; không lấy bố cục, icon hay màu của Car Match.

## 9. Kiểm tra khi xong

- 53 test vẫn qua (UI không chạm vào Core).
- Chơi 5 màn trên Editor ở 1080×1920, 1920×1080, 1366×768 (nhúng itch.io) và 390×844: không chữ bị cắt, không nút bị che.
- Nút: thấy rõ 3 trạng thái; Sound tắt hiện icon loa gạch.
- Xe ra được/bị chặn phân biệt được cả khi xem ảnh đen trắng.
- Build WebGL: dung lượng tăng < 0,5 MB.
