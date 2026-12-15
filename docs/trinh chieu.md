# KẾ HOẠCH APP TRÌNH CHIẾU NHÀ THỜ

## 0. Cách dùng với Claude Code
- Làm **từng giai đoạn**. Xong thì chạy phần "Nghiệm thu", chủ dự án duyệt rồi mới làm tiếp.
- Giao diện bám đúng ảnh trong `layout/`. Muốn đổi phải hỏi trước.
- Ảnh trong `app-mau/` (M01 đến M21) là app khác, chỉ để tham khảo **tính năng** (Giai đoạn 12), không phải bố cục phải theo.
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
- Thêm (từ app mẫu, Giai đoạn 12): cấu trúc lễ có phần bật/tắt, thư viện Kinh, sách hát, chèn video, đếm ngược trước lễ, màn hình chính, ngày lễ và bài đọc, giao diện chiếu, hướng dẫn nhanh 11 bước.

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
- [ ] 2.3 "Sửa trong PowerPoint"; lưu đè file gốc. (Lỗi không lưu được khi PowerPoint đang mở file: xem 13.3.)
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
- [ ] 3.7 Lịch phụng vụ offline, tự chọn mùa của Chúa nhật tới. (Màn Lịch phụng vụ đầy đủ: xem 13.6.)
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
- [ ] 6.2 Trang điện thoại: Tới, Lui, Màn đen, số slide. (Mở rộng điều khiển: xem 13.4.)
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
- [x] 9.1 Chọn máy quay chuyên nghiệp (qua thiết bị thu HDMI), điện thoại, micro. (9.1a dò FFmpeg và thiết bị, 9.1b hộp chọn, 9.1c điện thoại qua Wi-Fi: xong)
- [x] 9.2 Bố cục: toàn máy quay, toàn slide, slide ở đáy. (xong: lõi `LiveLayout`, ô chọn và xem thử trong hộp 9.1b; đổi lúc đang phát làm ở 9.3)
- [x] 9.3 FFmpeg mã hóa bằng phần cứng nếu có; phát RTMPS bằng khóa luồng. (9.3a dựng lệnh phát, khoá luồng cất mã hoá: xong; 9.3b bộ phát chạy nền, đổi bố cục lúc phát, dừng êm, tự chuyển sang CPU: xong; 9.3c hộp thoại và nối vào màn chiếu: xong, hộp thoại chưa biên dịch ở máy thử)
- [x] 9.4 Đo độ lệch tiếng/hình, tự kết nối lại, ghi file dự phòng. (9.4a tự kết nối lại, 9.4b ghi file dự phòng, 9.4c đo lệch tiếng/hình: xong)
- [x] 9.5 Máy yếu: cảnh báo, hạ 720p. **Phần chiếu trong nhà thờ luôn được ưu tiên.** (xong: FFmpeg chạy ưu tiên thấp; trước khi phát đoán máy yếu và chọn 720p một lần; trong lúc phát đo tốc độ tức thời, chậm kéo dài thì tự hạ 720p và chạy lại FFmpeg; đã 720p thì chỉ cảnh báo. Chưa thử trên Windows và card mã hoá thật)

**Nghiệm thu:** phát 90 phút, màn chiếu không giật.

## Giai đoạn 10: Đóng gói Windows
- [x] 10.1 GitHub Actions build exe và bộ cài; đưa lên Releases. (xong: `installer/SMass.iss` Inno Setup, cài riêng cho người dùng không cần quyền quản trị, workflow tự cài thử, mở thử, gỡ thử; chưa chạy trên GitHub lần nào)
- [x] 10.2 Kiểm tra bản mới, không tự cập nhật trong giờ lễ. (xong: chỉ báo và mở trang tải, app không tự tải hay cài; không kiểm và không báo khi màn chiếu đang bật hoặc đang livestream)
- [x] 10.3 Màn Giới thiệu và QR đóng góp (ảnh 08). (xong: ô QR chọn ảnh do chủ dự án cung cấp, dòng chữ dưới mã, hỏi PIN khi đổi, không có trên màn chiếu/livestream/điện thoại; khung giấy phép và nút mở trang dự án; chưa biên dịch trên Windows, chờ chủ dự án chọn ảnh QR thật)
- [x] 10.4 Hướng dẫn một trang cho người chiếu. (xong phần phần mềm: `docs/huong-dan-1-trang.html`, nút mở trong app, phép thử; chủ dự án đọc lại cột phím và mục sự cố)
- [ ] 10.5 Chạy thử song song ít nhất 2 Chúa nhật, giữ cách chiếu cũ để dự phòng.

- [x] 10.6 "Gửi báo lỗi": gom nhật ký, phiên bản, thông tin máy thành một file; không kèm mật khẩu hay khóa luồng.

Lưu ý: exe chưa ký số sẽ bị Windows cảnh báo.

## Giai đoạn 11: Mac (sau khi Windows ổn định)
- [ ] 11.1 Viết lại lớp điều khiển PowerPoint bằng AppleScript.
- [ ] 11.2 Thử lại toàn bộ Giai đoạn 0 trên Mac (khả năng phải dùng cửa sổ PowerPoint riêng).
- [ ] 11.3 Build dmg trên GitHub; ký và notarize (cần tài khoản Apple Developer trả phí).

## Giai đoạn 12: Bổ sung theo app mẫu (ảnh `docs/app-mau/M01` đến `M21`)
Nguồn: 21 ảnh chụp một app trình chiếu khác do chủ dự án gửi (ảnh M21 gửi bổ sung sau). Chỉ lấy **tính năng**; giao diện vẫn bám `layout/`, không chép nguyên màn của app mẫu.
Đề xuất thứ tự: làm sau 8.5, trước Giai đoạn 9 (chủ dự án đổi được). Mục ghi **(hỏi)** cần chủ dự án trả lời trước khi làm.

**Khác biệt gốc:** app mẫu tự dựng trang chữ từ lời bài; app mình chiếu file PowerPoint. Nên mỗi mục dưới đây nói rõ cách làm hợp với app mình.

**Đã có, không làm lại:**
| Trong ảnh mẫu | App mình |
|---|---|
| Tới/lui, số + Enter, B và dấu chấm, Home/End, Esc có hỏi lại (M15) | 2.7, 2.8 |
| Khoá màn chiếu khi sửa, Enter đưa lên TV (M15) | EDIT/GO (2.5, 2.6) |
| Sáng/Tối/Theo máy, màu nhấn (M17) | 1.4, 1.5 (màu thêm ở 12.13) |
| Kiểm tra trước lễ (M20) | 5.8, 8.5 (kiểm nội dung lễ ở 12.16) |
| Sao lưu và nhập lại thư viện (M20) | 3.9, 3.9b |
| Nhập .ppt/.pptx, tìm không dấu theo tên và lời (M01, M02) | 3.2, 3.5 (thiếu .pps ở 12.4) |
| Lặp ĐK sau mỗi câu, ĐK tô màu (M07) | 3.8, chỉ khi dán lời; làm cho mọi bài ở 12.5 |
| Mẫu lễ, lưu mẫu tự tạo (M10 đến M14) | 4.1 (phần thiếu ở 12.1) |
| Gói lễ mang sang máy khác (M20) | 4.7 (thiếu video, xem 12.7) |

**Còn thiếu:**
- [ ] 12.0 **(hỏi)** Chốt cách làm với nội dung chữ. Đề xuất: Kinh, lời gõ, màn hình chính, đếm ngược, thông báo lưu dạng chữ trong thư viện, app tự ghi ra .pptx (dùng `PptxWriter`) theo "Giao diện chiếu" (12.12), để mọi thứ vẫn đi qua một đường chiếu.
- [ ] 12.1 Cấu trúc lễ có phần bật/tắt (M01, M09 đến M14). Mỗi lễ gồm các phần theo thứ tự; mỗi phần có tên, loại (Bài hát, Kinh/chữ, Màn hình), công tắc bật/tắt, nút "Tuỳ chọn", lên/xuống/xoá, "Thêm phần". Hộp "Tạo cấu trúc mới"/"Sửa cấu trúc": bắt đầu từ cấu trúc có sẵn hoặc "Theo buổi đang soạn"; nút Lưu, "Lưu thành cấu trúc mới", "Lưu và tạo buổi mới". Cấu trúc có sẵn: Lễ ngày thường, Chúa nhật/Lễ trọng (Đếm ngược, Màn hình chính, Kinh trước lễ, Nhập lễ, Thương xót, Vinh danh, Đáp ca, Alleluia, Tin kính, Lời nguyện tín hữu, Dâng lễ, Thánh thánh, Chiên Thiên Chúa, Hiệp lễ, Thông báo, Kết lễ, Kinh sau lễ), Chầu Thánh Thể (Hát mở đầu, Kinh dâng chầu, Lời Chúa, Suy niệm, Hát thờ lạy, Kinh nguyện, Cầu nguyện chung, Hát Đấng Cực Trọng, Phép lành Thánh Thể, Hát kết thúc, Thông báo). Cột "Tạo mới" bên trái: Lễ thường, CN/Lễ trọng, Chầu, Tự tạo; mỗi loại có biểu tượng bánh răng để sửa các phần theo giáo xứ (M21). **(hỏi)** nút "Tuỳ chọn" của mỗi phần chứa gì (ảnh không cho thấy); danh sách phần và phần nào mặc định bật cần duyệt lại.
- [ ] 12.2 Thư viện Kinh tách khỏi Bài hát (M06, M09). Kinh là chữ (Lạy Cha, Tin kính...), có thư mục, tìm theo tên và lời, tự chia trang. Ô "Thêm vào" chỉ liệt kê các phần loại Kinh/chữ của lễ (Kinh trước lễ, Đáp ca, Alleluia, Tin kính, Kinh sau lễ). Đúp chuột để thêm vào lễ; kéo thả vào phần hoặc sang sách khác; chuột phải: chuyển sách, sửa, xoá. Nút thu gọn cột thư viện.
- [ ] 12.3 Sách hát (M01 đến M05): nhóm bài thành sách (thư mục), tạo sách mới, tạo bài mới ngay trong thư viện, tìm theo tên bài, lời bài, tên sách. Mỗi bài có nút Thêm vào lễ, Sửa, Xuất, Xoá khi rê chuột. Không thay cho lọc mùa và phần lễ ở 3.6.
- [ ] 12.4 Xuất tất cả bài hát ra thư mục: mỗi bài một file, mỗi sách một thư mục con (M03). Nhập thêm .pps/.ppsx (M02). **(hỏi)** App mẫu có định dạng bài riêng `.mass`; nếu chủ dự án gửi vài file mẫu thì làm bộ nhập, không có thì bỏ.
- [ ] 12.5 Hộp "Nhập lễ" khi thêm bài vào một phần (M07): ô tìm, nút lọc theo phần lễ; lọc "Đã chuẩn nhận" (thêm dấu chuẩn nhận cho bài, tự đánh dấu tay; **(hỏi)** có danh sách chuẩn nhận có sẵn không); tích chọn từng câu/slide muốn chiếu (ĐK tô màu); công tắc "Lặp ĐK sau mỗi câu" cho bất kỳ bài nào; số trang sẽ thêm; số lần đã dùng (lấy từ bảng ngày hát); nút "Sửa cho lễ này" (làm bản sao riêng của lễ, không đổi thư viện) và "Xoá khỏi thư viện".
- [ ] 12.6 Soạn chữ trực tiếp vào phần lễ (M07 tab "Soạn chữ", M06 "+ Thêm đoạn"): gõ hoặc dán chữ, tự chia trang như 3.8, thêm thẳng vào phần mà không bắt lưu vào thư viện.
- [ ] 12.7 (12.7a cách A xong: nút "Video" nhúng video vào slide .pptx; còn 12.7b cách B app tự phát, phím Space phát/dừng, hình thu nhỏ, cảnh báo gói lớn, chờ thử trên máy thật) Chèn video (M01, M06, M07, M09, M15, M20). **Thử trước:** phát video 1080p ra 3 màn trên máy yếu, đo độ giật, tiếng đi đâu (tivi hay loa máy), có đưa được sang OBS không. Rồi làm: nút "Chèn video" ở hộp Nhập lễ và "+ Video" trong phần; video là một trang trong lễ, có hình thu nhỏ; phím Space phát/dừng khi đang ở trang video; gói lễ (4.7) kèm file video, cảnh báo khi gói quá lớn.
- [ ] 12.8 Đếm ngược trước lễ (M01, M08): công tắc ở đầu lễ; hộp chọn giờ bắt đầu và lời nhắc (mỗi dòng một dòng trên màn hình, ví dụ nhắc tắt chuông điện thoại); tivi hiện thời gian còn lại, đếm lùi từng giây. **(hỏi)** hết giờ thì đứng ở 0:00 hay tự sang phần kế.
- [ ] 12.9 Màn hình chính (M01, M15): trang mở đầu của lễ có tên lễ (ví dụ "Thánh lễ", "Chầu Thánh Thể"), có thể thêm nhiều màn hình (tên giáo xứ, ngày, hình). Phím H về Màn hình chính. **(hỏi)** H hiện đang để dành cho PowerPoint (xem 2.10b), cần đối chiếu ở 2.8.
- [ ] 12.10 Ngày lễ (M01, M15): ô "Chọn ngày lễ" kèm lịch; chọn ngày thì hiện tên ngày phụng vụ và tự chọn mùa (dùng 3.7); ngày chọn là ngày ghi "đã hát". Phím L chọn ngày lễ để lấy Đáp ca, Alleluia của ngày đó. **(hỏi)** nguồn bài đọc (Lectionary), tự tải về dùng offline: xem 13.6; chưa có nguồn thì làm ô nhập tay. Nút hình quyển sách cạnh ô ngày: ảnh không cho thấy mở ra gì, chủ dự án cho biết. Phần lịch và bài đọc gộp vào 13.6.
- [ ] 12.11 Phím tắt bổ sung (M15): Shift+→/← phần lễ kế/trước; Ctrl+→/← bài hoặc đoạn kế/trước; H; F5 bắt đầu chiếu; F1 mở hộp "Phím tắt" (liệt kê theo nhóm Khi chiếu, Soạn). Phím bấm khi đang chọn màn chiếu cũng chuyển về cửa sổ điều khiển, nên lỡ bấm chuột lên TV vẫn điều khiển bình thường. Kiểm tra không trùng phím PowerPoint, cho đổi phím như 2.10b.
- [ ] 12.12 Giao diện chiếu cho slide do app tạo (M18, M19; nút bảng màu ở thanh trên, có ô xem trước): mẫu màu (6 mẫu), màu nền, chữ, ĐK/ALL, số câu, đáp (nhập mã màu); font (mặc định Be Vietnam Pro), kiểu chữ thường/vừa/đậm/nghiêng; cỡ chữ tự động hay cố định và cỡ tối thiểu (ghi chú: TV 32 inch đọc rõ từ khoảng 5 m); căn đều/căn giữa; giãn dòng; tỉ lệ 16:9, 16:10, tự nhập; lề mỏng/rộng; chuyển trang mờ dần hoặc không; ảnh nền (không, giấy trắng, giấy kem, giấy vàng, ảnh khác). Áp cho slide app tự ghi (lời dán, kinh, màn hình chính, đếm ngược). Bài PowerPoint nhập vào giữ thiết kế của nó. Mờ dần làm được cho cả bài PowerPoint ở màn chiếu. **(hỏi)** 16:10 và tỉ lệ tự nhập sẽ lệch với bài PowerPoint 16:9.
- [ ] 12.13 Giao diện app ở thanh trên (M17): bảng nhỏ chọn Theo máy/Sáng/Tối và màu nhấn ngay trên thanh trên; thêm màu nhấn Cam, Xanh ngọc, Xám.
- [ ] 12.14 Thanh trên và lễ như một tài liệu (M01, M06, M20): tên lễ sửa ngay trên thanh; nút Mới, Mở, Lưu lễ; chấm cam ở nút Lưu khi có thay đổi chưa lưu; menu "..." gom Kiểm tra buổi lễ, Hướng dẫn nhanh, Xuất gói chiếu, Sao lưu thư viện, Nhập thư viện từ bản sao lưu. **(hỏi)** chấm xanh cạnh tên lễ nghĩa là gì.
- [ ] 12.15 Dải trang của cả lễ ở dưới (M01, M06, M09): các thẻ gom theo phần ("MÀN HÌNH CHÍNH", "KINH TRƯỚC LỄ"), số trang đánh liên tục toàn lễ; tiêu đề cột giữa ghi số trang (ví dụ "THÁNH LỄ 3 trang"); dòng đường dẫn dưới xem trước ("Kinh trước lễ › Kinh Lạy Cha › Trang 1 · 2/3") kèm mũi tên tới/lui và ô "Kế tiếp". Góc dưới phải có thanh trượt phóng to/thu nhỏ hình thu nhỏ (M21). Phụ thuộc 4.3.
- [x] 12.16 (xong: phần chưa có bài, file bài và video nhúng mất file, chữ quá nhỏ hoặc tràn, trong Kiểm tra trước lễ) "Kiểm tra buổi lễ" về nội dung (M20): phần đang bật mà chưa có bài hoặc trang, bài mất file, video mất file, chữ quá nhỏ (3.10). Gộp vào hộp Kiểm tra trước lễ (5.8). **(hỏi)** app mẫu kiểm những gì (ảnh chỉ thấy tên mục).
- [ ] 12.17 (tuỳ chọn) Khi nhập bài font cũ VNI/TCVN3 (M02), tạo thêm bản .pptx chữ Unicode để chiếu, giữ nguyên file gốc. Hiện 3.5 chỉ đổi để tìm kiếm.
- [ ] 12.18 Hướng dẫn nhanh 11 bước (M01, M06, M20, M21): thẻ "Bắt đầu nhanh 6/11" ở góc dưới phải có thanh tiến độ, thu gọn và đóng được; mở lại từ menu "...". Mở rộng ra là danh sách bước, bước hiện tại có mô tả và nút "Chỉ chỗ" (sáng lên đúng nút cần bấm trên màn hình); bước xong thì gạch và có dấu tích xanh, tự tích khi người dùng làm đúng. Các bước thấy được: 1 Chọn loại buổi (hướng dẫn dùng mục Tạo mới và bánh răng), 2 Chọn ngày lễ, 3 Mở thư viện Bài hát, 4 Thêm bài hát vào Nhập lễ, 5 Thêm kinh vào Kinh trước lễ, 6 Sửa chữ ngay trên trang, 7 Đổi giao diện chiếu, 8 Bắt đầu chiếu, 9 Chuyển trang khi chiếu, 10 Dừng chiếu; bước 11 bị che trong ảnh **(hỏi)**. Có thư mục "Hướng dẫn" với bài tập mẫu ("Hát Lên Mừng Chúa") để tập. Thay cho mục 10.4 dạng giấy (vẫn làm bản một trang).
- [x] 12.20 (xong cùng 13.2c: nhấn đúp trên xem trước, tự lưu) Sửa chữ ngay trên trang xem trước (M21, bước 6 của hướng dẫn): bấm vào chữ của trang đang chọn để sửa tại chỗ, không mở PowerPoint. Với trang app tự tạo thì sửa thẳng; với bài PowerPoint nhập vào, dùng cách sửa tại chỗ ở 13.2 (nút "Gõ chữ trong app" sẽ bị bỏ, `SlideEditor` giữ lại làm lõi ghi file).
- [ ] 12.19 Chú thích khi rê chuột cho mọi nút biểu tượng, viết đủ ý một câu (M02 đến M05, M10, M16, M17). Hàng nút trên khung xem trước làm trước ở 13.1.

**Nghiệm thu:** soạn trọn một lễ Chúa nhật và một buổi Chầu bằng cấu trúc có sẵn, không mở PowerPoint, người chưa quen làm xong theo hướng dẫn nhanh; chiếu một video 1 phút ra 3 màn không giật.

## Giai đoạn 13: Chỉnh sửa theo phản hồi khi dùng thử (sau bước 8.5)
Nguồn: yêu cầu của chủ dự án ngày 14/12/2026 khi dùng bản bước 8.5. Chủ dự án đã yêu cầu đổi hàng nút và bỏ nút "Gõ chữ" nên coi là đã duyệt thay đổi so với ảnh `layout/01` và `02`; làm xong thì chụp lại hai ảnh này để khớp. Mục ghi **(hỏi)** cần chủ dự án trả lời trước khi làm.
Đề xuất thứ tự: 13.3 trước (lỗi chặn công việc), rồi 13.1, 13.2, 13.4, 13.5, 13.6 (13.5 và 13.6 cần chủ dự án gửi dữ liệu).

- [ ] 13.1 Hàng nút trên khung xem trước làm thành biểu tượng (hiện là 9 nút chữ trong `ShowView.axaml`, dòng "Xem trước và điều khiển").
  - Mỗi nút chỉ còn biểu tượng nét (dùng `Icons.cs` và `IconLabel`), rê chuột hoặc giữ ngón tay thì hiện chú thích một câu đủ ý (gộp với 12.19); đặt tên truy cập cho từng nút để trình đọc màn hình đọc được.
  - **Thứ tự cố định, "Mở file .pptx" luôn đứng đầu tiên** và không bao giờ bị ẩn hay đẩy xuống dòng sau. Các nút gom nhóm, có vạch ngăn mảnh:
    | Nhóm | Nút (theo thứ tự) |
    |---|---|
    | File | 1 Mở file .pptx |
    | Sửa | 2 Sửa trong PowerPoint, 3 Lưu (giữ 3 bản cũ), 4 Khôi phục bản cũ, 5 Đánh dấu / bỏ ĐK |
    | Chiếu | 6 Bật / tắt màn chiếu, 7 Chữ chạy, 8 Mở lại lễ đang chiếu dở |
  - Nút "Gõ chữ trong app" bỏ khỏi hàng (thay bằng 13.2). Chưa có biểu tượng cho: màn hình (bật/tắt màn chiếu), chữ chạy, mở lại lễ dở; cần vẽ thêm cùng kiểu nét mảnh bo tròn.
  - Nút nào có trạng thái (Bật/tắt màn chiếu, Đánh dấu ĐK) đổi màu hoặc có chấm nhỏ để biết đang bật; không chỉ dựa vào màu (theo 1.7). Vùng bấm tối thiểu 40×40 điểm để dùng được trên màn cảm ứng.
  - Nút đang bị khoá (chưa có file, chưa cài PowerPoint) mờ đi và chú thích nói rõ vì sao.
  - Phần chữ trong một số nút cũ ("Lưu (giữ 3 bản cũ)") chuyển vào chú thích; thông báo sau khi bấm (toast) vẫn giữ nguyên.

- [ ] 13.2 Sửa chữ trực tiếp trên màn xem trước, tự động lưu (thay nút "Gõ chữ trong app" và hộp `SlideEditDialog`).
  - Nhấn đúp chuột trái vào chữ trên khung xem trước (cũng chạy với chạm đúp trên cảm ứng) thì hộp chữ hiện ngay tại chỗ đó, đúng vị trí và cỡ tương đối của chữ trong slide. Gõ sửa; Esc để huỷ thay đổi dòng đang sửa; Enter xuống dòng; bấm ra ngoài hoặc Ctrl+Enter để xong.
  - **Tự lưu**: lưu sau khi ngừng gõ khoảng 1 giây và khi rời ô; không có nút Lưu riêng. Cạnh khung có dòng nhỏ "Đã lưu lúc …" hoặc "Đang lưu…" hoặc "Chưa lưu được: lý do".
  - Cách tìm chữ dưới điểm bấm: đọc vị trí và kích thước từng hộp chữ trong XML của slide (`a:off`, `a:ext`; hộp không ghi vị trí thì lấy từ bố cục và bản mẫu), đổi sang toạ độ ảnh xem trước. Bấm vào chỗ không có chữ thì không làm gì. Không xác định được vị trí (hình xoay, nhóm hình lồng, chữ trong bảng) thì hiện khung sửa phủ cả slide liệt kê từng đoạn chữ, vẫn sửa được.
  - Sao lưu: **mỗi phiên sửa chỉ sao lưu một lần ở lần lưu đầu tiên**, không sao lưu mỗi lần tự lưu (nếu không 3 bản cũ sẽ bị đẩy hết trong vài phút, mất bản trước khi sửa).
  - Giữ định dạng: `SlideEditor.Write` hiện gom cả đoạn về kiểu của chữ đầu tiên, nên đoạn có chữ vàng ĐK hoặc đậm một phần sẽ mất kiểu. Sửa lại để chỉ đổi phần chữ thật sự khác, giữ nguyên các đoạn kiểu khác nhau trong cùng một đoạn.
  - Khi sửa: đang ở EDIT, màn chiếu vẫn đứng hình; chỉ khi bấm GO mới thay bản mới (2.6). Sau khi lưu, ảnh xem trước của riêng slide đó tạo lại ở nền; trong lúc chờ vẫn hiện chữ vừa gõ phủ lên ảnh cũ.
  - File đang mở trong PowerPoint: không ghi XML đè file (PowerPoint sẽ ghi đè lại bản mới của mình). Hoặc ghi qua PowerPoint (COM) vào đúng bản đang mở, hoặc báo "Hãy lưu và đóng file trong PowerPoint trước". Đề xuất cách thứ nhất; phụ thuộc cách làm ở 13.3.
  - Thử: sửa dấu tiếng Việt (gõ Telex, VNI), bài có font cũ `.Vn*`/`VNI-*` (hiện `SlideEditor` đánh dấu `OldFont`; hỏi trước khi đổi sang Unicode), slide nhiều hộp chữ, sửa giữa lúc đang GO.
  - Sau khi làm xong: xoá nút và `Views/SlideEditDialog.cs`, bỏ dòng tương ứng trong hướng dẫn nhanh 12.18 bước 6 (giữ nội dung "Sửa chữ ngay trên trang"). Mục 12.20 làm chung với mục này.

- [ ] 13.3 Lỗi: sửa trong PowerPoint không lưu được vì "file đang được dùng".
  - **Việc đầu tiên: tìm đúng nguyên nhân, không đoán.** Chủ dự án gửi: dòng chữ chính xác PowerPoint hoặc app báo lúc không lưu được (chụp màn hình), file nằm ở đâu (ổ C, USB, OneDrive, thư mục mạng), bấm nút nào thì lỗi (Ctrl+S trong PowerPoint, nút Lưu của app, hay GO), và file nhật ký mới nhất ở `%AppData%\TrinhChieu\logs\`.
  - Thêm công cụ chẩn đoán: khi lưu lỗi, app hỏi Windows (Restart Manager) xem **tiến trình nào đang giữ file** và ghi tên vào nhật ký, hiện cho người dùng (ví dụ "SMass.exe" hay "POWERPNT.EXE" hay "OneDrive.exe" hay phần mềm diệt virus).
  - Nơi app có thể giữ file ở thời điểm này (cần đối chiếu với kết quả chẩn đoán): các lần đọc nền (băm nội dung, đọc lời, kiểm font, kiểm chữ nhỏ) đều đã mở với `FileShare.ReadWrite | Delete`; riêng `ZipFile.OpenRead` ở gói lễ và sao lưu dùng chia sẻ mặc định (chỉ đọc), có thể chặn PowerPoint lưu trong lúc đang chạy; `File.ReadAllBytesAsync` khi đăng thư viện chung cũng vậy. Ngoài ra: PowerPoint khởi tạo riêng cho xuất ảnh (`ExportSlidesAsync`) và bản mở để sửa (`EditWindows`) có thể là hai tiến trình khác nhau; file mở ở Chế độ xem được bảo vệ hoặc chỉ đọc; thư mục đồng bộ OneDrive/Dropbox.
  - **Cách sửa đề xuất, tránh hẳn kiểu lỗi này: sửa trên bản làm việc.** Bấm "Sửa trong PowerPoint": app chép file gốc sang `%AppData%\TrinhChieu\work\<mã>\<tên file>.pptx` (cùng tên file) và mở **bản chép** trong PowerPoint, nên PowerPoint không bao giờ giữ file gốc. Lưu (nút Lưu, GO, hoặc đóng PowerPoint): app bảo PowerPoint lưu bản chép, sao lưu file gốc (giữ 3 bản), rồi chép bản chép đè file gốc. Nếu file gốc đã bị đổi từ nơi khác trong lúc sửa (so dấu vân tay lúc mở) thì hỏi: giữ bản của app, giữ bản kia, hay lưu thành file mới. Kết quả cuối vẫn là "lưu đè file gốc, giữ 3 bản cũ" như đã chốt ở mục 1. **(hỏi)** chủ dự án đồng ý cách này không; điểm khác duy nhất: thanh tiêu đề PowerPoint hiện đường dẫn tạm.
  - Dù chọn cách nào: bấm Lưu mà không được thì báo rõ lý do bằng tiếng Việt kèm việc cần làm, không báo chung chung; nếu PowerPoint đang có hộp thoại mở (Lưu thành, báo lỗi) thì nói đúng như vậy.
  - Dọn bản làm việc khi đóng file hoặc thoát app; app mở lại mà còn bản làm việc chưa chép về thì hỏi khôi phục.
  - Thử: sửa trong PowerPoint rồi bấm Lưu; rồi GO; rồi đóng PowerPoint; file trên USB; file trong OneDrive; hai lần sửa liên tiếp; sửa lúc đang livestream; PowerPoint bị tắt đột ngột (không mất file gốc, bản làm việc còn).

- [ ] 13.4 Điện thoại điều khiển (remote) phong phú hơn (mở rộng 6.2; ảnh `layout/07`; hiện chỉ có Tới, Lui, Màn đen và số slide).
  Đề xuất chia ba mức. Chủ dự án chọn mục nào đưa vào bản đầu; mục ghi **(hỏi)** cần trả lời.
  - **Mức 1, cần thiết cho người điều khiển đứng xa máy:**
    - Màn Trắng và Hình giáo xứ (cùng ba trạng thái như cột phải trên máy); bấm lại để về slide.
    - Về điệp khúc (phím D).
    - Bài trước / bài sau (nhảy cả bài, không phải từng slide).
    - Hiện chữ của slide đang chiếu và slide kế tiếp (chữ to dễ đọc; ảnh thu nhỏ là tuỳ chọn vì nặng qua Wi-Fi), kèm tên bài, số slide, tên phần lễ.
    - Hiện trạng thái: đang GO hay EDIT, màn đen/trắng, tivi nào đang bật, đồng hồ.
    - Chống bấm nhầm: khoá nút bằng giữ 1 giây hoặc gạt, và tuỳ chọn dùng phím tăng/giảm âm lượng điện thoại làm Tới/Lui. Giữ màn hình điện thoại sáng khi đang dùng. Rung nhẹ khi lệnh đã nhận.
  - **Mức 2, tiện cho lễ dài:**
    - Danh sách thứ tự lễ: chọn một bài để nhảy tới (có hỏi lại, vì lỡ chạm là đổi màn chiếu).
    - Đến slide số (bàn phím số).
    - Bật/tắt chữ chạy trên tivi và trên livestream; soạn nhanh dòng chữ chạy ngắn.
    - Bật/tắt từng tivi (có xác nhận).
    - Ghi chú của lễ cho người điều khiển (không hiện trên màn chiếu), ví dụ "sau bài này đọc thông báo".
    - Chọn ngôn ngữ chữ lớn/nhỏ, giao diện sáng/tối của trang điện thoại.
  - **Mức 3, cần cẩn thận, mặc định tắt:**
    - Bắt đầu/dừng livestream và chuyển cảnh OBS (8.3): phải hỏi lại hai lần, có thể đặt PIN riêng.
    - Chuyển EDIT/GO: đề xuất **không** cho điều khiển từ điện thoại; ai đó chạm nhầm có thể đưa nội dung đang sửa lên màn chiếu.
    - Kết thúc chiếu (Esc): hỏi xác nhận như 2.8.
    - Có chế độ "Chỉ xem" (không điều khiển được) cho người phụ trách livestream hoặc phụ trách ca đoàn.
  - Bảo mật và ổn định: giữ mã phiên trong QR (6.1); thêm danh sách điện thoại đang nối (tên máy, giờ nối), cho ngắt riêng từng máy; mỗi điện thoại có quyền "Điều khiển" hoặc "Chỉ xem"; lệnh có số thứ tự để lệnh trễ do Wi-Fi yếu không làm chạy lùi hoặc chạy nhiều lần. Hiện tại trang cập nhật mỗi 1,5 giây bằng cách hỏi liên tục; đổi sang kết nối đẩy (SSE hoặc WebSocket) để trạng thái hiện gần như tức thì và bớt tải mạng.
  - **(hỏi)** Ai dùng điện thoại: một người chiếu hay nhiều người (ví dụ MC hạ nhạc)? Có cần điện thoại thứ hai chỉ để xem, không điều khiển không? Ghi chú ở mức 2 để làm gì?
  - Nghiệm thu: thử trên iPhone và Android, không Internet, đứng cách máy chủ 15 m, rớt Wi-Fi 10 giây rồi nối lại không chạy nhầm lệnh.

- [ ] 13.5 Bộ font tiếng Việt của app.
  - Trả lời câu hỏi "có cần đưa font không": **có, nên đưa**, nhưng chỉ những font được phép phân phối lại (giấy phép OFL hoặc tương đương). Font có sẵn của Windows (Times New Roman, Arial, Calibri...) và font mua bản quyền thì app **không được** đóng gói; chỉ có thể kiểm tra máy đã có chưa.
  - Chủ dự án cho biết: (a) các font đang dùng trong bài PowerPoint ở nhà thờ (dùng nút "Kiểm tra font" ở màn Thư viện, 3.4, quét cả thư viện rồi gửi danh sách), (b) font muốn dùng cho slide app tự tạo (lời dán 3.8, Kinh, đếm ngược 12.8, màn hình chính 12.9), (c) giấy phép của từng font (đính kèm file giấy phép hoặc trang tải).
  - Công việc: chọn khoảng 6 đến 10 font có đủ dấu tiếng Việt, gồm chữ không chân dùng cho tivi, chữ có chân dùng cho Kinh, chữ viết tay nhẹ cho tựa; mặc định Be Vietnam Pro như đã ghi ở 12.12. Đặt trong `Assets/Fonts/` kèm giấy phép và danh sách nguồn (`NOTICE`). Giao diện app và ảnh xem trước dùng font đóng gói, không phụ thuộc máy.
  - Cài font cho PowerPoint: PowerPoint chỉ thấy font đã cài vào Windows. Thêm nút "Cài bộ font của SMass" cài **riêng cho người dùng hiện tại** (không cần quyền quản trị), kèm "Gỡ"; Kiểm tra trước lễ (5.8) báo máy chưa cài. Bài .pptx do app tạo ra cũng nhúng thông tin font và danh sách font cần có trong gói lễ (4.7).
  - Font cũ VNI/TCVN3 (`.VnTime`, `VNI-Times`...) **không đóng gói** (không phải Unicode). Chỉ chuyển mã khi tìm kiếm (3.5) và tuỳ chọn tạo bản Unicode (12.17).
  - Thử: dấu chồng (ữ, ệ, ằ, ỗ) hiện đúng, không lệch dòng; cỡ chữ tự vừa khung (3.10) vẫn đúng với font mới; mở file trên máy chưa cài font thì có cảnh báo, không im lặng đổi font.

- [ ] 13.6 Lịch phụng vụ trong app (làm đầy đủ hơn 3.7, gộp 12.10).
  Tiến độ: 13.6a (lõi tính ngày) xong; 13.6b (màn lịch tháng, tên ngày, màu, bậc lễ) xong, chờ chạy thử trên Windows; 13.6c (nút "Soạn lễ cho ngày này"), 13.6d (chấm màu thanh trên), 13.6e (nhập lễ riêng của giáo xứ) xong; 13.6f (bài đọc nhập tay) và 13.6g (tự điền Đáp ca, Alleluia vào lễ) xong; 13.6h (lớp nguồn IReadingSource và bảng readings, chưa có nguồn nào đăng ký) xong; 13.6i (nhập hàng loạt từ file .txt) xong; còn 13.6j (tự tải nền, chỉ bật khi nguồn được xác nhận) và nhập từ file .pptx.
  Hiện đã có (`LiturgyCalendar`): tính offline mùa phụng vụ, tên Chúa nhật, màu theme gợi ý, mùa của Chúa nhật tới.
  - Màn "Lịch phụng vụ" (mục trong thanh bên, hoặc mở từ ô "Chọn ngày lễ" ở 12.10): lịch tháng, bấm ngày thì hiện **tên ngày phụng vụ** (Chúa nhật hay ngày thường, tuần mấy, mùa), **màu áo lễ** (xanh, tím, trắng, đỏ, hồng), **bậc lễ** (lễ trọng, lễ kính, lễ nhớ, lễ nhớ tuỳ ý), thánh nhớ trong ngày.
  - Đi cùng từng ngày: tham chiếu **bài đọc** (đoạn Kinh Thánh, Đáp ca, Alleluia) và nút "Soạn lễ cho ngày này" (tạo lễ mới với mùa và cấu trúc đúng, điền sẵn Đáp ca và Alleluia nếu có chữ); gợi ý bài hát đã hát vào cùng ngày năm trước (bảng ngày hát, 3.1).
  - Màu của ngày đổi theme nhắc "Tự đổi theo lịch phụng vụ" (1.6) và hiện chấm màu trên thanh trên.
  - Lễ cố định và lễ di động được tính trong app (Phục Sinh, Tro, Lễ Lá, Thăng Thiên, Hiện Xuống, Mình Máu Thánh, Chúa Kitô Vua...). Phần lễ Việt Nam (ví dụ lễ riêng của Hội Thánh Việt Nam) và lễ kính bổn mạng giáo xứ phải **do chủ dự án duyệt** theo lịch phụng vụ chính thức của Hội đồng Giám mục Việt Nam; thêm ô "Lễ riêng của giáo xứ" tự nhập (tên, ngày, bậc, màu).
  - **Tự động nạp nội dung bài đọc** (chủ dự án yêu cầu, vì app phi lợi nhuận). Mỗi ngày có: Bài đọc 1, Đáp ca (kèm câu đáp), Bài đọc 2 (Chúa nhật và lễ trọng), Alleluia (câu xướng), Tin Mừng. Cách làm:
    - Nguồn nạp là **một lớp riêng, thay được** (`IReadingSource`), để đổi nguồn mà không sửa phần còn lại. Mỗi nguồn khai báo địa chỉ, định dạng và điều kiện sử dụng.
    - Khi có mạng, app tự tải bài đọc của khoảng 30 ngày tới (và các ngày đã soạn lễ) ở nền, lưu vào `library.db` (bảng `readings`: ngày, phần, tham chiếu, chữ, nguồn, giờ tải). Từ đó dùng **offline**; mất mạng giữa lễ không ảnh hưởng. Không tải trong giờ lễ (cùng quy tắc như cập nhật ở 10.2); có nút \"Tải ngay\" và \"Tải cả tháng/cả năm\".
    - Chữ tải về tự chia slide theo 3.8 (Đáp ca và Alleluia lặp ĐK, Bài đọc dùng mẫu Kinh đọc), và điền sẵn vào các phần tương ứng khi bấm \"Soạn lễ cho ngày này\". Người dùng vẫn sửa được chữ (13.2); bài đã sửa tay **không bị tải đè**.
    - Mỗi bài đọc ghi nguồn; có dòng ghi nguồn nhỏ trên màn Giới thiệu (và tuỳ chọn ở slide cuối). Tải lỗi hoặc nguồn đổi định dạng thì báo ngắn, ghi nhật ký, giữ bản cũ, ngày đó chuyển sang ô nhập tay.
    - Không tải nhiều hơn mức cần (một lần mỗi ngày, có giãn cách, đúng tên ứng dụng khi gửi yêu cầu), để không gây tải cho máy chủ của nguồn.
    - Nhập tay từ file: nhập file chữ hoặc .pptx bài đọc một lần cả năm, cho giáo xứ không có mạng ở nhà thờ.
  - **(hỏi) Chọn nguồn và xác nhận được phép dùng.** Phi lợi nhuận giúp nhiều nguồn dễ cho phép hơn, nhưng bản dịch Lectionary tiếng Việt vẫn có chủ sở hữu, nên cần xác nhận với chủ nguồn (hoặc xem điều khoản của họ) rằng được lấy tự động và dùng trong app. Chủ dự án cho biết: (a) nguồn đang dùng hằng ngày để lấy bài đọc, (b) bản dịch nào giáo xứ dùng (bản Nhóm Phiên dịch các Giờ Kinh Phụng vụ, bản Kinh Thánh nào), (c) có liên hệ được với nơi giữ bản quyền không (nên xin một email cho phép, lưu trong repo `docs/`). Nếu một nguồn không cho phép lấy tự động thì giữ cách cũ cho nguồn đó: chỉ tham chiếu và nhập tay.
  - Thứ tự làm: (1) tham chiếu bài đọc và ô nhập tay; (2) lớp nguồn và bảng `readings`; (3) tự tải nền; (4) nhập hàng loạt từ file. Phần (3) chỉ bật khi nguồn đã được xác nhận.
  - Lịch tính tới năm: kiểm bằng bảng đối chiếu (Phục Sinh 2027 = 28/3 đã có trong phép thử); thêm phép thử nhiều năm (2026 đến 2040) và các năm Chúa nhật trùng lễ trọng; chủ dự án đối chiếu với lịch giấy của giáo phận ít nhất một năm.
  - Mọi thứ chạy offline; ngày giờ lấy từ đồng hồ máy, có ô sửa ngày thủ công nếu đồng hồ máy sai.
  - Nghiệm thu: chọn một Chúa nhật, một lễ trọng, một ngày thường, một lễ nhớ; so với lịch của giáo phận, đúng tên, màu, bậc lễ; "Soạn lễ cho ngày này" tạo đúng cấu trúc.

- [ ] 13.7 Sửa lỗi theo phản hồi 15/12/2026 (bản `sua-loi`).
  - Xem trước: chọn slide nào thì con trỏ nhấp nháy sẵn trong chữ slide đó, **cả khi đang GO**. Ở GO, ô sửa chỉ chờ: mũi tên, Space, Enter, B, W, N, P, D, E, dấu chấm, dấu phẩy, số và Esc vẫn là phím chiếu; gõ chữ khác (hoặc bấm chuột vào chữ, hoặc dán) thì nút EDIT bật, màn chiếu đứng hình ở slide đang chiếu. Tập dượt thì không tự mở ô sửa.
  - File .ppt, .pps cũ và .ppsx: tự chuyển một lần sang .pptx cùng tên cạnh file gốc (file gốc giữ nguyên; cạnh file không ghi được thì vào `%AppData%\TrinhChieu\converted`) để sửa chữ được. Cần PowerPoint để chuyển.
  - Màu nút lớn: giao diện tối: EDIT tối khi tắt, trắng khi bật; GO xanh lá khi tắt, đỏ khi bật. Giao diện sáng: EDIT trắng khi tắt, xanh đậm tối khi bật; GO xanh lá khi tắt, đỏ khi bật.
  - Bộ lễ (mẫu lễ) ở Thư viện: mỗi ô có số thứ tự đầu dòng, tự đổi khi kéo thả, đổi vị trí hay xoá. Kéo ô mới ("Kéo ô mới vào vị trí") thả lên ô nào thì chèn trước ô đó, thả ở vạch cuối thì thêm cuối. "Lưu thành bộ lễ" lưu thứ tự các phần; lần sau chỉ chọn bộ lễ là lên thứ tự lễ (cả ở nút "Bộ lễ ▾" trên cột Thứ tự lễ của màn chiếu, bài đã chọn giữ ở ô cùng tên).
  - Xem trước trong Thư viện: hiện từng slide (ảnh và chữ), sửa chữ trực tiếp, tự lưu sau 1 giây, sao lưu một lần trước khi sửa.
  - Nút "+ Vào lễ": hiện danh sách các phần của thứ tự lễ (có số, ô trống, ô gợi ý ★) để chọn cho bài vào phần nào.
  - Chưa làm (để Giai đoạn 3): kéo bài sang khung bên phải rồi "Ghép thành một lần chiếu".

**Nghiệm thu Giai đoạn 13:** (1) sửa một lỗi chính tả bằng nhấn đúp trên xem trước, thấy đã lưu mà không mở PowerPoint, rồi GO ra tivi; (2) sửa trong PowerPoint, bấm Lưu và GO, file gốc đổi, còn đủ 3 bản cũ, không báo "file đang được dùng"; (3) hàng nút biểu tượng: Mở file .pptx ở đầu, rê chuột nào cũng ra chú thích đủ ý, không nút nào tràn ở màn 1366×768; (4) điện thoại điều khiển được các mục đã chọn ở 13.4; (5) bộ font hiện đúng dấu trên máy nhà thờ; (6) lịch phụng vụ đúng với lịch giáo phận.

## 4. Câu lệnh mở đầu cho Claude Code
> Đọc `trinh chieu.md` và các ảnh trong `layout/`. Chỉ làm Giai đoạn 0. Giải thích bằng tiếng Việt cho người không biết code, xong thì dừng và chờ tôi duyệt.

## Giai đoạn 14: Thêm ngôn ngữ tiếng Anh (làm từng phần, xong phần nào giao zip phần đó)
Nguồn: yêu cầu của chủ dự án ngày 15/12/2026. Nút đổi ngôn ngữ nằm bên trái nút ⋯ trên thanh trên. Chữ tiếng Việt trong code là khoá gốc, bản dịch nằm ở `Services/Loc.En.*.cs` (mỗi phần một file); chữ chưa dịch thì giữ tiếng Việt. Không dịch nội dung phụng vụ (lời bài hát, bài đọc, kinh).
- [x] 14.1 Bộ máy đa ngôn ngữ (`Loc.cs`, lưu `Lang` trong settings.json), nút VI/EN trên thanh trên màn chiếu, dịch thanh trên, menu ⋯ và thông báo của cửa sổ chính
- [x] 14.2 Màn chiếu: thứ tự lễ, bộ lễ, dải trang, xem trước, nút GO/EDIT, đếm ngược, đồng hồ
- [x] 14.3 Màn Thư viện: đầu trang (thêm nút VI/EN cạnh Menu), danh sách, tìm kiếm, soạn lễ, menu Công cụ
- [x] 14.4 Màn Cài đặt và màn Dán lời (`Loc.En.Settings.cs`: 4 thẻ Cài đặt, mẫu và xem trước, sao lưu/khôi phục USB; chữ do dịch vụ trả về như kiểm tra bản mới, mô tả gói sao lưu, lỗi... để 14.7)
- [x] 14.5 Hộp thoại nhóm 1: Kiểm tra trước lễ, Hướng dẫn nhanh, Lịch phụng vụ (cùng Lễ riêng của giáo xứ), Thoát, PIN, Khôi phục chỗ sửa dở (`Loc.En.Dialogs.cs`)
- [x] 14.6 Hộp thoại nhóm 2, làm từng phần:
  - [x] 14.6a Phát trực tiếp: hộp OBS, Phát bằng app, Máy quay và micro, Đo lệch tiếng/hình, Hướng dẫn YouTube + Facebook (`Loc.En.Live.cs`)
  - [x] 14.6b Điện thoại (QR), Đồng bộ thư viện chung, Đăng lên thư viện (`Loc.En.Sync.cs`)
  - [x] 14.6c Sách hát, Thư viện Kinh, Giao diện chiếu (làm từng phần, giao zip từng phần):
    - [x] 14.6c1 Sách hát: hộp Sách hát, hộp Bài mới, hộp Xem trước bài trên thẻ bài (`Loc.En.SongBook.cs`; thông điệp từ SongBookStore, SongExport, DeckConvert để 14.7)
    - [x] 14.6c2 Thư viện Kinh: hộp Thư viện Kinh và hộp Soạn chữ cho một phần lễ (`Loc.En.Prayer.cs`; tên sách mặc định "Kinh chung" được dịch khi hiện)
    - [x] 14.6c3 Giao diện chiếu: mẫu màu, màu, font, căn lề, ảnh nền (`Loc.En.SlideStyle.cs`; lời mẫu trong ô xem trước giữ tiếng Việt)
- [x] 14.7 Thông báo và thông điệp từ các dịch vụ (Services): lỗi, kiểm tra, sao lưu, cập nhật (làm từng phần, giao zip từng phần; thông điệp bọc `Loc.T/TF` ngay trong dịch vụ, bảng dịch ở `Loc.En.Services.cs`; tự kiểm tra `SmokeChecks` luôn ép Tiếng Việt):
  - [x] 14.7a Kiểm tra bản mới (UpdateCheck), sao lưu/khôi phục thư viện (LibraryBackup, BackupService), gói lễ (ServicePackage), ảnh QR (DonateQr), bản làm việc PowerPoint (WorkCopy), tiến trình giữ file (FileLockInfo), PIN
  - [x] 14.7b Cơ sở dữ liệu thư viện (LibraryDb), SongBookStore, DeckConvert, DeckPick, LibrarySync (+Upload), đo lệch tiếng/hình (LiveSync); SongExport chỉ có tên file "Không tên" nên giữ nguyên
  - [x] 14.7c Phát trực tiếp: tên thiết bị, địa chỉ và khoá luồng, lỗi phát (LiveSetup, LiveStream), trạng thái bộ phát (LiveStreamer), lời nhắc máy yếu (LiveLoad), bố cục (LiveLayout), tự nối lại (LiveRecover), OBS (ObsClient, ObsPreCheck), FFmpeg, ghi dự phòng; RemoteServer (chữ hiện trên trình duyệt điện thoại) giữ tiếng Việt
  - [x] 14.7d Còn lại (làm xong ở 14.7d-1…4b, xem README): OrderStore, PowerPointService, VideoSlide, SlideStyle, Suggester, ReadingFill, ReadingStore, LyricSplitter, ThemeService, SlideTextCheck, các file nhỏ khác (rà lại bằng lệnh tìm chữ có dấu trong Services)
  - Giữ nguyên tiếng Việt có chủ ý: nội dung file báo lỗi gửi cho người làm app (BugReport), tên lễ/tên file lưu vào dữ liệu ("Lễ từ gói", "bản sửa SMass"), chữ ghi nhật ký (Logger), chữ trong tự kiểm tra; Lịch phụng vụ và Bài đọc để 14.8
- [ ] 14.8 (đã xong phần chữ: 14.7d-2/3, 14.8a, 14.8b, 14.9a-e và rà soát cuối 14.10; chỉ còn chụp lại ảnh `layout` bản English, cần chạy app trên Windows) Tên ngày phụng vụ, thứ ngày tháng, màu áo lễ (cả trong Lịch phụng vụ: tháng/năm, CN T2.., bậc lễ, ghi chú, tên mùa); hộp Bài đọc (`ReadingsDialog`, `ReadingImportDialog`, `ReadingFetcher`) chưa thuộc mục nào nên làm ở đây; hướng dẫn một trang; rà soát toàn bộ và cập nhật ảnh `layout`
- [x] 14.10 Rà soát cuối toàn bộ chữ: quét mọi `Loc.T/TF` trong `.cs` và mọi chữ trong XAML đối chiếu với bảng `Loc.En.*.cs`, không còn khoá nào thiếu bản dịch
