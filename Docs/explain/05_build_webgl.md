# 05. Build WebGL và khởi động trên web

File:
- `Assets/Scripts/Game/GameController.cs` (hàm `Start`), `Assets/Scripts/Game/GameHud.cs` (chữ trạng thái, "Tap to Start")
- `Assets/Scenes/Game.unity` (scene duy nhất trong project và trong bản build; chỉ có 5 đối tượng: Main Camera, EventSystem, Game, Canvas, TapArea. Nút, bảng và bãi xe do code dựng lúc chạy)
- `Assets/Settings/Build Profiles/Web.asset` (cài đặt build cho web)
- `Assets/WebGLTemplates/Fill/index.html` (trang web chứa game)
- `Packages/manifest.json` (các package project dùng)

> **Trạng thái bản build:** build xong lúc 16:07 ngày 16/12, đã có giao diện Bubble ([file 09](09_ui_bubble.md)), 0 lỗi, 0 cảnh báo, 11,3 MB. Giao diện mới chỉ thêm khoảng 50 KB (11.227.403 lên 11.277.295 byte) vì hình vẽ bằng code, chỉ thêm một font.
>
> Đã chơi thử bằng Edge headless qua server cục bộ, bằng chuột (960x600) và chạm cảm ứng (390x844 và 844x390): thắng đủ 5 màn, thua rồi Try Again, chọn màn, Restart đều đúng; có tiếng, không có lỗi trong Console (có một cảnh báo AudioContext trước lần chạm đầu, là bình thường), nhớ tắt tiếng sau khi tải lại trang. Trang không có thanh cuộn ở 960x600, 1366x768, 390x844 và 844x390.
> Bản trước (13:09, giao diện cũ) đã mở được trên điện thoại thật và chơi tới màn 2. Bản này chưa thử trên điện thoại thật và trên Safari/Firefox.

## 1. Mục đích

Đưa game lên trình duyệt: người chơi mở một đường link là chơi được. Phần này nói về những gì xảy ra từ lúc mở trang tới lúc chạm được xe đầu tiên, và các cài đặt build giúp trang tải nhẹ, chạy được ở mọi máy chủ.

## 2. Luồng chạy

```mermaid
sequenceDiagram
    participant B as Trình duyệt
    participant S as Máy chủ web
    participant U as Unity (WebAssembly)
    participant G as GameController
    participant L as LevelLoader
    B->>S: index.html (template Fill)
    B->>S: loader.js
    B->>S: data, framework, wasm (đuôi .unityweb, đã nén Gzip)
    B->>B: loader giải nén, thanh tiến trình chạy
    B->>U: biên dịch WebAssembly, khởi động, nạp scene Game
    U->>G: Start()
    G->>G: hud.Build: dựng nút và bảng
    G->>G: hud.ShowStatus("Loading levels...")
    G->>L: await LoadAllAsync(destroyCancellationToken)
    L->>S: index.json, rồi 5 file màn cùng lúc
    L-->>G: LevelLoadResult
    G->>G: BuildLevelButtons, StartLevel(0), ShowStart()
    Note over B,G: Người chơi thấy "Car Parking / Tap to Start"
    B->>G: chạm lần đầu: bật được tiếng, màn 1 sẵn sàng
```

## 3. Nguyên lý

### `GameController.Start()`
- **`async void Start()`**: viết tuần tự "hiện chữ → chờ nạp → dựng màn" mà không cần coroutine. Rủi ro của `async void` là lỗi ném ra ngoài không ai bắt được, nên phần nạp nằm trong `try/catch`.
- **`destroyCancellationToken`**: token có sẵn của `MonoBehaviour`, tự huỷ khi đối tượng bị huỷ. `LevelLoader` dùng nó để dừng request đang chờ ([file 02](02_level_loader.md)).
- **`catch (OperationCanceledException)` riêng**: thoát giữa lúc nạp là chuyện bình thường, không phải lỗi. Khối này phải đứng trước `catch (Exception)`; đặt ngược thì C# không biên dịch (CS0160).
- **Các trường hợp hỏng**: không có màn nào thì hiện "No playable levels." kèm lý do rồi dừng; vài file hỏng thì hiện lỗi nhưng vẫn chơi được các màn còn lại; lỗi lạ thì hiện "Unexpected error: ..." và ghi Console.

### Vì sao phải `UnityWebRequest` và `index.json`
Trên WebGL, `StreamingAssets` là địa chỉ web, không phải thư mục: không đọc được bằng `System.IO`, và không liệt kê được có những file nào.
Vì vậy dùng `UnityWebRequest`, và có `index.json` liệt kê tên file, được sinh ngay trước khi build ([file 03](03_level_index_generator.md)).

### "Tap to Start"
Trình duyệt chặn tiếng cho tới lần chạm đầu tiên. Màn hình bắt đầu bảo đảm có lần chạm đó trước khi chơi ([file 08](08_am_thanh.md)).

### Build Profile `Web`
Profile có bản Player Settings riêng, **ghi đè** Project Settings. Muốn đổi cài đặt bản web thì sửa trong profile; sửa Project Settings sẽ không có tác dụng.

### Nén: Gzip + decompression fallback
- `webGLCompressionFormat: 1` (0 = Brotli, 1 = Gzip, 2 = Disabled) và `webGLDecompressionFallback: 1`.
- **Kết quả:** phần `Build` từ 50,9 MB (không nén) còn 15,1 MB, đo ở bản 12:08, trước các bước giảm dung lượng bên dưới.
- **Vì sao cần fallback:** trình duyệt chỉ tự giải nén khi máy chủ gửi header `Content-Encoding: gzip`. Mình không chỉnh được máy chủ của itch.io, và `python -m http.server` cũng không gửi header này.
  Bật fallback thì Unity kèm bộ giải nén JavaScript trong loader, nên máy chủ nào cũng chạy được.
- **Đánh đổi:** loader to hơn một chút và tốn thời gian giải nén trên máy người chơi. Chưa đo chênh lệch thời gian khởi động.

### Giảm dung lượng

Từ 15,1 MB còn 11,2 MB; riêng file wasm từ 11,67 MB còn 8,58 MB. Bốn việc dưới đây làm cùng lúc nên chưa tách được mỗi việc góp bao nhiêu.

| Cài đặt | Làm gì | Đánh đổi |
|---|---|---|
| Code Optimization = `DiskSizeLTO` (`m_CodeOptimization: 3`, trước là `RuntimeSpeed`) | Trình biên dịch ưu tiên mã nhỏ; LTO tối ưu trên toàn bộ chương trình nên bỏ được nhiều mã thừa hơn | Build lâu hơn, mã có thể chạy chậm hơn bản ưu tiên tốc độ. Game này ít tính toán mỗi khung hình nên chấp nhận được; chưa đo |
| Managed Stripping Level = High (`managedStrippingLevel: WebGL: 3`) | Bỏ mã C# mà Unity không thấy ai gọi | Mã chỉ được gọi qua reflection có thể bị bỏ nhầm, lỗi chỉ hiện trong bản build. **Vì vậy phải chơi thử lại bản build**, nhất là phần đọc JSON |
| Tắt splash (`m_ShowUnitySplashScreen: 0`) | Không hiện logo Unity lúc mở | Không đáng kể; lợi ích chính là vào game nhanh hơn |
| Gỡ package thừa trong `manifest.json` | Bỏ animation 2D, aseprite, psdimporter, spriteshape, tilemap extras, timeline, visual scripting, AI navigation, và các module cloth, vehicles, video, wind... | Cần lại thì phải cài lại |

**Module physics (3D) vẫn còn** dù đã gỡ khỏi `manifest.json`: hai module `uielements` và `xr` phụ thuộc vào nó nên Unity tự kéo về (xem `packages-lock.json`). Game không dùng physics: ô được tính từ toạ độ, không cần Collider.

### Template `Fill`
Trang HTML ngắn tự viết, thay cho template mặc định đặt game trong khung cỡ cố định:
- Canvas lấp đầy cửa sổ, không có thanh cuộn. `FitCamera` ([file 06](06_choi_duoc_5_man.md)) lo việc bãi xe vừa khung.
- `touch-action: none`, `user-scalable=no`: chạm nhanh không bị hiểu thành cuộn hay phóng to.
- `devicePixelRatio` tối đa 2: điện thoại 3x phải vẽ nhiều pixel hơn hẳn mà mắt khó thấy khác.
- `autoSyncPersistentDataPath: true`: lựa chọn bật/tắt tiếng được lưu ngay.
- Tải hỏng thì hiện "Could not load the game: ..." thay vì đứng im.
- Các chỗ `{{{ ... }}}` được Unity điền khi build, nên đổi tên game không phải sửa HTML.

### Vì sao chữ trong game là tiếng Anh
Lúc đầu chữ là tiếng Việt. Trong Editor hiện đúng, nhưng trên bản web "nạp" hiện thành "np": font có sẵn `LegacyRuntime.ttf` **thiếu các chữ có dấu chồng** (ạ, ặ, ỗ...).
Editor trên Windows mượn font của hệ điều hành nên không lộ lỗi; trình duyệt không có gì để mượn.
Hai cách sửa: thêm một font có giấy phép OFL, hoặc đổi chữ sang tiếng Anh. Minh chọn cách hai (`a11a684`): không thêm asset, không phải lo giấy phép.

Sau này game dùng font Fredoka (giấy phép OFL) cho hợp giao diện Bubble ([file 09](09_ui_bubble.md)). Font này cũng không có đủ dấu tiếng Việt, nên chữ trong game, kể cả `name` và `hint` trong JSON, vẫn phải là tiếng Anh.

**Bài học:** build và thử trên đúng nền tảng sẽ nộp từ sớm.

## 4. Ví dụ chạy tay với level_01.json

Mở `http://127.0.0.1:8765/`:
1. Trình duyệt tải `index.html`, rồi loader và ba file `.unityweb`. Server Python không gửi `Content-Encoding`, nên loader tự giải nén.
2. Unity khởi động, nạp scene `Game`. `GameController.Start()` gọi `hud.Build` để dựng nút và bảng (đang ẩn), rồi hiện "Loading levels...".
3. `GetUrl("index.json")`: đường dẫn đã có `://` nên giữ nguyên → `http://127.0.0.1:8765/StreamingAssets/Levels/index.json`. Đọc được 5 tên file.
4. Gửi 5 request cùng lúc. `level_01.json` → `FromJson` → `Validate()` → không lỗi: id 1, "First Steps", 12 xe.
5. `BuildLevelButtons` tạo 5 nút; `StartLevel(0)` dựng màn 1 và mũi tên chỉ xe đầu tiên; `ShowStart()` phủ màn hình bắt đầu lên trên.
6. Người chơi chạm: màn hình bắt đầu tắt, có tiếng bấm, màn 1 chơi được ngay.

### Build lại và chạy thử
1. `File > Build Profiles`, chọn `Web`, bấm **Build**, chọn thư mục, ví dụ `Build/WebGL`. Màn sai dữ liệu hoặc trùng `id` đều làm build dừng và Console nói rõ lý do.
   DiskSizeLTO làm build lâu, nên **build sẵn một bản trước buổi phỏng vấn**.
2. Ở thư mục project: `python -m http.server 8765 --bind 127.0.0.1 --directory Build/WebGL`
3. Mở `http://127.0.0.1:8765/`. Đừng nhấp đúp `index.html`: trình duyệt chặn tải file từ địa chỉ `file://`.
4. Chỉ sửa dữ liệu màn thì không cần build lại: sửa file trong `Build/WebGL/StreamingAssets/Levels/` (thêm file thì tự thêm tên vào `index.json`) rồi tải lại trang.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|---|---|
| Đọc màn bằng `System.IO`, bản web không có màn | `LevelLoader` chỉ dùng `UnityWebRequest` |
| Server không gửi `Content-Encoding`, trang không chạy | Decompression fallback |
| Chỉnh nén trong Project Settings mà bản build không đổi | Chỉnh trong profile `Web` |
| Thoát lúc đang nạp bị báo là lỗi | `catch (OperationCanceledException)` riêng |
| Lỗi trong `async void` bị nuốt, màn hình đứng ở "Loading levels..." | Bắt mọi lỗi, hiện lên màn hình và `Debug.LogException` |
| Không có tiếng trên trình duyệt | "Tap to Start" |
| Chạm nhanh làm trang cuộn hoặc phóng to | Template `Fill` |
| Stripping High bỏ nhầm mã | **Không tự chặn**: phải chơi thử bản build sau khi đổi cài đặt |
| Font thiếu chữ | Chữ trong game là tiếng Anh |

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Bản build nén thế nào, vì sao cần decompression fallback?**
   Gợi ý: Gzip, từ 50,9 MB còn 15,1 MB (sau đó giảm mã và package thừa thì còn 11,2 MB). Không kiểm soát được header của máy chủ itch.io nên để loader tự giải nén. Đánh đổi là thời gian giải nén trên máy người chơi.
   Bị hỏi "sao không Brotli?": Brotli thường nhỏ hơn nhưng nén lâu hơn; chưa so hai cách trên game này.

2. **Bạn làm gì để giảm dung lượng?**
   Gợi ý: nén, tối ưu mã theo kích thước (DiskSizeLTO), stripping High, gỡ package thừa. Nói luôn rủi ro của stripping High và việc phải thử lại bản build.

3. **`async void Start` có an toàn không?**
   Gợi ý: an toàn vì phần nạp bọc `try/catch`. Thoát giữa chừng thì token huỷ request, và `OperationCanceledException` được bỏ qua im lặng.

4. **Có lỗi nào chỉ thấy trên web không?**
   Gợi ý: kể chuyện "nạp" thành "np". Editor mượn font Windows nên không lộ. Bài học là build sớm.

5. **Làm sao kiểm thử bản web mà không phải ngồi bấm?**
   Gợi ý: chạy server cục bộ, dùng Edge headless điều khiển bằng script: bấm theo lời giải của solver, kiểm thắng đủ 5 màn và Console không có lỗi. Lần đầu dùng thời gian ảo thì chỉ chụp được màn loading,
   vì nó không chờ trình duyệt biên dịch WebAssembly; phải chờ thời gian thật.
