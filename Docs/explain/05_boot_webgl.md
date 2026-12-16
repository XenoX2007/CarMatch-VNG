# 05. Scene Boot và bản build WebGL

File:
- `Assets/Scripts/Game/BootScreen.cs`
- `Assets/Scenes/Boot.unity` (scene kiểm tra nạp dữ liệu; từ `7df3e0a` không còn nằm trong bản build)
- `ProjectSettings/EditorBuildSettings.asset` (danh sách scene build: `Game.unity` bật, `Boot.unity` tắt)
- `Assets/Settings/Build Profiles/Web.asset` (profile build Web: Gzip, decompression fallback, template `Fill`)
- `Assets/WebGLTemplates/Fill/index.html` (trang web chứa game)

Commit: `8aee0d2` (BootScreen, scene Boot, cài đặt build), `b3ad9f8` (các file settings Unity tự ghi lại sau khi build, không sửa tay),
`a11a684` (đổi mọi chữ trong game sang tiếng Anh: UI, tên màn, thông báo lỗi),
`7df3e0a` (scene build đổi từ Boot sang Game), `eec2b2c` (template `Fill`, Gzip + fallback).

> **Trạng thái bản build:** bản có đủ âm thanh, tween, màn hình bắt đầu, template `Fill` và nén Gzip build xong lúc 12:08 ngày 16/12 (15,1 MB, 0 lỗi, 0 cảnh báo).
> Đã chơi thử bằng Edge headless qua server cục bộ: bấm chuột (khung game 1256x708) và chạm cảm ứng (390x844), thắng đủ 5 màn, các tiếng được phát, Console sạch, nhớ tắt tiếng sau khi tải lại trang. Chưa thử trên điện thoại thật và trên itch.io.
>
> Kết quả dưới đây là của bản **trước** đợt đó, build lúc 11:13 ngày 16/12. Đã chơi thử qua server cục bộ bằng Edge headless: script bấm chuột (cửa sổ 1280x800, khung game 960x600)
> và chạm cảm ứng (390x844) theo lời giải của solver, thắng đủ 5 màn, bấm "Next Level" giữa các màn, Console không có lỗi. Chưa thử trên điện thoại thật và trên itch.io.
>
> **Hiện nay:** bản build mở thẳng scene `Game` ([file 06](06_choi_duoc_5_man.md)). `Boot` được giữ lại để kiểm tra riêng việc nạp dữ liệu: mở `Boot.unity` trong Editor rồi bấm Play.
> Phần nói về `BootScreen` dưới đây vẫn đúng với code; sơ đồ và ví dụ khởi động trên web mô tả lúc Boot còn là scene build (trước `7df3e0a`).

## 1. Mục đích

Trước khi làm giao diện chơi thật, cần chắc chắn một điều dễ hỏng nhất trên web: **bản WebGL có đọc được các file màn trong StreamingAssets không**.
Scene `Boot` làm đúng việc đó: khi scene mở, nó gọi `LevelLoader.LoadAllAsync()` ([file 02](02_level_loader.md)) và in kết quả lên màn hình,
ví dụ "Loaded 5 levels" kèm tên từng màn, hoặc danh sách lỗi màu đỏ. Đi kèm là cài đặt build WebGL để đưa lên itch.io.
Làm việc này sớm giúp phát hiện lỗi chỉ có trên web (đường dẫn, nén file, font) khi code còn ít.

## 2. Luồng chạy

Từ lúc mở trang tới lúc thấy chữ trên màn hình (bản build có Boot là scene đầu). Với bản hiện nay, thứ tự tải giống hệt, chỉ khác tên file (`CarParking.loader.js`, `CarParking.data.unityweb`...), loader tự giải nén trước khi chạy, scene `Game` được nạp và `GameController.Start()` gọi `LoadAllAsync`:

```mermaid
sequenceDiagram
    participant B as Trình duyệt
    participant S as Máy chủ web (itch.io hoặc server cục bộ)
    participant U as Unity (WebAssembly)
    participant BS as BootScreen
    participant L as LevelLoader
    B->>S: GET index.html
    B->>S: GET Build/WebGL.loader.js
    B->>S: GET Build/WebGL.framework.js, WebGL.wasm, WebGL.data
    B->>U: biên dịch .wasm, khởi động engine
    U->>BS: nạp scene Boot, gọi Start()
    BS->>BS: SetText("Loading levels...")
    BS->>L: await LoadAllAsync(destroyCancellationToken)
    L->>S: GET StreamingAssets/Levels/index.json
    L->>S: GET level_01.json ... level_05.json (gửi cùng lúc)
    L->>L: Parse + Validate từng file
    L-->>BS: LevelLoadResult (5 màn, 0 lỗi)
    BS->>BS: SetText(Describe(result))
```

Các bước trong `BootScreen`:
1. `Start()` (dạng `async void`) đặt chữ "Loading levels...".
2. `await LevelLoader.LoadAllAsync(destroyCancellationToken)`.
3. Thành công: `SetText(Describe(result))`.
4. Bị huỷ (`OperationCanceledException`): không làm gì.
5. Lỗi khác: hiện chữ đỏ "Unexpected error: ..." và `Debug.LogException(e)`.

## 3. Nguyên lý

### `BootScreen`
- **`async void Start()`**: Unity cho phép `Start` là `async`. Nhờ vậy viết tuần tự "đặt chữ → chờ nạp → đặt chữ" mà không cần coroutine.
  `async void` có một rủi ro: lỗi ném ra ngoài không ai bắt được. Vì vậy toàn bộ thân hàm nằm trong `try/catch`.
- **`destroyCancellationToken`**: token có sẵn của `MonoBehaviour`, tự huỷ khi đối tượng bị huỷ (đổi scene, tắt game).
  Token này truyền vào `LoadAllAsync`, ở đó nó gọi `req.Abort()` cho request đang chờ (file 02). Không cần tự tạo `CancellationTokenSource` hay nhớ huỷ nó trong `OnDestroy`.
- **Có `catch` riêng cho `OperationCanceledException`**: nó cũng là một `Exception`, nên nếu chỉ có `catch (Exception)`, việc huỷ bình thường (rời scene)
  sẽ bị coi là lỗi "Unexpected error" và ghi vào Console. Huỷ là chuyện bình thường nên bỏ qua im lặng.
  Khối riêng này phải đứng **trước** `catch (Exception)`. Viết ngược lại thì C# không cho biên dịch (lỗi CS0160: khối trước đã bắt hết), nên không thể lỡ tay đặt sai thứ tự.
- **`Describe(result)`**: dựng chuỗi bằng `StringBuilder`: dòng "Loaded N levels" (N = 1 thì là "Loaded 1 level"), mỗi màn một dòng `id. name`;
  nếu không có màn nào thì thêm dòng đỏ "No playable levels."; nếu có lỗi thì thêm "N errors:" (một lỗi thì "1 error:") và từng lỗi, bọc trong `<color=#ff6b6b>...</color>`.
- **Rich text đỏ**: `UI.Text` có bật `m_RichText: 1` trong scene, nên thẻ `<color=#ff6b6b>` được vẽ thành chữ đỏ nhạt thay vì hiện nguyên văn.
  Không cần thêm một Text riêng cho lỗi.
- **`if (statusText != null)`**: Unity định nghĩa lại toán tử `==` cho `UnityEngine.Object`. Một Text **đã bị huỷ** (đối tượng C# còn đó nhưng phần
  C++ bên dưới đã mất) vẫn so `== null` là đúng. Vì vậy dòng kiểm tra này chặn cả hai trường hợp: quên gán `statusText` trong Inspector, và Text đã bị
  huỷ khi `await` xong. Lưu ý: toán tử `?.` **không** dùng được cho việc này, vì nó bỏ qua toán tử `==` của Unity.
- `statusText` là `[SerializeField] private`: gán được trong Inspector mà code khác không sửa được.

### Scene `Boot.unity`: dựng bằng script editor, không kéo thả tay
Scene được tạo bằng một đoạn script chạy trong Editor (qua lệnh eval của công cụ) thay vì kéo thả, để lặp lại được và không quên bước nào. Nội dung:
- `Main Camera`.
- `Canvas` chế độ **Screen Space Overlay** (`m_RenderMode: 0`): UI vẽ đè lên mọi thứ, không phụ thuộc camera.
- `CanvasScaler` **Scale With Screen Size**, độ phân giải tham chiếu **1920x1080**, **match 0.5**: chữ co giãn theo cả chiều rộng và chiều cao
  của cửa sổ trình duyệt một nửa mỗi bên, nên không quá to trên màn dọc hay quá nhỏ trên màn ngang.
- `StatusText`: `UI.Text` dùng font có sẵn **`LegacyRuntime.ttf`**, cỡ 48, chữ trắng, rich text bật, giãn kín Canvas và chừa lề 80 px mỗi bên.
- Đối tượng `Boot` gắn `BootScreen`; trường `statusText` được gán bằng `SerializedObject` (cách Editor ghi giá trị vào trường private có `[SerializeField]`).
- Trước khi tạo scene mới, script kiểm tra scene đang mở có thay đổi chưa lưu không, để không làm mất việc của người dùng.
- `EditorBuildSettings.asset`: lúc làm việc này `Boot.unity` là scene duy nhất được build. Từ `7df3e0a`, `Game.unity` được bật còn `Boot.unity` vẫn trong danh sách nhưng tắt (`enabled: 0`).

Lựa chọn bị loại: TextMeshPro. Đẹp hơn nhưng phải import gói TMP Essentials và tạo font asset; với một màn hình kiểm tra thì `UI.Text` đủ.
(Font mặc định của `UI.Text` thiếu chữ tiếng Việt có dấu chồng trên WebGL; cách xử lý đã chọn là đổi mọi chữ trong game sang tiếng Anh, xem mục 5.)

### Vì sao WebGL phải dùng `UnityWebRequest` và `index.json`
- Trên WebGL, `Application.streamingAssetsPath` là một **địa chỉ web** (`https://.../StreamingAssets`), không phải thư mục trên ổ đĩa.
  `File.ReadAllText` không chạy được; phải tải qua HTTP bằng `UnityWebRequest`.
- Trình duyệt **không liệt kê được thư mục** trên máy chủ, chỉ tải được file khi biết tên. Vì vậy cần `index.json` liệt kê tên các file màn;
  file này do `LevelIndexGenerator` sinh ngay trước khi build ([file 03](03_level_index_generator.md)). Trong bản build đã kiểm có đủ
  `Build/WebGL/StreamingAssets/Levels/index.json` và `level_01.json` … `level_05.json`.

### Cài đặt build: Gzip + decompression fallback
- Unity 6 có **Build Profiles**. Profile `Web` có bản Player Settings riêng, **ghi đè** Project Settings. Vì vậy phải chỉnh trong profile (`Web.asset`), không phải `ProjectSettings.asset`:
  `webGLCompressionFormat: 1` (0 = Brotli, 1 = Gzip, 2 = Disabled), `webGLDecompressionFallback: 1`, `webGLTemplate: PROJECT:Fill`, `productName: Car Parking`.
- **Vì sao nén:** người chơi tải ít hơn nhiều. Phần `Build` giảm từ **50,9 MB còn 15,1 MB**: `.wasm` 41,5 → 11,7 MB, `.data` 9,0 → 3,3 MB.
- **Vì sao cần fallback:** trình duyệt chỉ tự giải nén khi máy chủ gửi header `Content-Encoding: gzip`. Mình không chỉnh được cấu hình máy chủ của itch.io, và `python -m http.server` cũng không gửi header này.
  Không có header thì trình duyệt đưa nguyên dữ liệu nén cho Unity và game không chạy. Bật fallback thì Unity đặt đuôi `.unityweb` và kèm sẵn bộ giải nén JavaScript trong loader, nên máy chủ nào cũng chạy được.
- **Đánh đổi:** loader to hơn (khoảng 28 KB → 49 KB), và việc giải nén chạy bằng JavaScript trên máy người chơi nên tốn thêm thời gian khởi động. Đổi lại bớt tải khoảng 36 MB. Chưa đo thời gian khởi động của hai cách.
- **Trước đây dùng Disabled** (tới `eec2b2c`): chắc chạy ở mọi máy chủ nhưng tải nặng. Fallback giữ được ưu điểm đó mà nhẹ hơn.
- Lần sau mở lại thì nhanh hơn vì `webGLDataCaching: 1` (trình duyệt lưu dữ liệu vào bộ nhớ đệm).
- Bản build không phải bản Development (`m_Development: 0`), có `stripEngineCode: 1`.
- Thư mục `Build/` nằm trong `.gitignore` (`/[Bb]uild/`), không lên git. Bản build chỉ có trên máy đã build.

### Template `Fill`
Template mặc định của Unity đặt game trong một khung cỡ cố định. `Fill` là một trang HTML ngắn tự viết, cho canvas lấp đầy cửa sổ, hợp với khung của itch.io lẫn điện thoại:
- `width: 100%; height: 100%; overflow: hidden`: không có thanh cuộn. `FitCamera` ([file 06](06_choi_duoc_5_man.md)) lo việc bãi xe vừa khung.
- `touch-action: none` và `user-scalable=no`: chạm nhanh không bị hiểu thành cuộn hay phóng to trang.
- `devicePixelRatio` tối đa 2: màn hình điện thoại 3x phải vẽ nhiều pixel hơn hẳn mà mắt khó thấy khác.
- `autoSyncPersistentDataPath: true`: `PlayerPrefs` (bật/tắt tiếng) được lưu ngay vào bộ nhớ trình duyệt.
- Có thanh tiến trình, và tải hỏng thì hiện "Could not load the game: ..." thay vì đứng im.
- Các chỗ `{{{ ... }}}` được Unity điền khi build, nên đổi tên game không phải sửa HTML.

### Commit `b3ad9f8`: settings Unity tự ghi lại
Khi build, Unity (URP) tự cập nhật và ghi lại một số file: `UniversalRP.asset` (ví dụ đổi tên trường `m_LightFalloffMode`, dữ liệu lọc trước shader variant),
`DefaultVolumeProfile.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `GraphicsSettings.asset`, `MultiplayerManager.asset`, `SceneTemplateSettings.json`.
Không ai sửa tay, reviewer đã xem và không có thay đổi hành vi. Tách thành commit riêng để khi đọc lịch sử git, commit `8aee0d2` chỉ chứa thay đổi có chủ ý.

## 4. Ví dụ chạy tay (bản WebGL, server cục bộ)

Đây là bản build cũ, có Boot là scene đầu, template Default và không nén. Với bản hiện nay, từ bước 3 trở đi scene là `Game`: nạp dữ liệu y như vậy, nhưng kết quả là màn 1 hiện ra chơi được (file 06), không phải danh sách chữ.

1. Trình duyệt mở `http://127.0.0.1:8765/index.html`. Trang này (template Default) tải `Build/WebGL.loader.js`.
2. `loader.js` tải `WebGL.framework.js`, `WebGL.data` (khoảng 9 MB: scene, asset) và `WebGL.wasm` (khoảng 41 MB: mã game đã biên dịch). Thanh tiến trình chạy.
3. Trình duyệt biên dịch WebAssembly, Unity khởi động, nạp scene đầu tiên trong danh sách build: `Boot`.
4. `BootScreen.Start()` → màn hình hiện "Loading levels...".
5. `LoadAllAsync` → `GetUrl("index.json")`: đường dẫn đã có `://` nên giữ nguyên, ra `http://127.0.0.1:8765/StreamingAssets/Levels/index.json`.
   `GET` file đó, đọc được 5 tên file.
6. Gửi cùng lúc 5 request `GET .../level_01.json` … `level_05.json`, rồi chờ lần lượt.
7. Mỗi file: `JsonUtility.FromJson<LevelData>` → `Validate()` → không lỗi → thêm vào danh sách.
   Ví dụ `level_01.json`: id 1, tên "First Steps", 12 xe, red 6 xe, blue 6 xe (chi tiết ở file 02).
8. `Describe(result)` cho chuỗi:

```
Loaded 5 levels
  1. First Steps
  2. Inside Out
  3. Two Gates
  4. Hidden Cars
  5. Packed Lot
```

Không có lỗi nên không có phần chữ đỏ. (Tên màn ở đây là của dữ liệu hiện tại, suy từ code; các lần kiểm scene Boot bên dưới dùng bộ màn cũ.)

**Cách đã kiểm thử bản build:**
- Không mở `index.html` bằng cách nhấp đúp: địa chỉ `file://` bị trình duyệt chặn tải file (fetch) và WebAssembly.
- (Các bước này làm với bản không nén.) Chạy server cục bộ: `python -m http.server 8765 --bind 127.0.0.1 --directory Build/WebGL`. Đã kiểm `.wasm` được trả về với kiểu `application/wasm`.
- Mở bằng Edge chế độ headless (không có cửa sổ), điều khiển qua DevTools Protocol bằng một script Node, **chờ 45 giây thật** rồi chụp màn hình.
  Lần đầu dùng `--virtual-time-budget` thì chỉ chụp được màn loading: thời gian ảo trôi nhanh nhưng không chờ trình duyệt biên dịch WebAssembly xong.
- Kết quả: màn hình hiện dòng báo nạp đủ 5 màn cùng 5 tên màn, Console không có exception.
  (Lần kiểm đầu làm ở `8aee0d2`, lúc chữ còn là tiếng Việt và bị mất chữ có dấu chồng. Sau khi đổi sang tiếng Anh (`a11a684`), bản WebGL được build lại và kiểm lại
  cũng bằng server cục bộ + Edge headless: hiện "Loaded 5 levels" cùng 5 tên màn tiếng Anh, đủ nét chữ, không có exception. Cả hai lần đều trước luật lưới + garage.)

**Mẹo cho buổi phỏng vấn: build lại và chạy thử**
1. Mở `File > Build Profiles`, chọn `Web` (đã là profile đang dùng), bấm **Build**, chọn thư mục build, ví dụ `Build/WebGL`. Build vào thư mục khác thì đổi đường dẫn ở các bước dưới cho khớp.
   `LevelIndexGenerator` tự chạy trước khi build; nếu có màn hỏng hoặc file sai tên thì build dừng và Console nói rõ lý do.
   Lần build sau thường nhanh hơn lần đầu, nhưng vẫn nên build sẵn một bản trước buổi phỏng vấn.
2. Mở terminal ở thư mục project:
   `python -m http.server 8765 --bind 127.0.0.1 --directory Build/WebGL`
3. Mở trình duyệt vào `http://127.0.0.1:8765/`, chờ thanh tiến trình chạy hết.
4. Mẹo nhanh hơn nữa khi chỉ sửa dữ liệu màn: sửa thẳng file trong `Build/WebGL/StreamingAssets/Levels/` (nhớ sửa cả `index.json` nếu thêm file) rồi tải lại trang,
   không cần build lại. Đây cũng là cách cho thấy dữ liệu thật sự tách khỏi code.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|-----|-----------|
| Đọc file bằng `System.IO` → bản WebGL không có màn | `LevelLoader` chỉ dùng `UnityWebRequest` |
| Trình duyệt không liệt kê thư mục | `index.json` sinh tự động trước khi build |
| Rời scene khi đang nạp → ghi vào Text đã huỷ hoặc request chạy tiếp | `destroyCancellationToken` huỷ request; `statusText != null` chặn Text đã huỷ |
| Huỷ bình thường bị báo là lỗi | Có `catch (OperationCanceledException)` riêng, không để `catch (Exception)` bắt chung |
| Lỗi trong `async void` bị nuốt mất, màn hình đứng ở "Loading levels..." | Mọi lỗi được bắt, hiện chữ đỏ và `Debug.LogException` |
| Bản build nén nhưng server không gửi `Content-Encoding` → trang không chạy | Bật `webGLDecompressionFallback`, loader tự giải nén |
| Game nằm trong khung nhỏ, hoặc chạm nhanh làm trang cuộn/phóng to | Template `Fill` |
| Chỉnh nén trong Project Settings mà bản build không đổi | Biết rằng profile Web ghi đè, nên chỉnh trong `Web.asset` |
| Mở `index.html` bằng `file://` thấy trang trắng hoặc lỗi | Luôn chạy qua server HTTP cục bộ |
| Chụp màn hình kiểm thử quá sớm, chỉ thấy màn loading | Chờ thời gian thật (45 giây), không dùng thời gian ảo |
| Commit lẫn thay đổi có chủ ý với file Unity tự ghi lại | Tách thành commit `b3ad9f8` riêng |

**Lỗi font tiếng Việt trên WebGL (phát hiện ở `8aee0d2`, đã xử lý bằng `a11a684`):** lúc đó chữ trong game còn là tiếng Việt. Trên WebGL, font `LegacyRuntime.ttf` có sẵn của Unity **thiếu các chữ tiếng Việt có dấu chồng**
(ạ, ặ, ậ, ả, ỗ...), nên "nạp" đã hiện thành "np". Trong Editor không thấy lỗi vì khi font thiếu chữ, Unity trên Windows mượn font của hệ điều hành để vẽ;
trong trình duyệt thì không có font hệ thống nào để mượn.

Đã cân nhắc hai hướng:
- Thêm vào project một font có giấy phép OFL (được phép phân phối lại) như Be Vietnam Pro hoặc Noto Sans. (Không dùng Arial lấy từ Windows vì giấy phép không cho phân phối lại.)
- **Đổi mọi chữ trong game sang tiếng Anh**: UI, tên màn trong JSON, mọi thông báo lỗi. Font mặc định hiển thị tiếng Anh đầy đủ.

**Minh đã chọn hướng thứ hai**: không thêm font, toàn bộ chữ trong game là tiếng Anh. Lý do có thể nói khi phỏng vấn: không thêm asset và giấy phép phải quản lý,
build không nặng thêm. Việc đổi nằm trong commit `a11a684`; comment trong code vẫn là tiếng Việt vì người chơi không thấy.

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Vì sao có lúc trong Editor chữ hiện đúng mà bản WebGL lại mất chữ?**
   Gợi ý: lúc đó game còn dùng tiếng Việt. Editor chạy trên Windows; font `LegacyRuntime.ttf` thiếu chữ thì Unity mượn font hệ điều hành. Bản WebGL chạy trong trình duyệt, chỉ có những gì
   đóng gói trong build, nên chữ thiếu bị bỏ. Bài học: luôn kiểm thử trên đúng nền tảng sẽ nộp, và build sớm.
   Cách đã xử lý (`a11a684`): đổi mọi chữ trong game sang tiếng Anh (font mặc định đủ chữ), thay vì thêm một font OFL có đủ tiếng Việt như Be Vietnam Pro.
   Nếu bị hỏi "nếu bắt buộc phải có tiếng Việt thì sao?": thêm font OFL đó vào project và gán cho Text, rồi build lại và kiểm trên WebGL.

2. **Bản build nén thế nào, vì sao cần decompression fallback?**
   Gợi ý: Gzip, từ 50,9 MB còn 15,1 MB. Trình duyệt chỉ tự giải nén khi server gửi `Content-Encoding: gzip`; mình không kiểm soát server của itch.io nên để loader tự giải nén.
   Đánh đổi: loader to hơn chút và tốn thời gian giải nén trên máy người chơi. Trước đó mình để Disabled cho chắc, sau mới đổi.
   Nếu bị hỏi "sao không Brotli?": Brotli thường nén nhỏ hơn nhưng nén lâu hơn; Gzip là đủ cho bài này. Chưa so hai cách trên chính game này.
   Thêm ý: chỉnh trong profile Web vì profile ghi đè Project Settings.

3. **`async void Start` có an toàn không? Nếu người chơi rời scene khi đang tải thì sao?**
   Gợi ý: an toàn vì thân hàm bọc `try/catch`. Rời scene thì `destroyCancellationToken` bị huỷ, `LoadAllAsync` gọi `Abort()` cho request và ném
   `OperationCanceledException`, khối `catch` riêng bỏ qua im lặng. Nếu chỉ có `catch (Exception)` thì việc huỷ này bị coi là lỗi.
   Nếu bị hỏi "đổi thứ tự hai khối catch thì sao?": không biên dịch được (CS0160), vì `catch (Exception)` đứng trước đã bắt hết.

4. **Vì sao kiểm `statusText != null` mà không dùng `statusText?.text = ...`?**
   Gợi ý: Unity định nghĩa lại `==` để một đối tượng đã bị huỷ cũng bằng `null`. Toán tử `?.` bỏ qua toán tử này, chỉ kiểm tham chiếu C#, nên với Text đã huỷ
   nó vẫn chạy tiếp và gây `MissingReferenceException`. (Thêm nữa, C# 9 mà project dùng không cho dùng `?.` ở vế trái của phép gán.)

5. **Làm sao bạn kiểm thử bản WebGL mà không cần ngồi nhìn trình duyệt?**
   Gợi ý: chạy `python -m http.server` (không dùng `file://`), rồi dùng Edge headless điều khiển qua DevTools Protocol
   bằng script Node, chờ 45 giây thật rồi chụp màn hình. Kể chuyện lần đầu dùng thời gian ảo nên chỉ chụp được màn loading: thời gian ảo không chờ biên dịch WebAssembly.
