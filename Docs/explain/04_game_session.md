# 04. Ván chơi (GameSession) và test tự động

File:
- `Assets/Scripts/Core/GameSession.cs` (lớp `GameSession`, `TapResult`, các enum `GameState`, `LoseReason`, `TapOutcome`)
- `Assets/Scripts/Core/GridBoard.cs`: thêm hàm `GetCar(id)`
- `Assets/Tests/EditMode/CarMatch.Core.Tests.asmdef`, `GameSessionTests.cs` (22 test), `LevelDataTests.cs` (9 test)
- `Assets/Scripts/Core/LevelData.cs`: thêm bước "bóc lớp" trong `Validate()`

Commit: `a762df7` (GameSession, GetCar, 22 test), `4f05e01` (bóc lớp trong `Validate`, comment trong GameSession, `LevelDataTests.cs`), `a11a684` (đổi thông báo sang tiếng Anh, không đổi luật), `7df3e0a` (thêm test tên màu, đếm thành 31 test).

## 1. Mục đích

File 01 có các "viên gạch" (bãi xe, thanh chờ) nhưng chưa có ai nói "ván này đang chơi, đã thắng hay đã thua".
`GameSession` là lớp điều phối một ván: nhận một lần chạm (`Tap(carId)`), cho xe ra, đưa vào thanh chờ, xét thắng/thua, rồi trả về
một `TapResult` chứa **đủ mọi dữ liệu** để phần hình ảnh diễn lại lần chạm đó (xe chạy ra hay húc rồi lùi, bay vào ô nào của thanh, có ghép 3 không,
có hiện màn thắng/thua không). Nó vẫn là C# thuần trong `CarMatch.Core`, nên test được bằng NUnit mà không cần mở scene.
Kèm theo là 31 test tự động: 22 test cho `GameSession` (so từng bước với `SolverRules`, một bản viết lại luật theo solver nằm trong file test) và 9 test `LevelDataTests` kiểm dữ liệu màn, chủ yếu là `Validate()`.

## 2. Luồng chạy

Khi vào màn (hoặc bấm chơi lại):

1. `new GameSession(levelData)` → gọi `Restart()`.
2. `Restart()`: `Level.CreateBoard()` (bãi mới), `Level.CreateHoldingBar()` (thanh trống), `State = Playing`, `MoveCount = 0`, rồi `EvaluateEnd()`.

Khi người chơi chạm một xe (`GameController` đổi chỗ chạm thành Id xe rồi gọi `Tap`, xem file 06):

```mermaid
flowchart TD
    T["Tap(carId)"] --> A{"State != Playing?"}
    A -- có --> I["Outcome = Ignored<br/>không đổi gì"]
    A -- không --> B{"Board.GetCar(carId) == null?"}
    B -- có --> V["Outcome = InvalidCar<br/>không đổi gì"]
    B -- không --> C["Board.TryRemove(car, out removed)"]
    C --> D{"removed?"}
    D -- không --> BL["Outcome = Blocked<br/>Path, BlockingCar, BlockedByObstacle, BlockedAt<br/>MoveCount không tăng"]
    D -- có --> E["Bar.Add(car)<br/>MoveCount++<br/>Outcome = Exited, InsertIndex, Matched, MatchedStartIndex"]
    E --> F["EvaluateEnd()"]
    F --> G{"Bãi trống VÀ thanh trống?"}
    G -- có --> W["State = Won"]
    G -- không --> H{"Bar.IsFull?"}
    H -- có --> L1["State = Lost, LoseReason = BarFull"]
    H -- không --> K{"Bãi trống HOẶC Board.IsDeadlocked?"}
    K -- có --> L2["State = Lost, LoseReason = NoMoves"]
    K -- không --> P["vẫn Playing"]
    W & L1 & L2 & P --> R["result.State, LoseReason,<br/>EndedGame = (State != Playing)"]
```

## 3. Nguyên lý

### Ba enum
- `GameState`: `Playing`, `Won`, `Lost`.
- `LoseReason`: `None`, `BarFull` (thanh vẫn đầy sau khi đã xoá bộ ba), `NoMoves` (còn xe mà không xe nào ra được, hoặc bãi trống mà thanh còn xe lẻ).
  Tách hai lý do để màn thua hiện câu khác nhau ("The holding bar is full." và "No car can move.", do `GameController` chọn).
- `TapOutcome`: `Ignored`, `InvalidCar`, `Blocked`, `Exited`. Phần hình ảnh (`BoardView.Play`) chỉ cần xem giá trị này để chọn animation.

### `TapResult`: gói dữ liệu cho animation
| Trường | Dùng để làm gì |
|--------|----------------|
| `Outcome`, `Car` | Chọn animation, biết xe nào |
| `Path` | Các ô xe chạy qua: tới mép nếu `Exited`, tới ngay trước vật chặn nếu `Blocked` |
| `BlockingCar`, `BlockedByObstacle`, `BlockedAt` | Animation húc: xe chạy hết `Path`, chạm vào ô `BlockedAt`, có thể rung xe chặn, rồi lùi về |
| `InsertIndex` | Xe bay vào ô nào của thanh; các xe từ ô đó trở đi trượt sang phải |
| `Matched`, `MatchedStartIndex`, `IsMatch` | 3 xe nào biến mất, từ ô nào; các xe bên phải dồn sang trái |
| `State`, `LoseReason`, `EndedGame` | Hiện màn thắng/thua đúng một lần |

Setter là `internal set`: chỉ code trong `CarMatch.Core` được ghi, phần hình ảnh chỉ đọc được, không thể lỡ tay sửa kết quả.
Vì sao trả về một gói dữ liệu thay vì phát sự kiện (event) giữa chừng: phần hình ảnh nhận đủ thông tin một lần, tự xếp thứ tự animation
(chạy ra → bay vào thanh → ghép → màn kết thúc), còn logic thì đã xong ngay lập tức. Lựa chọn bị loại: để logic chờ animation (coroutine trong logic)
làm logic phụ thuộc Unity và khó test.

`EndedGame` chỉ `true` ở **đúng lần chạm** làm ván kết thúc. Các lần chạm sau đó là `Ignored`, `EndedGame = false`, nên màn thắng/thua không hiện hai lần.
Ngoại lệ: nếu màn bị `Lost` ngay trong `Restart()` (chỉ có thể với dữ liệu chưa kiểm) thì không có lần chạm nào mang `EndedGame = true`,
nên giao diện muốn xử lý trường hợp đó thì phải tự đọc `session.State` sau khi tạo session.
`GameController` hiện không làm việc này, vì mọi màn nó nhận đều đã qua `Validate()` nên không thể kẹt ngay từ đầu.

### `Tap(carId)`: thứ tự từng bước và lý do
1. **Ván đã xong → `Ignored`.** Người chơi bấm thêm trong lúc màn thắng đang hiện thì không có gì xảy ra.
2. **Id không phải xe đang trên bãi → `InvalidCar`.** Dùng `GridBoard.GetCar(id)` (thêm trong `a762df7`), trả null nếu Id không tồn tại hoặc xe đã ra.
   Nhận Id (số) thay vì đối tượng `Car` để phần hình ảnh chỉ cần nhớ số Id gắn với mỗi sprite.
3. **`TryRemove` → bị chặn thì `Blocked`.** Bãi và thanh không đổi, `MoveCount` không tăng (chạm nhầm không tính là một nước).
4. **Ra được → `Bar.Add(car)`, `MoveCount++`.**
5. **`EvaluateEnd()`** rồi chép trạng thái vào kết quả.

**Vì sao `Bar.Add` không bao giờ ném lỗi trong `Tap`:** `HoldingBar.Add` ném lỗi khi thanh đã đầy. Nhưng nếu thanh đầy thì `EvaluateEnd` của lần chạm
trước đã đặt `Lost/BarFull`, nên lần chạm này dừng ngay ở bước 1 (`Ignored`). Lúc bắt đầu (`Restart`) thì thanh trống. Vậy mỗi khi tới được bước 4,
thanh luôn còn chỗ. Lỗi đó chỉ có thể xảy ra nếu ai đó sửa sai luật thanh đầy, và khi ấy nó sẽ lộ ra ngay (xem phần mutation check ở mục 5).

### `EvaluateEnd()`: thứ tự Won → BarFull → NoMoves
- **Thắng trước:** bãi trống **và** thanh trống.
- **BarFull:** thanh vẫn đầy (sau khi đã xoá bộ ba). Xét trước NoMoves để người chơi biết đúng lý do thua.
- **NoMoves:** không xe nào ra được nên thanh không bao giờ nhận thêm xe, không thể ghép thêm. Hoặc bãi trống mà thanh còn xe lẻ.
  Với màn hợp lệ (mỗi màu bội số của 3), trường hợp "bãi trống mà thanh còn xe lẻ" không thể xảy ra: ra hết xe nghĩa là mỗi màu đã ghép đủ.

### Vì sao `Restart()` cũng gọi `EvaluateEnd()`
Một màn có thể kẹt ngay từ đầu (ví dụ hai xe đối đầu). Nếu không xét ngay, người chơi sẽ chạm mãi vào các xe đều `Blocked` mà ván không bao giờ kết thúc.
Gọi `EvaluateEnd()` trong `Restart()` làm ván như vậy là `Lost/NoMoves` ngay khi tạo. Test `HeadOnCars_LoseWithNoMoves_Immediately` kiểm tra đúng điều này.
Màn đã qua `Validate()` thì không bị kẹt từ đầu (xem bước bóc lớp bên dưới), nên dòng này là lưới an toàn cho dữ liệu chưa kiểm.

### So với solver Python
- Trên 5 màn thật, mỗi bước của `GameSession` khớp `SolverRules` (test 200 ván chạm bừa mỗi màn). Test so với `SolverRules` trong C#, không chạy file `.py`.
- **Một chỗ lệch với dữ liệu chưa kiểm:** solver coi "đã gỡ hết xe" là thắng, không nhìn thanh. `GameSession` đòi cả thanh trống, nên nếu một màu có số xe
  không chia hết cho 3, bãi trống mà thanh còn xe lẻ thì `GameSession` cho `Lost/NoMoves`. Vì vậy comment trên hàm dựng ghi rõ: `GameSession`
  **không tự gọi `Validate()`** (dữ liệu đã được kiểm ở `LevelIndexGenerator` và `LevelLoader`), và nếu dùng dữ liệu chưa kiểm thì có chỗ lệch này.
- Vì sao không gọi `Validate()` trong hàm dựng: các test cần dựng những màn "xấu" có chủ ý (hai xe đối đầu, thanh 3 chỗ với 3 màu khác nhau) để thử
  `NoMoves` và `BarFull`; và dữ liệu thật đã được kiểm hai lần trước đó, kiểm lần ba chỉ tốn thời gian.

### Bước "bóc lớp" trong `LevelData.Validate()` (commit `4f05e01`)
Dựng thử bãi, rồi lặp: lấy mọi xe đang ra được (`GetMovableCars`), gỡ hết, lặp lại tới khi không gỡ được xe nào nữa. Bỏ qua thanh chờ.
Nếu còn sót xe thì báo lỗi `Level {id}: N car(s) can never exit (blocked by an obstacle or in a blocking cycle): Car#...; Car#....`
- Vì sao đúng: một xe đã ra được thì mãi ra được (gỡ xe khác chỉ làm đường thoáng hơn), nên thứ tự gỡ không quan trọng. Xe còn sót là xe
  kẹt vĩnh viễn: đường ra có vật cản, hoặc các xe chặn nhau thành vòng (hai xe đối đầu là vòng nhỏ nhất).
- Giống hệt `layers()` trong `level_solver.py`.
- **Giới hạn:** bóc lớp chứng minh được "mọi xe đều có lúc ra được" nhưng **không** kiểm điều kiện thanh chờ. Một màn có thể qua `Validate()` mà vẫn
  không thắng được vì thanh quá nhỏ. Điều đó vẫn cần solver (tìm kiếm trên mọi thứ tự chạm).

### Test: `CarMatch.Core.Tests.asmdef`
- Assembly test chỉ chạy trong Editor (`includePlatforms: ["Editor"]`), tham chiếu `CarMatch.Core` và bộ test của Unity (`TestAssemblies`, có NUnit).
  Không vào bản build.
- **`SolverRules`** (lớp nằm trong file test): viết lại luật một cách **độc lập**, không dùng `GridBoard`/`HoldingBar`:
  tập xe đã ra là một bitmask (`long`), `Free(i)` = không có vật cản trên đường ra và mọi xe trên đường ra đã ra, `BarCount` = tổng (số xe đã ra mỗi màu % 3).
  Hai cách tính khác nhau hoàn toàn mà ra cùng kết quả thì mới đáng tin. Nếu test chỉ gọi lại `GridBoard` để kiểm `GameSession`, một lỗi trong `GridBoard`
  sẽ "tự đồng ý với chính nó".
  Nói cho chính xác: `Free` và `BarCount` chép theo solver; điều kiện thắng/thua trong `Expected()` theo quy ước của `GameSession` (thắng đòi thanh trống).
  Với màn có mỗi màu bội số của 3 thì trùng với solver. Test so với `SolverRules`, không chạy file `.py`.

Các nhóm test (tổng 31, chạy trong Test Runner: 31 qua):

| Nhóm | Test | Số test |
|------|------|---------|
| Lời giải của solver phải thắng | `SolverSolution_Wins` × 5 màn | 5 |
| Chạm bừa 200 ván mỗi màn, mỗi bước so với `SolverRules` (Exited/Blocked, State, LoseReason); màn 3–5 phải gặp ít nhất một ván thua BarFull | `RandomTaps_MatchSolverRules_UntilGameEnds` × 5 | 5 |
| Màn nhỏ dựng riêng: kẹt ngay từ đầu, xe bị vật cản chắn, thanh 3 chỗ đầy | `HeadOnCars_...`, `CarBlockedByObstacle_...`, `BarFullAfterMatch_...` | 3 |
| Dữ liệu animation của level_01 | `Level01_BlockedCar_ReturnsPathAndBlocker`, `Level01_ThirdRed_ReturnsMatchData` | 2 |
| Chạm sau khi thắng/thua không đổi gì | `TapAfterWin_ChangesNothing`, `TapAfterLoss_ChangesNothing` | 2 |
| Restart về đúng trạng thái đầu, rồi vẫn thắng được | `Restart_ReturnsToInitialState` × 5 | 5 |
| `Validate()`: 5 màn thật hợp lệ; xe bị vật cản chắn và hai xe đối đầu bị loại; chuỗi xe chặn nhau vẫn được nhận; "Red", " red", "red" là một màu và ghép được | `LevelDataTests` | 9 |

Lựa chọn bị loại: chỉ chơi thử bằng tay trong Unity. Chậm, không lặp lại được, và không thể chơi 1000 ván sau mỗi lần sửa code.

## 4. Ví dụ chạy tay với level_01.json

Bãi lúc đầu (Id xe như file 01; R = red, B = blue):

```
y4:  .   .   B4  B4  .
y3:  .   B2  B2  .   .
y2:  R0  .   .   .   .
y1:  R0  .   R1  B5  R3
y0:  .   .   R1  B5  R3
     x0  x1  x2  x3  x4
```

`new GameSession(level)` → `Restart()` → `EvaluateEnd()`: bãi chưa trống, thanh không đầy, có xe ra được (không kẹt) → `State = Playing`.

**Chạm nhầm trước:** `Tap(1)` (xe đỏ (2,0) hướng lên).
- `GetCar(1)` có xe. `TryRemove`: đi từ (2,2) lên (2,3) gặp xe 2 → không gỡ.
- `TapResult`: `Outcome = Blocked`, `Path = [(2,2)]`, `BlockingCar = xe 2` (blue (1,3) right), `BlockedByObstacle = false`, `BlockedAt = (2,3)`,
  `State = Playing`, `EndedGame = false`. `MoveCount` vẫn 0, bãi vẫn 6 xe.
- Phần hình ảnh: xe 1 chạy lên 1 ô (2,2), húc vào (2,3), lùi về chỗ cũ.

**Lời giải** `red(0,1)^ blue(1,3)> red(4,0)^ blue(3,4)< red(2,0)^ blue(3,1)v` = `Tap(0), Tap(2), Tap(3), Tap(4), Tap(1), Tap(5)`:

| Lần chạm | Outcome | Path | InsertIndex | Matched (MatchedStartIndex) | Thanh sau bước | MoveCount | State | EndedGame |
|----------|---------|------|-------------|-----------------------------|----------------|-----------|-------|-----------|
| `Tap(0)` | Exited | (0,3) (0,4) | 0 | không (-1) | [R0] | 1 | Playing | false |
| `Tap(2)` | Exited | (3,3) (4,3) | 1 | không (-1) | [R0, B2] | 2 | Playing | false |
| `Tap(3)` | Exited | (4,2) (4,3) (4,4) | 1 | không (-1) | [R0, R3, B2] | 3 | Playing | false |
| `Tap(4)` | Exited | (1,4) (0,4) | 3 | không (-1) | [R0, R3, B2, B4] | 4 | Playing | false |
| `Tap(1)` | Exited | (2,2) (2,3) (2,4) | 2 | R0 R3 R1 (0) | [B2, B4] | 5 | Playing | false |
| `Tap(5)` | Exited | rỗng (đầu xe (3,0) đã sát mép) | 2 | B2 B4 B5 (0) | [] | 6 | **Won** | **true** |

Ở `Tap(5)`, `EvaluateEnd` thấy bãi trống và thanh trống → `Won`, `LoseReason = None`. Sau đó `Tap(...)` bất kỳ → `Ignored`, `EndedGame = false`.
(Một phần các con số này được hai test `Level01_BlockedCar_...` và `Level01_ThirdRed_...` khẳng định: dữ liệu Blocked của `Tap(1)` đầu tiên, `InsertIndex = 1` ở `Tap(3)`,
`InsertIndex = 2` cùng `MatchedStartIndex = 0` ở lần `Tap(1)` thứ hai, và thanh còn 2 xe. `Path` lúc Exited, `MoveCount` từng bước và `Tap(5)` không có assert riêng;
chuyện thắng thì `SolverSolution_Wins` chỉ kiểm ở mức "cuối cùng là Won, MoveCount bằng số xe".)

**Một ván thua BarFull ngắn (level_05.json, lưới 8x8, `barSize = 5`):** màn 1 không thể thua do thanh (6 xe, thanh 7 chỗ), nên lấy màn 5.
Đây là cách thua nhanh nhất, 5 lần chạm (tìm bằng script nháp, mỗi bước đã kiểm lại đường ra):

| Lần chạm | Xe | Path | InsertIndex | Thanh sau bước | State |
|----------|----|------|-------------|----------------|-------|
| `Tap(5)` | red (6,5) right, đầu (7,5) | rỗng (sát mép phải) | 0 | [R5] | Playing |
| `Tap(6)` | blue (2,6) up, đầu (2,7) | rỗng (sát mép trên) | 1 | [R5, B6] | Playing |
| `Tap(4)` | orange (5,7) left, đầu (4,7) | (3,7) (2,7) (1,7) (0,7), thông vì xe 6 vừa rời (2,7) | 2 | [R5, B6, O4] | Playing |
| `Tap(9)` | orange (6,6) right, đầu (7,6) | rỗng | 3 | [R5, B6, O4, O9] | Playing |
| `Tap(10)` | blue (1,1) left, đầu (0,1) | rỗng | 2 (chen sau B6) | [R5, B6, B10, O4, O9] | **Lost, BarFull**, `EndedGame = true` |

Sau lần chạm cuối, thanh có 5/5 xe, không có màu nào đủ 3 → `Bar.IsFull` → thua, dù trên bãi còn 13 xe. Bài học cho người chơi: đừng mở nhiều màu cùng lúc.

## 5. Lỗi thường gặp và cách code đã chặn

| Lỗi | Cách chặn |
|-----|-----------|
| Bấm tiếp sau khi thắng/thua làm ván chạy tiếp hoặc hiện màn kết thúc hai lần | Bước 1 trả `Ignored`; `EndedGame` chỉ `true` một lần (test `TapAfterWin/Loss_ChangesNothing`) |
| Chạm xe đã ra (sprite chưa kịp xoá) hoặc Id rác | `GetCar` trả null → `InvalidCar` |
| Chạm nhầm bị tính là một nước | `MoveCount++` chỉ ở nhánh `Exited` |
| Thêm vào thanh đầy làm ném lỗi giữa ván | Thanh đầy là đã `Lost` từ lần chạm trước, `Tap` dừng ở `Ignored` |
| Màn kẹt từ đầu, người chơi chạm mãi không hết ván | `Restart()` gọi `EvaluateEnd()` |
| Chơi lại mà còn sót trạng thái ván cũ | `Restart()` dựng lại bãi và thanh từ `LevelData` gốc (test `Restart_ReturnsToInitialState`) |
| Màn có xe kẹt vĩnh viễn (vật cản chắn, hai xe đối đầu) lọt qua kiểm tra | Bước bóc lớp trong `Validate()` (commit `4f05e01`) |
| Test "tự kiểm chính nó" nên không bắt được lỗi | `SolverRules` viết lại luật theo cách khác hẳn (bitmask) |

**Mutation check (chứng minh test bắt được lỗi thật):** agent chính cố ý sửa `else if (Bar.IsFull)` thành `else if (false && Bar.IsFull)`
(tức là tắt luật thua vì thanh đầy) rồi chạy test: 6 trên 22 test `GameSessionTests` báo đỏ. Sau đó khôi phục lại code đúng.
Nếu sửa sai luật mà không test nào đỏ, nghĩa là bộ test vô dụng ở chỗ đó. Lúc làm thử này `LevelDataTests` chưa có, nên con số là trên 22 chứ không phải 31.

**Câu chuyện "màn hợp lệ thì không thể kẹt" (hay để kể khi phỏng vấn):** lúc đầu agent chính cho rằng màn đã qua `Validate()` thì không thể kẹt, nên
`NoMoves` chỉ là chuyện của dữ liệu xấu. Reviewer chỉ ra `Validate()` lúc đó chỉ kiểm vị trí và số xe mỗi màu, không kiểm xe bị vật cản chắn hay hai xe đối đầu.
Sửa bằng bước bóc lớp (giống `layers()` của solver). Sau khi sửa, khẳng định ban đầu mới đúng: vì xe ra được thì mãi ra được, màn qua bóc lớp
không bao giờ rơi vào `NoMoves` khi còn xe, dù người chơi chạm theo thứ tự nào. Nhưng phải nói rõ giới hạn: bóc lớp không nhìn thanh chờ. Cách thua
duy nhất còn lại là `BarFull`, và việc màn có thắng được với số ô thanh chờ đã cho hay không vẫn cần solver.

**Trục trặc của Unity:** assembly test bị báo "no scripts associated" (không có script nào) cho tới khi file `.cs` được import lại với file `.meta` mới.
Mẹo: xoá file `.meta` của file test rồi Refresh (Ctrl+R) để Unity import lại.

## 6. Câu hỏi phỏng vấn có thể gặp

1. **Vì sao tách `GameSession` ra khỏi MonoBehaviour?**
   Gợi ý: logic thắng/thua test được bằng NUnit trong vài giây (31 test, 1000 ván chạm bừa) mà không cần scene; phần hình ảnh chỉ đọc `TapResult` để làm animation.
   Đổi giao diện (2D sang 3D) không đụng tới luật chơi.

2. **Tại sao `EvaluateEnd` xét thắng trước, rồi thanh đầy, rồi hết nước?**
   Gợi ý: thắng là khi cả bãi và thanh trống, không thể đồng thời thua. Thanh đầy xét trước hết nước để báo đúng lý do khi cả hai cùng đúng
   (ví dụ thanh đầy và các xe còn lại cũng bị chặn): nguyên nhân trực tiếp là thanh đầy.

3. **Làm sao bạn biết luật trong game khớp với solver?**
   Gợi ý: trong file test có `SolverRules`, viết lại luật bằng bitmask, độc lập với `GridBoard`/`HoldingBar`: `Free` và `BarCount` chép theo solver,
   còn điều kiện thắng theo quy ước của `GameSession` (thắng đòi thanh trống), trùng với solver khi mỗi màu bội số của 3. Trên 5 màn thật, chạy 200 ván chạm bừa
   mỗi màn và so từng bước với `SolverRules` (test không chạy file `.py`). Thêm: lời giải solver in ra cho 5 màn đều thắng trong `GameSession`.
   Nói rõ: 22 test là của `GameSession`, 9 test còn lại kiểm dữ liệu màn (chủ yếu là `Validate()`). Cả 31 đều là test của Core, không test phần hình.
   Thêm mutation check: tắt luật thanh đầy thì 6 test đỏ, nghĩa là test thật sự bắt được lỗi.

4. **Có thể thua vì `NoMoves` ở màn thật không?**
   Gợi ý: không. Màn thật qua bước bóc lớp của `Validate()`, nghĩa là mọi xe đều có lúc ra được; xe ra được thì mãi ra được, nên khi còn xe luôn có ít nhất một xe chạm được.
   Màn thật chỉ có thể thua vì `BarFull`. `NoMoves` vẫn giữ trong code làm lưới an toàn cho dữ liệu chưa kiểm (test dựng màn nhỏ để thử nó).
   Nói thêm câu chuyện: ban đầu `Validate()` chưa kiểm điều này, reviewer chỉ ra, và đã sửa bằng bóc lớp.

5. **Sửa nhanh: thêm bộ đếm "số lần chạm nhầm" hoặc nút Undo thì sửa ở đâu?**
   Gợi ý: đếm chạm nhầm: thêm một thuộc tính và tăng nó trong nhánh `Blocked` của `Tap`. Undo: đơn giản nhất là lưu danh sách Id đã `Exited`, khi Undo thì
   `Restart()` rồi `Tap` lại mọi Id trừ cái cuối (màn nhỏ nên chạy lại rất nhanh, và chắc chắn đúng vì dùng cùng một luật). Viết thêm một test cho mỗi tính năng.
