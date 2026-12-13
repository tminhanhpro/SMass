# SMass · Church Presentation (Trình chiếu nhà thờ)

App trình chiếu phi lợi nhuận phục vụ giáo xứ. Kế hoạch đầy đủ: `docs/trinh chieu.md`. Ảnh giao diện: `docs/layout/`.

## Chạy thử (Giai đoạn 1: giao diện với dữ liệu mẫu)
1. Cài .NET 8 SDK.
2. `dotnet run --project src/TrinhChieu -c Release`

Nhật ký lỗi: `%AppData%\TrinhChieu\logs\`. Cài đặt: `%AppData%\TrinhChieu\settings.json`.

## Trạng thái Giai đoạn 1
Đã dựng (chưa biên dịch thử trên máy soạn, cần `dotnet build` lần đầu):
- 1.1 cấu trúc dự án, ghi log lỗi, workflow GitHub Actions build.
- 1.2 màn chiếu theo ảnh 01 (thứ tự lễ, xem trước, dải slide, EDIT/GO, cột phải, Thư viện, Cài đặt).
- 1.3 màn 03, 04, 05, 06, 08 với dữ liệu mẫu.
- 1.4 bảng màu dùng biến chung; chế độ Tối/Sáng/Theo Windows.
- 1.5 theme Tím, Hồng, Trắng vàng, Xanh lá, Đỏ, Xanh dương, Đen (đổi màu nhấn và thanh tiêu đề).
- 1.6 tự đổi theo lịch phụng vụ (tính Phục Sinh, Mùa Vọng, Chay, Thường Niên).
- 1.7 GO/EDIT có viền dày và chữ rõ ở mọi theme.
- 1.8 cỡ chữ Vừa/Lớn/Rất lớn, nhớ lựa chọn.

- 1.11 đối chiếu ảnh 02 (nền sáng): chữ nút đang chọn dùng màu nhấn đậm; ô slide nhỏ luôn nền tối viền đậm, viền nhấn khi chọn.
- 1.10 logo SMass làm icon: file exe (app.ico), cửa sổ, thanh trên màn chiếu, mục Giới thiệu. Ảnh nằm ở `src/TrinhChieu/Assets/`.
- 1.9 biểu tượng nét trên các nút chính của màn chiếu (Tập dượt, Kiểm tra, Cài đặt, Điện thoại, Phát trực tiếp, Thư viện, Sửa, Lưu, EDIT, GO, Về điệp khúc); màu nét đổi theo màu chữ của nút.

Chưa làm: nút Tập dượt/Kiểm tra... (hiện chỉ báo "sẽ làm ở Giai đoạn X").

## Giai đoạn 2 (đang làm từng bước nhỏ)
- 2.1 kiểm tra PowerPoint đã cài chưa (đọc registry, cả Office 32-bit và 64-bit). Chưa cài hoặc là phần mềm khác thì màn chiếu hiện khung vàng kèm cách xử lý và nút "Kiểm tra lại"; mục Cài đặt > Giới thiệu có dòng phiên bản PowerPoint. Lớp `IPowerPointService` đã tạo sẵn để các bước sau thêm mở file, xuất ảnh, chiếu.
- 2.2 (phần 1) nút "Mở file .pptx": chọn file PowerPoint, app mở chế độ chỉ đọc không cửa sổ (không đụng file gốc), xuất mỗi slide ra ảnh PNG, rồi hiện ở khung xem trước, dải slide và slide kế tiếp của bài đang chọn. Lỗi (file hỏng, có mật khẩu, bị khoá) sẽ báo ngắn và ghi vào nhật ký.
- 2.3 nút "Sửa trong PowerPoint": sao lưu file gốc (giữ 3 bản gần nhất ở `%AppData%\TrinhChieu\backups\`), rồi mở file gốc trong cửa sổ PowerPoint thật; app chuyển sang EDIT. Sửa xong bấm Ctrl+S trong PowerPoint là lưu đè file gốc. Không sao lưu được thì không mở để sửa. Nạp lại slide mới khi bấm GO làm ở bước 2.6; nút khôi phục ở 2.4.
- 2.4 nút "Lưu (giữ 3 bản cũ)": sao lưu bản đang có trên đĩa rồi bấm Lưu trong PowerPoint đang mở file (không tự mở PowerPoint). Nút "Khôi phục bản cũ": chọn một trong tối đa 3 bản (ngày giờ, dung lượng) để đè lên file gốc; bản hiện tại cũng được sao lưu trước nên khôi phục nhầm vẫn quay lại được. Nếu file đang mở trong PowerPoint thì báo đóng file rồi thử lại. Hàng nút phía trên xem trước giờ xuống dòng cho vừa màn 1366×768.
- 2.5 EDIT đứng hình thật: ô "đang chiếu" ở cột phải giữ nguyên slide cuối cùng đã chiếu (kể cả khi đổi slide, đổi bài hoặc nạp lại file), có nhãn đỏ ĐANG CHIẾU / nhãn màu nhấn ĐỨNG HÌNH. Ở EDIT các phím ← → ↑ ↓ PageUp PageDown Home End chỉ di chuyển trong khung soạn (xem trước); đang gõ chữ chạy thì không bắt phím. Bấm GO để đưa slide đang soạn lên màn chiếu. Phím khi GO làm ở 2.7.
- 2.6 GO nạp bản mới: bấm GO thì app (1) sao lưu file, (2) bấm Lưu trong PowerPoint đang mở file (không cần bấm Ctrl+S trước), (3) đọc bản vừa lưu qua một bản sao tạm (không đụng cửa sổ PowerPoint đang sửa), xuất lại ảnh slide, (4) quay về đúng slide đang soạn rồi mới đưa lên màn chiếu. Tìm lại slide bằng mã SlideID của PowerPoint nên chèn, xóa, kéo slide khác không làm lạc. Slide đang xem bị xóa thì về slide gần nhất còn lại (cùng khoảng cách thì lấy slide đứng trước) và có báo. Không sửa gì (file không đổi) thì GO chuyển ngay, không nạp lại. Có lỗi (không sao lưu được, file chỉ đọc, PowerPoint đang bận hộp thoại, file hỏng/không còn slide) thì ở lại EDIT, màn chiếu vẫn đứng hình, có báo lý do. Nếu file không còn trên đĩa thì vẫn GO với bản đã nạp kèm cảnh báo. Phím khi GO làm ở 2.7.
- 2.7 phím tắt khi GO (chỉ khi đang ở GO; EDIT vẫn chỉ di chuyển trong khung soạn; đang gõ chữ chạy thì không bắt phím):
  - Tới: → ↓ Space Enter N PageDown. Lui: ← ↑ Backspace P PageUp. Home/End: slide đầu/cuối của bài.
  - Số + Enter: đến slide (gõ tối đa 4 số, quá 3 giây thì tính lại; số vượt quá thì báo, không đi).
  - B hoặc `.`: màn đen. W hoặc `,`: màn trắng. Bấm lại thì bật lại slide. Ba nút Đen/Trắng/Hình giáo xứ ở cột phải cũng điều khiển cùng trạng thái; màn chiếu phủ màu và nhãn ghi rõ MÀN ĐEN/MÀN TRẮNG.
  - Đang màn đen/trắng thì phím Tới/Lui đầu tiên chỉ bật lại slide (chưa đi tiếp). Cần đối chiếu với PowerPoint ở nhà thờ ở bước 2.8.
  - Ở slide cuối bài bấm Tới chỉ báo "Đã ở slide cuối của bài", không tự sang bài sau (ghép bài làm ở 4.3).
  - Esc, Ctrl+P, Ctrl+A, E, Ctrl+L: đã bắt phím và báo "sẽ làm ở...". Esc cần hỏi xác nhận ở 2.8; bút/laser cần nối slideshow PowerPoint thật (sau 0.7).
  - Phím B, W... chưa tác động lên màn chiếu thật vì Giai đoạn 5 (màn xuất) chưa làm; hiện chỉ đổi ô "đang chiếu" trong app.
- 2.9 slide kế tiếp và số slide: dưới ô "đang chiếu" có dòng "Slide 3/6 · tên bài" (đứng yên cùng hình khi EDIT). Ô kế tiếp ghi "Kế tiếp · slide 4/6". Ở slide cuối bài thì hiện "Hết bài · Bài sau: tên bài" kèm ảnh slide đầu của bài sau nếu bài đó đã gắn file; cuối lễ ghi "Hết lễ".

## Lấy file exe từ GitHub
Workflow: `.github/workflows/build.yml` (chạy trên Windows, ra exe 64-bit tự chứa, không cần cài .NET).

**Cách 1: tải từ Actions (mỗi lần đẩy code)**
1. Đẩy code lên nhánh `main` (hoặc vào tab **Actions** > "build" > **Run workflow**).
2. Chạy xong (dấu tích xanh), mở lần chạy đó, mục **Artifacts**, tải `SMass-win-x64`, giải nén, chạy `SMass.exe`.

**Cách 2: phát hành bản có số (Releases)**
`git tag v0.1.0` rồi `git push origin v0.1.0`. Workflow tự đính `SMass-win-x64.zip` vào mục **Releases**.

Nếu có dấu X đỏ: mở bước "Build và đóng gói exe", chép đoạn lỗi gửi lại để sửa.
Lưu ý: exe chưa ký số nên Windows SmartScreen sẽ cảnh báo ("Thông tin thêm" > "Vẫn chạy").
