# KẾ HOẠCH APP TRÌNH CHIẾU NHÀ THỜ

## 0. Cách dùng với Claude Code
- Làm **từng giai đoạn**. Xong thì chạy phần "Nghiệm thu", chủ dự án duyệt rồi mới làm tiếp.
- Giao diện bám đúng ảnh trong `layout/`. Muốn đổi phải hỏi trước.
- Toàn bộ chữ trên giao diện là tiếng Việt Unicode. Chữ trong [ngoặc] trên ảnh là chỗ trống.

## 1. Yêu cầu đã chốt
- Windows 10 trở lên, máy phổ thông, có PowerPoint bản quyền. Làm exe trước, Mac sau.
- App độc lập, phi lợi nhuận, chạy offline. Build trên GitHub.
- Sửa bằng PowerPoint, lưu đè file gốc, tự giữ 3 bản cũ. Slide 16:9, nội dung đơn giản (chữ, hình).
- EDIT: màn chiếu đứng hình. GO: đưa bản mới lên, phím tắt như PowerPoint.
- Tối đa 3 màn xuất, không tính màn máy tính; máy yếu thì 1 màn.
- Chữ chạy là thông báo, bật/tắt riêng cho tivi và livestream.
- Điện thoại: tới, lui, màn đen qua Wi-Fi nội bộ.
- Thư viện chung trên Cloudflare R2, không duyệt bài, trùng thì hỏi từng bài.
- Livestream: qua OBS và app tự phát; YouTube, Facebook.
- Sáng/tối và bộ theme Công giáo.
- Giao diện hiện đại: nền phẳng tối, khung viền mảnh, bo góc, nhấn tím, biểu tượng nét trên nút chính. Theme đổi màu nhấn.
- Thêm: kiểm tra trước lễ, chặn làm phiền, xem slide kế tiếp, phím về điệp khúc, dán lời tự chia slide, sao lưu USB, đồng hồ.
- Thêm: ảnh dự phòng khi PowerPoint lỗi, gói lễ ra file, nhân bản lễ trước, cảnh báo chữ nhỏ/tràn, mã PIN, tập dượt, gửi báo lỗi.

## 2. Công nghệ đề xuất (xác nhận ở Giai đoạn 0)
- C# / .NET 10, giao diện Avalonia (để sau này dùng lại cho Mac).
- Điều khiển PowerPoint qua COM, tách thành một lớp riêng `IPowerPointService`.
- SQLite lưu thư viện và thứ tự lễ. FFmpeg cho app tự phát.

## 3. Bản đồ layout
| Ảnh | Màn hình |
|---|---|
| 01 | Màn chiếu, nền tối |
| 02 | Màn chiếu, nền sáng |
| 03 | Thư viện và soạn lễ |
| 04 | Cài đặt giao diện, theme |
| 05 | Màn xuất và livestream |
| 06 | Thư viện chung, đồng bộ, xử lý trùng |
| 07 | Điện thoại điều khiển |
| 08 | Giới thiệu, đóng góp |
| 09 | Kiểm tra trước lễ |
| 10 | Dán lời và sao lưu USB |

---

## Giai đoạn 0: Thử nghiệm rủi ro (bắt buộc làm đầu tiên)
- [ ] 0.1 Mở một file pptx bằng COM, đọc số slide, xuất ảnh thu nhỏ.
- [ ] 0.2 Thử nhúng cửa sổ PowerPoint vào khung giữa. Không ổn thì dùng cửa sổ riêng đặt đè đúng vị trí.
- [ ] 0.3 Chiếu slideshow từ **bản sao tạm** ra màn thứ hai.
- [ ] 0.4 Đứng hình: phủ ảnh slide cuối lên màn chiếu trong khi sửa file gốc.
- [ ] 0.5 Nhân hình slideshow ra 3 màn, đo độ trễ, CPU, hiệu ứng.
- [ ] 0.6 Thử ghép nhiều file mà **giữ nguyên định dạng**. Nếu lệch, chuyển sang chiếu nối tiếp từng file qua hình chờ.
- [ ] 0.7 Gửi phím từ app sang slideshow khi app đang được chọn.

**Nghiệm thu:** báo cáo từng mục đạt/không đạt trên máy thật ở nhà thờ. Chốt công nghệ.

## Giai đoạn 1: Khung app và giao diện
- [ ] 1.1 Tạo repo GitHub, cấu trúc dự án, ghi log lỗi.
- [ ] 1.2 Dựng màn chiếu theo ảnh 01: thứ tự lễ, xem trước, dải slide, EDIT/GO, cột phải, Thư viện cuối thanh bên, nút Cài đặt.
- [ ] 1.3 Dựng các màn 03 đến 06 và 08 với dữ liệu mẫu.
- [ ] 1.4 Bảng màu dùng biến chung. Chế độ Tối, Sáng, Theo Windows (ảnh 02).
- [ ] 1.5 Theme: Tím, Hồng, Trắng vàng, Xanh lá, Đỏ, Xanh dương, Đen. Theme đổi màu nhấn và thanh tiêu đề.
- [ ] 1.6 "Tự đổi theo lịch phụng vụ".
- [ ] 1.7 Nút GO và trạng thái đang phát luôn có viền và chữ rõ, kể cả ở theme Đỏ.
- [ ] 1.8 Cỡ chữ Vừa, Lớn, Rất lớn; nhớ lựa chọn.

**Nghiệm thu:** chạy được trên màn 1366×768 và 1920×1080, không mất nút.

## Giai đoạn 2: Xem trước, sửa, chiếu
- [ ] 2.1 Kiểm tra PowerPoint đã cài; nếu chưa, báo rõ cách xử lý.
- [ ] 2.2 Chọn bài → xem trước và dải slide; bấm slide để nhảy.
- [ ] 2.3 "Sửa trong PowerPoint"; lưu đè file gốc.
- [ ] 2.4 Trước khi lưu, sao lưu; giữ 3 bản gần nhất; nút khôi phục.
- [ ] 2.5 EDIT: đứng hình, phím chỉ tác động khung soạn.
- [ ] 2.6 GO: lưu, nạp bản mới, quay lại đúng slide (nếu slide bị xóa thì về slide gần nhất).
- [ ] 2.7 Phím tắt khi GO:

| Phím | Tác dụng |
|---|---|
| → ↓ Space Enter N PageDown | Tới |
| ← ↑ Backspace P PageUp | Lui |
| Số + Enter | Đến slide |
| Home / End | Đầu / cuối |
| B hoặc . | Màn đen |
| W hoặc , | Màn trắng |
| Esc | Kết thúc chiếu |
| Ctrl+P, Ctrl+A, E | Bút, mũi tên, xóa nét |
| Ctrl+L | Con trỏ laser |

- [ ] 2.8 Đối chiếu đầy đủ với danh sách phím của bản PowerPoint ở nhà thờ. Hỏi xác nhận khi bấm Esc trong giờ lễ (khác PowerPoint, cần chủ dự án đồng ý).

- [ ] 2.9 Hiện slide kế tiếp và số slide, cả ở cuối bài (bài sau).
- [ ] 2.10 Đánh dấu slide điệp khúc (tự nhận "ĐK", cho sửa tay). Phím D quay về điệp khúc; kiểm tra không trùng phím PowerPoint, cho đổi phím.

**Nghiệm thu:** sửa một lỗi chính tả giữa lúc chiếu, khán giả không thấy màn soạn.

## Giai đoạn 3: Thư viện
- [ ] 3.1 Cơ sở dữ liệu: bài, file, nhiều mùa, phần lễ, ngày hát, ⭐.
- [ ] 3.2 Nhập file/thư mục (.ppt, .pptx), kéo thả.
- [ ] 3.3 Gợi ý mùa, phần lễ từ tên file và thư mục; người dùng xác nhận.
- [ ] 3.4 Báo file trùng, thiếu font.
- [ ] 3.5 Tìm theo tên và lời, gõ không dấu; nhận cả chữ VNI, TCVN3 cũ.
- [ ] 3.6 Lọc mùa và phần lễ (ảnh 03); thêm Lễ cưới, An táng, Chầu Thánh Thể, Kinh đọc, Thông báo.
- [ ] 3.7 Lịch phụng vụ offline, tự chọn mùa của Chúa nhật tới.
- [ ] 3.8 Dán lời, tự chia slide theo mẫu; xem trước rồi mới lưu pptx (ảnh 10).
- [ ] 3.9 Sao lưu toàn bộ thư viện, thứ tự lễ, cài đặt ra USB; khôi phục trên máy khác (ảnh 10).
- [ ] 3.10 Cảnh báo slide chữ quá nhỏ hoặc tràn khung.
- [ ] 3.11 Mã PIN cho thao tác xóa, ghi đè hàng loạt, cài đặt; không chặn việc chiếu; có cách đặt lại khi quên.

**Nghiệm thu:** nhập cả thư viện thật; tìm một bài trong dưới 5 giây.

## Giai đoạn 4: Soạn lễ
- [ ] 4.1 Mẫu Chúa nhật, Cưới, An táng; mẫu tự tạo.
- [ ] 4.2 Kéo bài vào ô, đổi thứ tự, lưu và mở lại.
- [ ] 4.3 Ghép thành một lần chiếu, hình chờ giữa các bài (theo kết quả 0.6).
- [ ] 4.4 Nhớ slide thuộc file nào để sửa đúng file gốc.
- [ ] 4.5 Chèn bài đột xuất rồi quay lại chỗ cũ.
- [ ] 4.6 Khi soạn lễ, lưu sẵn ảnh từng slide. PowerPoint treo hoặc hiện hộp thoại thì chiếu ảnh, mở lại PowerPoint ở nền. Sửa bài xong thì tạo lại ảnh.
- [ ] 4.7 Gói lễ: một file chứa thứ tự, bài, hình; kèm danh sách font cần có. Mở trên máy khác, hỏi trước khi đè bài trùng.
- [ ] 4.8 Nhân bản lễ tuần trước.

**Nghiệm thu:** chiếu trọn một lễ không phải thoát slideshow.

## Giai đoạn 5: Màn xuất và chữ chạy
- [ ] 5.1 Tự nhận diện màn, nút Nhận diện, bật/tắt từng màn (ảnh 05).
- [ ] 5.2 Máy yếu hoặc thiếu cổng: tự về 1 màn và báo.
- [ ] 5.3 Đen, Trắng, Hình giáo xứ.
- [ ] 5.4 Rút/cắm HDMI không lộ giao diện điều khiển.
- [ ] 5.5 Chữ chạy: nội dung, tốc độ, cỡ chữ; bật/tắt riêng tivi và livestream.
- [ ] 5.6 Tự nhớ trạng thái, mở lại đúng slide nếu app tắt đột ngột.
- [ ] 5.7 Khi chiếu: giữ máy không ngủ; hướng dẫn bật Không làm phiền và hoãn Windows Update (app không chắc tự làm được).
- [ ] 5.8 Nút Kiểm tra trước lễ (ảnh 09): màn, font, file, Wi-Fi, pin, ổ đĩa. Mục OBS thêm ở Giai đoạn 8.
- [ ] 5.9 Đồng hồ giờ hiện tại và thời lượng livestream, chỉ hiện trên màn điều khiển.
- [ ] 5.10 Tập dượt: chạy cả lễ trên máy điều khiển, không xuất ra tivi, không livestream; có nhãn TẬP DƯỢT rõ ràng.

**Nghiệm thu:** chạy liên tục 2 giờ với 3 màn.

## Giai đoạn 6: Điện thoại (ảnh 07)
- [ ] 6.1 Máy chủ nội bộ, mã QR kèm mã phiên ngẫu nhiên.
- [ ] 6.2 Trang điện thoại: Tới, Lui, Màn đen, số slide.
- [ ] 6.3 Tự kết nối lại; nút ngắt mọi điện thoại.
- [ ] 6.4 Hướng dẫn cho phép qua Windows Firewall.

**Nghiệm thu:** thử trên iPhone và Android, không có Internet.

## Giai đoạn 7: Thư viện chung (ảnh 06)
- [ ] 7.1 Tạo R2 và Cloudflare Worker. **Không đặt khóa R2 trong app.**
- [ ] 7.2 Mỗi giáo xứ đăng ký một mã; chỉ người đăng được sửa bài của mình.
- [ ] 7.3 Đăng bài; giới hạn loại và dung lượng file; chặn file có macro.
- [ ] 7.4 Đồng bộ từng phần, tất cả; tiếp tục khi rớt mạng.
- [ ] 7.5 Trùng bài đã sửa: hỏi từng bài.
- [ ] 7.6 Báo lỗi, ẩn bài; trang quản trị tối giản để gỡ bài xấu.
- [ ] 7.7 Cảnh báo dung lượng trước khi vượt mức miễn phí.

**Nghiệm thu:** hai máy đăng và đồng bộ qua lại, không mất bản nào.

## Giai đoạn 8: Livestream qua OBS
- [ ] 8.1 Kết nối OBS WebSocket, lưu mật khẩu mã hóa.
- [ ] 8.2 Đưa slide và chữ chạy sang OBS làm nguồn hình.
- [ ] 8.3 Bắt đầu/dừng, chuyển cảnh (máy quay, điện thoại, slide) từ app.
- [ ] 8.4 Hướng dẫn phát đồng thời YouTube và Facebook (plugin nhiều luồng RTMP).
- [ ] 8.5 Thêm OBS và luồng phát vào Kiểm tra trước lễ.

**Nghiệm thu:** phát thử riêng tư 60 phút.

## Giai đoạn 9: App tự phát
- [ ] 9.1 Chọn máy quay chuyên nghiệp (qua thiết bị thu HDMI), điện thoại, micro.
- [ ] 9.2 Bố cục: toàn máy quay, toàn slide, slide ở đáy.
- [ ] 9.3 FFmpeg mã hóa bằng phần cứng nếu có; phát RTMPS bằng khóa luồng.
- [ ] 9.4 Đo độ lệch tiếng/hình, tự kết nối lại, ghi file dự phòng.
- [ ] 9.5 Máy yếu: cảnh báo, hạ 720p. **Phần chiếu trong nhà thờ luôn được ưu tiên.**

**Nghiệm thu:** phát 90 phút, màn chiếu không giật.

## Giai đoạn 10: Đóng gói Windows
- [ ] 10.1 GitHub Actions build exe và bộ cài; đưa lên Releases.
- [ ] 10.2 Kiểm tra bản mới, không tự cập nhật trong giờ lễ.
- [ ] 10.3 Màn Giới thiệu và QR đóng góp (ảnh 08).
- [ ] 10.4 Hướng dẫn một trang cho người chiếu.
- [ ] 10.5 Chạy thử song song ít nhất 2 Chúa nhật, giữ cách chiếu cũ để dự phòng.

- [ ] 10.6 "Gửi báo lỗi": gom nhật ký, phiên bản, thông tin máy thành một file; không kèm mật khẩu hay khóa luồng.

Lưu ý: exe chưa ký số sẽ bị Windows cảnh báo.

## Giai đoạn 11: Mac (sau khi Windows ổn định)
- [ ] 11.1 Viết lại lớp điều khiển PowerPoint bằng AppleScript.
- [ ] 11.2 Thử lại toàn bộ Giai đoạn 0 trên Mac (khả năng phải dùng cửa sổ PowerPoint riêng).
- [ ] 11.3 Build dmg trên GitHub; ký và notarize (cần tài khoản Apple Developer trả phí).

## 4. Câu lệnh mở đầu cho Claude Code
> Đọc `trinh chieu.md` và các ảnh trong `layout/`. Chỉ làm Giai đoạn 0. Giải thích bằng tiếng Việt cho người không biết code, xong thì dừng và chờ tôi duyệt.
