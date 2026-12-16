# 08. Âm thanh (GameSounds)

File: `Assets/Scripts/Game/GameSounds.cs`. Nơi gọi: `BoardView.cs`, `GameController.cs`, `GameHud.cs`.
Viết ở `0935b7b`; sau đó tiếng thắng được làm dịu lại vì nghe chói.

## 1. Mục đích

Mỗi hành động có một tiếng phản hồi: xe chạy, xe bị chặn, xe đỗ, ghép 3, sắp đầy thanh, thắng, thua, bấm nút. Mọi tiếng được **tính bằng công thức** lúc mở game, nên không có file âm thanh,
không phải lo giấy phép, và đổi một tiếng chỉ là sửa vài con số.

## 2. Luồng chạy

```mermaid
flowchart TD
    A["GameController.Start → AddComponent GameSounds"] --> B["Awake: tạo 6 AudioSource,<br/>đọc PlayerPrefs, Make() 9 clip"]
    T["Chạm xe"] --> D{"TapOutcome?"}
    D -- Blocked --> BL["Blocked()"]
    D -- Exited --> DR["Drive() ngay lúc chạm"]
    DR --> PS["ParkSound: chọn sẵn tiếng đỗ"]
    PS --> PK["xe tới thanh: Park(1), Park(2), Warning() hoặc im"]
    PK --> TP["bộ ba biến mất: TrioPopped → Match()"]
    E["Hết ván"] --> W["thắng: Win() cùng pháo giấy<br/>thua: Lose() cùng bảng kết quả"]
    BT["Bấm nút bất kỳ"] --> BU["Button()"]
```

Mọi tiếng đi qua `Play(clip, pitch)`: lấy AudioSource kế tiếp, gán clip và pitch, gọi `Play()`.

## 3. Nguyên lý

### `Make`: tạo một tiếng
Âm thanh số là một dãy số từ -1 tới 1, 44.100 số mỗi giây. Một tiếng gồm vài `Note` (tần số, thời gian, âm lượng, lúc bắt đầu, có trượt tần số hay không). Với mỗi nốt:

1. **Sóng sin** cho âm tròn, cộng thêm một sóng **cao gấp đôi với 25% biên độ** để đỡ nhạt.
2. **Cộng dồn pha**: mỗi mẫu cộng thêm `tần số / 44100` vào `phase`, rồi lấy sin của `phase`. Với nốt đứng yên thì giống `sin(2π × f × t)`. Với nốt **trượt** (xe chạy: 180 → 320 Hz) thì khác:
   nhân thẳng tần số đang đổi với tổng thời gian làm pha chạy nhanh hơn tần số mong muốn, tiếng sai cao độ và nghe rè. Cộng dồn thì mỗi bước chỉ đi đúng phần của tần số lúc đó.
3. **Vào dần trong 5 ms** (attack): sóng nhảy đột ngột từ im lặng lên to sẽ nghe tiếng "tách".
4. **Tắt dần** theo `(1 - t)²`: to lúc đầu rồi nhỏ về đúng 0 ở cuối, giống gõ phím đàn, và cũng không có tiếng "tách" khi dừng.
5. Các nốt được **cộng** vào chung một dãy, rồi `Clamp` trong -1..1 để không vượt ngưỡng.

`AudioClip.Create(...)` và `SetData(...)` biến dãy số thành clip. Clip tạo bằng code không tự mất nên `OnDestroy` huỷ chúng.

### Các tiếng

| Tiếng | Nốt | Khi nào |
|---|---|---|
| `_drive` | 180 → 320 Hz, 0,09 giây | xe bắt đầu chạy |
| `_blocked` | 110 → 80 Hz, trầm | chạm xe bị chặn |
| `_firstCar`, `_secondCar` | C5, rồi E5 | xe đỗ, là xe thứ 1 hoặc 2 của màu đó |
| `_match` | C5, E5, G5 nối nhau | bộ ba biến mất |
| `_warning` | G4 rồi 330 Hz (E4) đi xuống | xe đỗ làm thanh còn 1 chỗ |
| `_win` | G4, C5, E5, rồi G5 cùng C5 | thắng |
| `_lose` | G4, E4, C4 đi xuống | thua |
| `_button` | G5 rất ngắn | bấm nút |

C, E, G là ba nốt của hợp âm Đô trưởng. Xe 1 là C, xe 2 là E, ghép 3 thì nghe đủ C–E–G: tai cảm thấy "sắp xong" rồi "xong".
Tiếng thắng dừng ở G5 và âm lượng nhỏ hơn, vì bản đầu lên tới C6 nghe chói.

### 6 AudioSource xoay vòng
Một `AudioSource` gọi `Play()` lần nữa thì tiếng cũ bị cắt. Có 6 nguồn và dùng lần lượt, nên tới 6 tiếng kêu cùng lúc; tiếng thứ 7 mới cắt tiếng cũ nhất.
**Vì sao không dùng `PlayOneShot`?** Nó cho chồng tiếng trên một nguồn, nhưng `pitch` thuộc về nguồn: đổi cao độ cho combo sẽ kéo theo các tiếng đang kêu. Mỗi tiếng một nguồn thì `pitch` riêng.

### Combo
Ghép tiếp trong 2,5 giây thì tiếng ghép cao dần: `pitch` = 2^(combo/12), tức mỗi lần lên nửa cung: 1; 1,06; 1,12; 1,19; tối đa 1,26 (nốt Sol lên khoảng 988 Hz, vẫn dưới 1000 Hz để không chói). Quá 2,5 giây thì về 1. Tăng `pitch` là phát clip nhanh hơn, nên tiếng vừa cao vừa ngắn lại.

### Tiếng đỗ xe: tính lúc chạm, phát lúc tới
`BoardView.ParkSound` chọn tiếng **ngay khi chạm** rồi đưa cho `CarView` phát khi xe tới nơi. Nếu đợi tới lúc đó mới hỏi thanh chờ thì người chơi có thể đã chạm thêm xe, số xe đã khác.
Xe hoàn thành bộ ba hoặc kết thúc ván thì không có tiếng đỗ, vì sắp có tiếng ghép hoặc tiếng kết thúc.

### Bật/tắt tiếng: `PlayerPrefs`
Có hai nút: nút loa trên HUD và nút "Sound: On/Off" trong bảng Levels. Cả hai báo cùng một sự kiện `SoundClicked`; `GameController` đổi trạng thái rồi gọi `hud.ShowSound`, nên hai nút luôn khớp nhau.
`ToggleMute` đặt `mute` cho cả 6 nguồn và lưu `muted` = 1 hoặc 0. Lần mở sau `Awake` đọc lại. Trên web, `PlayerPrefs` nằm trong bộ nhớ trình duyệt; template `Fill` bật `autoSyncPersistentDataPath` để nó được ghi xuống ([file 05](05_build_webgl.md)).

### Vì sao cần lần chạm đầu tiên trên trình duyệt
Trình duyệt không cho trang web tự phát tiếng khi người dùng chưa tương tác. Bộ phát âm thanh (`AudioContext`) ở trạng thái `suspended`; Unity nghe sự kiện nhấn chuột/chạm rồi gọi `resume()`.
Màn hình "Tap to Start" bảo đảm có lần chạm đó trước khi chơi, nên xe đầu tiên đã có tiếng.

### Vì sao trên WebGL mỗi tiếng có 2 lần `start` mà không chồng tiếng
Nếu theo dõi trình duyệt, mỗi tiếng có hai lần gọi `AudioBufferSourceNode.start`. Trông như phát đúp, nhưng không phải:
1. Unity phát tiếng: tạo nguồn thứ nhất và gọi `start`.
2. Unity gọi `pause()`. Web Audio **không có** lệnh tạm dừng cho loại nguồn này (mỗi nguồn chỉ phát được một lần), nên Unity ghi lại vị trí đang phát, gọi `stop(0)` và **ngắt kết nối** nguồn đầu.
3. Unity gọi `resume()`: tạo nguồn **mới** và gọi `start` từ vị trí đã ghi. Đó là lần thứ hai.

Nguồn đầu đã bị dừng và ngắt trước khi nguồn sau chạy, nên tai chỉ nghe một tiếng. Đọc được trong `Audio.js` đi kèm Unity 6000.7.0f1 (`channel.pause`, `channel.resume`). Đây là việc bên trong Unity, code game chỉ gọi `Play()` một lần.

## 4. Ví dụ chạy tay với level_01.json

Ba nước đầu theo lời giải, chạm (2,0), (1,0), (0,0), đều là xe xanh:

| Chạm | Lúc chạm | Khi xe tới thanh |
|---|---|---|
| (2,0) | `Drive()`; thanh có 1 xanh | `Park(1)` → C5 |
| (1,0) | `Drive()`; thanh có 2 xanh | `Park(2)` → E5 |
| (0,0) | `Drive()`; `IsMatch` nên không có tiếng đỗ | im; khoảng 0,3 giây sau bộ ba biến mất → `Match()` → C–E–G |

Ba xe đỏ tiếp theo ghép xong trong vòng 2,5 giây thì `_combo` = 1, `pitch` = 1,06: nốt đầu 523 Hz thành khoảng 554 Hz. Chậm hơn thì `pitch` về 1.
Màn 1 không bao giờ có `Warning()`: thanh nhiều nhất 4 xe, cần 6.

**Tính clip `_match`**: nốt cuối bắt đầu ở 0,12 giây, dài 0,3 giây → 0,42 giây, khoảng 18.500 số. Cộng ba nốt lại, đỉnh cao nhất khoảng 0,52, nên `Clamp` không cắt gì. `_win` khoảng 0,44, `_lose` khoảng 0,50.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Tiếng "tách" ở đầu hoặc cuối | Vào dần 5 ms, tắt dần về 0 |
| Nốt trượt sai cao độ, nghe rè | Cộng dồn pha |
| Tiếng mới cắt tiếng cũ | 6 AudioSource xoay vòng |
| Đổi `pitch` combo làm méo tiếng khác | Mỗi tiếng một nguồn |
| Cộng nhiều nốt vượt ngưỡng | `Clamp`, và âm lượng từng nốt để nhỏ |
| Tiếng đỗ sai khi chạm nhanh | `ParkSound` tính lúc chạm |
| Mở trang web không có tiếng | "Tap to Start" |
| Bật tiếng lại mà không biết đã bật chưa | `GameHud.OnClick` làm việc trước, phát tiếng sau, nên nghe được ngay |

### Nếu phỏng vấn nhờ sửa nhanh

Thứ tự tham số: `new Note(tần số, số giây, âm lượng, lúc bắt đầu, slideTo: tần số cuối)`.

| Muốn | Sửa |
|---|---|
| Một tiếng to/nhỏ hơn | Tham số thứ 3 của từng `Note`. Ví dụ `_drive`: `0.4f` → `0.2f` |
| Một tiếng cao/thấp hơn | Tham số thứ 1. Nhân đôi là cao hơn một quãng tám, chia đôi là thấp hơn một quãng tám |
| Mọi tiếng nhỏ lại | Thêm `_sources[i].volume = 0.6f;` trong vòng lặp ở `Awake` |
| Combo đỡ cao | số 4 (số nửa cung tối đa) trong `Match()` |
| Tiếng ngân dài hơn | Tham số thứ 2 |
| Thêm tiếng mới | Thêm trường clip, một dòng `Make` trong `Awake`, tên clip trong `OnDestroy`, một hàm công khai gọi `Play` |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Vì sao tự sinh âm thanh mà không dùng file?**
   Gợi ý: không phải tìm và ghi giấy phép, bản build không thêm file âm thanh, chỉnh tiếng là sửa số. Đánh đổi: chỉ làm được tiếng đơn giản; tiếng động cơ thật hay nhạc nền thì nên dùng file.

2. **Vì sao cộng dồn pha?**
   Gợi ý: để tần số trượt được mà sóng vẫn liền và đúng cao độ. Nêu ví dụ tiếng xe chạy 180 → 320 Hz.

3. **Vì sao cần 6 AudioSource?**
   Gợi ý: chạm nhanh thì nhiều tiếng trùng nhau, và mỗi tiếng cần `pitch` riêng cho combo. `PlayOneShot` dùng chung `pitch` của nguồn.

4. **Trên web mở lên không có tiếng thì kiểm tra gì?**
   Gợi ý: (1) đã chạm màn hình lần nào chưa, trình duyệt chặn tiếng tới khi đó; (2) nút loa góc trên phải có dấu X, hoặc "Sound: Off" trong bảng Levels: lựa chọn này được nhớ từ lần trước; (3) tab có bị tắt tiếng không; (4) điện thoại có đang ở chế độ im lặng không.

5. **Mình thấy mỗi tiếng gọi `start` hai lần, có phải lỗi phát đúp không?**
   Gợi ý: không. Unity phát, tạm dừng, rồi phát lại; Web Audio không có tạm dừng nên "phát lại" là một nguồn mới. Nguồn đầu đã bị dừng và ngắt kết nối nên không chồng tiếng.
