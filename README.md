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

## Lấy file exe từ GitHub
Workflow: `.github/workflows/build.yml` (chạy trên Windows, ra exe 64-bit tự chứa, không cần cài .NET).

**Cách 1: tải từ Actions (mỗi lần đẩy code)**
1. Đẩy code lên nhánh `main` (hoặc vào tab **Actions** > "build" > **Run workflow**).
2. Chạy xong (dấu tích xanh), mở lần chạy đó, mục **Artifacts**, tải `SMass-win-x64`, giải nén, chạy `SMass.exe`.

**Cách 2: phát hành bản có số (Releases)**
`git tag v0.1.0` rồi `git push origin v0.1.0`. Workflow tự đính `SMass-win-x64.zip` vào mục **Releases**.

Nếu có dấu X đỏ: mở bước "Build và đóng gói exe", chép đoạn lỗi gửi lại để sửa.
Lưu ý: exe chưa ký số nên Windows SmartScreen sẽ cảnh báo ("Thông tin thêm" > "Vẫn chạy").
