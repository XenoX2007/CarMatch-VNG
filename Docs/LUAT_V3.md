# Luật v3: lưới có tường + garage

Ngày 16/12/2026. Thay luật mũi tên (bản cuối của luật cũ: commit `d41d3ae`) và bản nháp luật làn (v2, chưa từng được code).
Chỉ học luật của game gốc "Car Match - Traffic Puzzle"; hình, màn chơi, tên màn và code đều tự làm.

## 1. Căn cứ: video Minh tự quay màn 8 của game gốc

| Thấy trong video | Luật rút ra |
|---|---|
| Giây 3: lấy xe xanh dương xong, xe xanh lá ở cột **bên cạnh** mở mắt | Bãi là lưới, hở được cả sang ngang, không chia làn |
| Xe chạy theo lối trống, rẽ, ra đường rồi mới vào thanh chờ | Xe cần một lối trống ra tới đường |
| Giây 17: xe trước cửa garage vừa đi thì xe kế tiếp ló ra ngay, số 5 thành 4 | Garage nhả xe ngay khi ô trước cửa trống |
| Garage chỉ hiện số, không hiện màu | Màu xe trong garage là thông tin ẩn |
| Garage về 0 thì đóng cửa, vẫn nằm đó | Garage luôn chắn đường như tường |
| Thanh chờ 7 ô, xe cùng màu xếp cạnh nhau, đủ 3 thì nổ | Giữ như cũ |

**Ô trống bị vây kín không mở được xe cạnh nó.** Đã thấy ở màn 72 của game gốc
(https://www.youtube.com/watch?v=nb0qIOLBAyA, khoảng giây 83–95): xe cạnh ô trống bị vây vẫn nhắm mắt,
tới khi ô đó thông ra đường mới mở mắt. Chỉ có một màn làm bằng chứng.

**Chỗ làm gọn so với bản gốc:** garage của game gốc có thể quay nhiều hướng; bản này cửa luôn quay xuống.

## 2. Luật

1. Bãi là lưới ô. Mỗi ô là tường, garage, xe hoặc trống. Đường nằm ngay dưới hàng cuối.
2. **Xe ra được** nếu nó ở hàng cuối, hoặc kề (trên, dưới, trái, phải) một ô trống có lối trống thông ra đường.
3. Chạm xe ra được: xe chạy theo lối ngắn nhất ra đường rồi vào thanh chờ, đứng cạnh xe cùng màu.
4. **Garage** có cửa quay xuống. Ô trước cửa trống thì garage nhả ngay xe kế tiếp, kể cả lúc mới vào màn.
5. Đủ 3 xe cùng màu trên thanh thì xoá.
6. Thắng: bãi, garage và thanh đều hết xe. Thua: sau khi xoá bộ ba, thanh vẫn đủ `barSize` xe.
7. Chạm xe bị chặn: xe lắc nhẹ, không tính lượt.

**Không bao giờ kẹt.** `Validate()` buộc mọi chỗ đỗ xe phải nối được ra đường nếu coi xe như ô trống (chỉ tường và garage chắn).
Vậy khi còn xe, đi từ một xe bất kỳ theo lối đó ra đường, chiếc cuối cùng gặp được luôn ra được.
Garage còn xe thì ô trước cửa luôn có xe. Nên cách thua duy nhất là đầy thanh. Code vẫn giữ `NoMoves` phòng dữ liệu chưa kiểm.

## 3. Định dạng màn

```json
{
  "id": 4,
  "name": "Hidden Cars",
  "barSize": 7,
  "hint": "optional text",
  "rows": [
    "PGB#BYO",
    "P1B#B#P",
    "OGRGGBO",
    "#R#Y#R#",
    "#R###R#"
  ],
  "garages": ["RBYGG"]
}
```

- `rows`: nhìn sao viết vậy, hàng đầu ở trên, **hàng cuối sát đường**. Mọi hàng dài bằng nhau.
- Xe: `R` red, `B` blue, `G` green, `Y` yellow, `P` purple, `O` orange, `K` pink, `C` cyan, `N` brown, `W` white.
- `#` tường, `.` ô trống, `1`–`9` garage.
- `garages`: chuỗi thứ nhất là xe trong garage `1`, chữ đầu ra trước. Không có garage thì bỏ trường này.
- Thêm màn 6: tạo `level_06.json`, không sửa code. Chạy `python Tools/level_solver.py` để kiểm.

## 4. Năm màn

| Màn | Xe | Màu | Garage | Số lớp | Thua khi chơi bừa | Thua khi chơi "tham" | Dạy gì |
|---|---|---|---|---|---|---|---|
| 1 First Steps | 12 | 2 | 0 | 4 | 0% | 0% | Chạm, gom 3 |
| 2 Inside Out | 15 | 4 | 0 | 5 | 37% | 0% | Lấy xe ngoài để mở xe trong |
| 3 Two Gates | 21 | 5 | 0 | 7 | 90% | 6% | Lối hẹp, chọn cổng mở trước |
| 4 Hidden Cars | 27 | 6 | 1 | 10 | 94% | 20% | Garage, màu ẩn |
| 5 Packed Lot | 39 | 6 | 3 | 12 | 99% | 49% | Tính trước nhiều nước |

Thanh luôn 7 ô. "Tham" = luôn chọn màu đang có nhiều nhất trên thanh, mỗi số đo 2000 ván. Đây là bot, không phải người: màn 4 và 5 cần người thật chơi thử.
Sơ đồ vẽ tay, cách xếp màu do `--suggest` của solver chọn theo tỉ lệ thua mong muốn.
