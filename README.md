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
- 2.8 (phần phần mềm) bấm Esc khi đang GO thì hiện hộp "Kết thúc chiếu?" thay vì tắt ngay (khác PowerPoint, cần chủ dự án đồng ý, kế hoạch mục 2.8). Nút "Chiếu tiếp" được chọn sẵn; Esc lần nữa hoặc Enter là chiếu tiếp, nên lỡ tay bấm đúp Esc cũng không tắt. Bấm "Kết thúc chiếu" thì màn chiếu về hình giáo xứ, giữ nguyên vị trí slide; phím Tới/Lui đầu tiên hoặc bấm slide sẽ chiếu lại. Ở EDIT Esc không làm gì. Màn xuất thật làm ở Giai đoạn 5. Phần đối chiếu từng phím với PowerPoint ở nhà thờ: dùng bảng tick `docs/doi-chieu-phim-2.8.md`, điền xong gửi lại để chỉnh.
- 2.9 slide kế tiếp và số slide: dưới ô "đang chiếu" có dòng "Slide 3/6 · tên bài" (đứng yên cùng hình khi EDIT). Ô kế tiếp ghi "Kế tiếp · slide 4/6". Ở slide cuối bài thì hiện "Hết bài · Bài sau: tên bài" kèm ảnh slide đầu của bài sau nếu bài đó đã gắn file; cuối lễ ghi "Hết lễ".
- 2.10a điệp khúc (ĐK): khi nạp file, app đọc chữ ở vài dòng đầu mỗi slide; bắt đầu bằng "ĐK", "Đ.K", "ĐK:" hoặc "Điệp khúc" (không phân biệt hoa thường) thì tự coi là điệp khúc. Slide ĐK có nhãn "ĐK" trên ô nhỏ và ghi "· ĐK" ở dòng xem trước và dòng số slide. Nút "Đánh dấu / bỏ ĐK" sửa tay slide đang chọn; lựa chọn tay luôn thắng tự nhận và được nhớ (file `%AppData%\TrinhChieu\refrain.json`, theo đường dẫn file và SlideID nên chèn, xóa, kéo slide vẫn đúng). Phím D (và nút "Về điệp khúc") đưa về slide ĐK gần nhất đứng trước slide đang chọn; đang đứng ở ĐK thì chỉ báo, chưa có ĐK phía trước thì hướng dẫn đánh dấu. D không trùng phím nào trong bảng phím PowerPoint của kế hoạch; đối chiếu với bản ở nhà thờ làm ở 2.8. Đổi phím: xem 2.10b.
- 2.10b đổi phím về điệp khúc: Cài đặt > Giao diện > "Phím về điệp khúc", chọn một phím chữ A–Z, nhớ trong `settings.json` (`RefrainKey`), nhãn nút "Về điệp khúc (D)" đổi theo. Danh sách chỉ hiện phím chưa dùng nên không thể chọn trùng: loại các phím của app (N P B W E) và các phím slideshow riêng của PowerPoint (A S H T O M). Các phím điều hướng, số, dấu chấm, dấu phẩy, Esc vốn không phải chữ nên không nằm trong danh sách. Sửa tay `settings.json` thành phím trùng hoặc không hợp lệ thì app dùng lại phím D. Lưu ý: ô chọn phím nằm cuối tab Giao diện, ảnh layout 04 chưa có ô này, cần chủ dự án đồng ý vị trí (kế hoạch mục 0).

## Giai đoạn 3 (đang làm từng bước nhỏ)
- 3.1 cơ sở dữ liệu thư viện bằng SQLite: file `%AppData%\TrinhChieu\library.db` (tự tạo lần chạy đầu). Gồm bài (tên, tên không dấu để tìm, ⭐), file pptx của bài (đường dẫn không trùng, không phân biệt hoa thường), nhiều mùa, nhiều phần lễ, ngày đã hát (ghi hai lần cùng ngày vẫn một dòng). Xoá bài thì file, mùa, phần lễ, ngày hát xoá theo (không xoá file pptx trên đĩa). Mùa và phần lễ chỉ nhận đúng các tên trong danh sách chuẩn (ảnh 03). Có số phiên bản cấu trúc (`user_version`) để các bước sau thêm bảng mà không mất dữ liệu cũ. Code: `Services/LibraryDb.cs`, `Services/TextUtil.cs`. Cài đặt > Giới thiệu có dòng "Thư viện: n bài" và nút "Kiểm tra cơ sở dữ liệu": chạy thử trên file tạm, hiện từng dòng Đạt/LỖI, không đụng thư viện thật. Màn Thư viện vẫn dùng dữ liệu mẫu cho tới 3.2 và 3.6. Lưu ý: bước này thêm gói NuGet `Microsoft.Data.Sqlite`, lần build đầu cần có mạng.

- 3.2 nhập file và thư mục vào thư viện (màn Thư viện, nút "Nhập file / thư mục"): chọn nhiều file .ppt/.pptx, hoặc chọn thư mục (nhập cả thư mục con), hoặc kéo thả file/thư mục vào cửa sổ Thư viện (hiện nền mờ "Thả file ... vào đây"). Mỗi file thành một bài, tên bài lấy từ tên file (bỏ đuôi, "_" thành khoảng trắng). Bỏ qua file ẩn, file hệ thống, file tạm của PowerPoint (tên bắt đầu bằng "~$"). File đã có trong thư viện (cùng đường dẫn) thì bỏ qua và báo số lượng; file lỗi báo số lượng và ghi nhật ký, không làm hỏng các file khác. Nhập chạy nền một giao dịch nên cả thư viện vài nghìn file không đứng app. Xong hiện bản tóm tắt (số bài mới, bỏ qua, lỗi, 8 tên đầu). Chưa gợi ý mùa/phần lễ (3.3), chưa báo trùng nội dung hoặc thiếu font (3.4), danh sách bài thật hiện ở 3.6. Nút "Kiểm tra cơ sở dữ liệu" (Cài đặt > Giới thiệu) có thêm phần thử nhập thư mục trên thư mục tạm. Code: `Services/ImportScanner.cs`, `LibraryDb.ImportFiles`.

- 3.3 gợi ý mùa và phần lễ, người dùng xác nhận. Sau mỗi lần nhập (hoặc bấm nút "Gợi ý mùa / phần lễ" ở màn Thư viện) app đọc tên file và tên 3 thư mục cuối của đường dẫn, so khớp không dấu và theo từ nguyên vẹn, rồi gom các bài chưa có mùa lẫn phần lễ thành nhóm có cùng gợi ý. Mỗi nhóm có nút "✓ Áp dụng / Bỏ qua", danh sách vài bài trong nhóm, và các nút chọn Mùa, Phần lễ để sửa tay (chọn xong tự bật Áp dụng; bỏ hết chọn thì tự về Bỏ qua). Bấm "Lưu các nhóm đã chọn" mới ghi vào thư viện (một giao dịch); "Để sau" thì chưa đổi gì. Nhóm "Chưa nhận ra" mặc định Bỏ qua. Ví dụ nhận: thư mục "Mùa Chay" hoặc "Chay" -> Mùa Chay; "Nhập lễ", "Đáp ca", "Alleluia", "Lễ cưới", "An táng", "Chầu", "Kinh đọc", "Thông báo"... Thư mục tên ngắn như "Chay", "Vọng", "Dâng", "Hiệp", "Kết", "Chầu", "Cưới" chỉ nhận khi tên thư mục đúng một chữ đó; tên file phải có cụm đầy đủ. Danh sách từ khoá nằm ở `Services/Suggester.cs`, thêm từ chỉ cần thêm vào bảng. Nút "Kiểm tra cơ sở dữ liệu" có thêm phép thử gợi ý và gán hàng loạt.

- 3.4 báo file trùng và thiếu font. (a) Trùng: mỗi file nhập vào được tính SHA-256 (cột `hash`, cấu trúc cơ sở dữ liệu lên bản 2, bản cũ tự nâng cấp). Cùng đường dẫn thì bỏ qua như ở 3.2; khác đường dẫn nhưng nội dung giống hệt thì vẫn nhập và báo trong bản tóm tắt. Nút "File trùng" ở màn Thư viện tính nốt dấu cho các file nhập từ trước, rồi liệt kê từng nhóm file giống hệt nhau (tên bài, đường dẫn); nút "Bỏ khỏi thư viện" chỉ bỏ khỏi danh sách của app, không xoá file trên máy, bài hết file thì bài cũng mất. (b) Font: đọc thẳng các file XML trong .pptx (slide, bản mẫu, bố cục, chủ đề) lấy tên font latin/ea/cs, trừ font đã nhúng trong file và font ký hiệu của Office (Symbol, Wingdings...), so với danh sách font đã cài trên máy. Sau mỗi lần nhập, bản tóm tắt ghi tên font chưa cài; nút "Kiểm tra font" quét cả thư viện và liệt kê từng font thiếu kèm số file và tên bài dùng nó. File .ppt cũ chưa kiểm tra được (cần PowerPoint; làm cùng 5.8). Code: `Services/FontChecker.cs`, `LibraryDb.FindDuplicateGroups`.

- 3.5 tìm theo tên và lời, gõ không dấu. (a) Đọc lời: app đọc thẳng các file XML trong .pptx (không cần PowerPoint), lấy chữ từng slide và lưu vào `library.db` (bảng `file_text`, cấu trúc bản 3, bản cũ tự nâng cấp). Chạy nền mỗi lần mở màn Thư viện và sau mỗi lần nhập; chỉ đọc file mới hoặc file đã đổi (so dung lượng + giờ sửa), nên sửa bài bằng PowerPoint xong thì lần sau tự cập nhật. File .ppt cũ (nhị phân) chưa đọc được lời nên chỉ tìm theo tên (cần PowerPoint, làm cùng 5.8). (b) Font cũ: chữ dùng font TCVN3 (".VnTime", ".VnArial"...) hoặc VNI (\"VNI-Times\"...) được đổi sang Unicode trước khi lưu, nhận theo tên font của từng đoạn chữ (đoạn không ghi font thì theo font cũ đầu tiên trong slide, rồi theo font chủ đề); chữ đã là Unicode thì không đụng. Bảng chuyển mã ở `Services/LegacyTables.cs`. (c) Ô tìm ở màn Thư viện: gõ có dấu hay không dấu đều được, mọi từ gõ vào đều phải có ở tên hoặc lời, đợi 0,25 giây sau khi ngừng gõ mới tìm. Xếp hạng: tên trùng hẳn, tên bắt đầu bằng, tên chứa cả cụm, tên chứa đủ từ, rồi tới lời chứa cả cụm, lời chứa đủ từ (⭐ cộng điểm). Mỗi kết quả hiện một dòng lời khớp. Ô trống thì hiện lại danh sách mẫu cho tới 3.6. Dòng trạng thái dưới ô tìm báo tiến độ đọc lời và số file .ppt chưa đọc được. Nút \"Kiểm tra cơ sở dữ liệu\" (và chạy thử exe trên GitHub) có thêm phép thử đổi font cũ, đọc lời, tìm không dấu. Code: `Services/LegacyVietnamese.cs`, `Services/DeckText.cs`, `LibraryDb.Search`, `LibraryDb.IndexTexts`.

- 3.6 danh sách bài thật và lọc mùa, phần lễ (màn Thư viện, ảnh 03). Các thẻ bài giờ lấy từ thư viện thật (không còn dữ liệu mẫu): tên bài, dòng lời đầu, phần lễ và mùa, ngày hát gần nhất; khung xem trước nhỏ tạm hiện hai dòng lời đầu (ảnh slide thật làm ở bước sau). Hàng nút mùa (5 mùa) và phần lễ (13 mục, gồm Lễ cưới, An táng, Chầu Thánh Thể, Kinh đọc, Thông báo): bấm để lọc, bấm lại nút đang chọn để bỏ lọc; chọn cả mùa lẫn phần lễ thì bài phải có cả hai; lọc kết hợp được với ô tìm. Mặc định không lọc (mùa tự chọn theo Chúa nhật tới làm ở 3.7). Mỗi lần hiện 60 bài, nút \"Hiện thêm\" ở cuối. Dòng trạng thái ghi số bài, bộ lọc đang dùng, và số bài chưa có mùa hoặc phần lễ nên bị ẩn khi lọc. Thư viện trống thì có hướng dẫn nhập. Nút \"Xem trước\" và \"+ Vào lễ\" trên thẻ vẫn là bản tạm, làm thật ở 4.2.

- Sửa lỗi build (bước 3.6): lớp `KeyBindings` trùng tên với thuộc tính `KeyBindings` có sẵn của Avalonia trong các màn hình nên báo lỗi CS1061. Đã đổi tên lớp thành `RefrainKeys` (`Services/RefrainKeys.cs`), cách dùng giữ nguyên.

- 3.7 lịch phụng vụ offline, tự chọn mùa của Chúa nhật tới. `Services/LiturgyCalendar.cs` (đã có từ trước, tính Phục Sinh, Vọng, Chay, Thường Niên... không cần mạng) thêm `NextSundaySeason`: đổi mùa phụng vụ sang đúng 5 tên mùa của thư viện (Mùa Vọng, Giáng Sinh, Mùa Chay, Phục Sinh, Thường Niên). Mở màn Thư viện thì nút mùa của Chúa nhật tới được chọn sẵn và danh sách đã lọc theo mùa đó; dòng trạng thái ghi rõ tên Chúa nhật (ví dụ "Chúa nhật III Mùa Vọng"). Bấm lại nút mùa đang chọn để bỏ lọc. Thư viện chưa có bài nào gắn mùa đó thì không tự lọc (tránh màn trống). Nút "Kiểm tra cơ sở dữ liệu" có thêm phép thử lịch: Phục Sinh 2027 là 28/3, 13/12/2026 là Chúa nhật III Mùa Vọng, Lễ Chúa chịu phép rửa 10/1/2027, ranh giới các mùa.

- 3.8 dán lời, tự chia slide theo mẫu, xem trước rồi mới lưu .pptx (ảnh 10, cột trái). Màn Thư viện > nút "Dán lời → tạo slide" mở màn "Dán lời và sao lưu" (`Views/PasteView`). Chọn mẫu (Đáp ca, Alleluia, Bài hát, Kinh đọc, Thông báo), gõ tên bài (hoặc để trống: lấy dòng đầu của lời), dán lời, bấm "Xem trước": các slide hiện ở cột phải (có nhãn từng slide). Quy tắc chia: dòng trống là sang slide mới; mẫu có tựa bài thì đoạn đầu là slide tựa; đoạn bắt đầu bằng "ĐK", "Đ.K", "ĐK:" hoặc "Điệp khúc" là điệp khúc (giữ chữ ĐK trong slide nên bước 2.10 tự nhận khi mở file) và với Đáp ca, Alleluia thì được chèn lại sau mỗi câu (ĐK, câu 1, ĐK, câu 2, ĐK); mỗi slide tối đa 4 dòng (Kinh đọc 6, Thông báo 8), đoạn dài hơn tự chia đều. "Tạo slide" luôn bắt xem trước trước: nếu lời, tên hoặc mẫu đã đổi từ lần xem trước thì chỉ hiện lại các slide và phải bấm lần nữa mới lưu. Lưu: hộp chọn nơi lưu, ghi file .pptx 16:9 (nền tối, chữ Arial trắng, điệp khúc vàng nhạt, cỡ chữ tự vừa khung), đè file cũ thì sao lưu trước (giữ 3 bản), rồi thêm bài vào thư viện với phần lễ theo mẫu (lời tự được đọc để tìm). File ghi trực tiếp bằng XML, không cần PowerPoint; ghi ra file tạm rồi đổi tên nên không để lại file dở. Cột phải ảnh 10 (Sao lưu ra USB) làm ở 3.9; cột phải hiện tạm phần xem trước (vị trí này là bổ sung, cần chủ dự án đồng ý, kế hoạch mục 0). Code: `Services/LyricSplitter.cs`, `Services/PptxWriter.cs`, `Views/PasteView.axaml(.cs)`. Đã thử: chia lời 5 mẫu, ghi rồi đọc lại bằng `DeckText`, mở bằng python-pptx và LibreOffice (hiện đúng dấu tiếng Việt, ký tự đặc biệt < > & " ').

- Sửa lỗi mở app (NullReferenceException lúc khởi động): các màn hình tự khai báo `InitializeComponent()` che mất hàm do bộ sinh mã của Avalonia tạo, nên mọi control có tên (SearchBox, Host, LeTitle, Clock...) đều null. Đã thêm `<AvaloniaNameGeneratorBehavior>OnlyProperties</AvaloniaNameGeneratorBehavior>` vào `TrinhChieu.csproj`: control có tên được tra cứu theo tên khi dùng, không phụ thuộc hàm `InitializeComponent`. Không đổi gì khác trong code.

- 3.9 sao lưu thư viện ra USB và khôi phục trên máy khác (màn Dán lời và sao lưu, cột phải, ảnh 10). Bấm "Sao lưu ra USB": app chọn sẵn USB nếu chỉ có một ổ (nhiều ổ thì bấm chọn; ổ cứng ngoài dùng "Chọn thư mục khác…"), rồi ghi MỘT file `SMass-Sao-luu\SMass-sao-luu-ngày-giờ.zip` gồm: `library.db` (bản chép nhất quán bằng `VACUUM INTO`, an toàn dù app đang chạy), `settings.json`, `refrain.json` (điệp khúc đánh dấu tay), thư mục `orders` (thứ tự lễ, có từ bước 4.2) và `manifest.json` (ngày giờ, tên máy, phiên bản, số bài, dấu vân tay SHA-256 từng file). Ghi ra file `.tmp` rồi mới đổi tên, đọc lại kiểm tra ngay; rút USB giữa chừng không để lại gói hỏng. Giữ 10 gói mới nhất trong USB (xoá gói cũ hơn). Báo rõ khi USB đầy, bị khóa ghi hay đã rút. Dòng "Lần sao lưu gần nhất" lấy từ `settings.json` (`LastBackup`, `BackupTo`).
  - Khôi phục ("Khôi phục từ USB"): chọn file .zip; app kiểm tra dấu vân tay từng file, chạy `PRAGMA integrity_check` trên cơ sở dữ liệu trong gói, từ chối gói hỏng, gói bị sửa, gói có tên file lạ (`..`), gói từ bản app mới hơn. Gói tốt thì hiện tóm tắt (ngày, máy, số bài) và cảnh báo, phải bấm "Khôi phục và mở lại app". Bấm xong gói được giải sẵn vào `%AppData%\TrinhChieu\restore-pending`, app tự mở lại; ở ĐẦU `Main` (trước khi mở cơ sở dữ liệu hay đọc cài đặt) dữ liệu hiện tại được dọn sang `before-restore\ngày-giờ` (giữ 3 bản) rồi dữ liệu trong gói vào chỗ. Lỗi giữa chừng thì tự trả dữ liệu cũ về. Thông báo kết quả hiện 14 giây sau khi mở lại. Chạy bằng `dotnet run` không tự mở lại được, app báo đóng và mở lại tay.
  - Chưa làm: kèm file PowerPoint của bài vào gói (gói hiện chỉ lưu đường dẫn nên trên máy khác bài hiện nhưng file chưa có cho tới khi chép file sang); đó là bước 3.9b. Code: `Services/LibraryBackup.cs` (lõi, không phụ thuộc SQLite), `Services/LibraryBackup.Glue.cs` (nối với `LibraryDb.SnapshotTo`, `LibraryDb.CheckFile`), `Views/PasteView.axaml(.cs)`. Nút "Kiểm tra cơ sở dữ liệu" và exe chạy thử trên GitHub có thêm phép thử: sao lưu ra USB giả, khôi phục sang máy giả, so lại bài, mùa, phần lễ, ngày hát, ⭐, cài đặt, thứ tự lễ; gói bị sửa một byte phải bị từ chối. Lõi đã biên dịch và chạy thử 17 phép thử ngoài app (gói tạo/đọc lại, sửa nội dung, tên file độc hại, khôi phục, giữ 10 gói, USB lỗi).

- 3.9b gói sao lưu kèm file PowerPoint. Ô "Kèm file PowerPoint của bài" (chọn sẵn, có ghi số file và dung lượng). Khôi phục: file được chép vào thư mục mới `Tài liệu\SMass\Khoi-phuc-...` (không đè file đang có), thư viện và điệp khúc đánh dấu tay đổi theo đường dẫn mới; máy đã có đúng file ở chỗ cũ thì dùng luôn. USB giữ 3 gói kèm file và 10 gói không kèm. Gói lớn hơn 4 GB cần USB exFAT/NTFS. Ô chọn này chưa có trong ảnh 10, cần chủ dự án đồng ý.

- 3.10 cảnh báo chữ quá nhỏ hoặc tràn khung. Nút "Kiểm tra chữ" ở màn Thư viện liệt kê bài và số slide; bản tóm tắt sau khi nhập cũng nhắc. Ngưỡng 28 pt trên slide 16:9 chuẩn (`SlideTextCheck.MinPt`). Đo bằng ước lượng từ XML (theo bố cục và bản mẫu), không cần PowerPoint; chữ trong nhóm hình chỉ xét cỡ, không xét tràn; .ppt cũ chưa kiểm tra được. Code: `Services/SlideTextCheck.cs`.

- 3.11 mã PIN (4 đến 8 chữ số) cho: mở Cài đặt, bỏ file khỏi thư viện, khôi phục đè thư viện. Không bao giờ hỏi PIN cho việc chiếu. Đặt ở Cài đặt > Giao diện; lúc đặt app hiện một mã đặt lại để dùng khi quên (mất cả mã thì đóng app, xoá `%AppData%\\TrinhChieu\\pin.json`). Sai 5 lần phải đợi 30 giây. Đây là khoá chống bấm nhầm, người dùng được máy vẫn xoá được file PIN. Code: `Services/PinService.cs`, `Views/PinDialog.cs`.

## Giai đoạn 4 (đang làm từng bước nhỏ)
- 4.1 mẫu lễ. Khung SOẠN LỄ ở màn Thư viện có mẫu Chúa nhật, Lễ cưới, An táng và mẫu tự tạo (thêm, bỏ ô rồi "Lưu các ô thành mẫu"). Đổi mẫu vẫn giữ bài đã chọn. Bản đang soạn tự lưu ở `%AppData%\TrinhChieu\orders` (có trong gói sao lưu). Các ô mặc định của Lễ cưới, An táng là đề xuất, cần chủ dự án duyệt. Code: `Services/OrderStore.cs`.

- 4.2 soạn lễ: kéo thẻ bài vào ô (hoặc "+ Vào lễ"), đổi thứ tự bằng ▲▼ hoặc kéo ô này thả lên ô kia, đặt tên rồi "Lưu lễ", mở lại từ danh sách "Lễ đã lưu". Lễ đã lưu nằm trong gói sao lưu; khôi phục kèm file thì đường dẫn trong lễ tự đổi theo. Chưa nối lễ đã soạn sang màn chiếu (đó là bước 4.3).

- 5.9 đồng hồ và thời lượng livestream (chỉ trên màn điều khiển): bấm vào đồng hồ ở thanh trên để bắt đầu đếm, bấm lại để dừng. Đang tập dượt thì không bắt đầu đếm. Tự chạy theo OBS làm ở Giai đoạn 8.

- 5.3 hình giáo xứ: Cài đặt > Màn xuất > "Chọn hình" (png, jpg, bmp; nên 16:9, hình tỉ lệ khác sẽ bị cắt mép cho kín màn). Nút "Hình giáo xứ" và hình chờ giữa hai bài dùng hình này; chưa chọn thì dùng nền màu như cũ. Hình chưa nằm trong gói sao lưu USB.

- 4.7 gói lễ: màn Thư viện > "Xuất / mở gói lễ". Xuất ra một file .smassle gồm thứ tự lễ, file bài, hình giáo xứ, danh sách font (font-can-co.txt). Mở trên máy khác: bài giống hệt thì dùng bản đang có; bài trùng tên file nhưng khác nội dung thì hỏi dùng bản nào; không đè file nào. Bài mới giải vào Tài liệu\SMass\Goi-le.

- 6.1 nút "Điện thoại (QR)": bật máy chủ nội bộ (cổng 8765) và hiện mã QR kèm mã phiên ngẫu nhiên. Thêm gói NuGet QRCoder.

- 6.2 trang điện thoại: Tới, Lui, Màn đen, số slide. Chỉ đổi màn chiếu khi máy đang GO.

- 6.3 điện thoại tự kết nối lại khi rớt Wi-Fi; nút "Ngắt mọi điện thoại" đổi mã phiên và hiện QR mới.

- 6.4 hướng dẫn cho phép qua Windows Firewall, hiện ngay trong hộp mã QR.

- 7.1 đến 7.3 (phần máy chủ): thư mục `worker/` gồm Cloudflare Worker dùng R2 binding (không có khóa R2 trong app), đăng ký mã giáo xứ, đăng/sửa/tải bài, chỉ .pptx tối đa 10 MB, chặn macro. Cài theo `worker/HUONG-DAN.md`; chạy thử `node test.mjs deck.pptx macro.pptx`. App chưa nối vào máy chủ này.

- 7.4 đồng bộ từng phần / tất cả (màn Thư viện): lần đầu nhập địa chỉ máy chủ, tên giáo xứ, mật khẩu đăng ký. Rớt mạng thì bấm lại để làm tiếp.
- 7.5 bài trùng khác nội dung: hỏi từng bài (dùng bản chung có sao lưu, giữ bản máy, giữ cả hai, để sau).

- 7.3b nút "Đăng lên thư viện chung": chọn bài .pptx để đăng; bài đã đăng mà sửa thì cập nhật.

- 7.6 "Báo lỗi" và "Ẩn" (ở Đồng bộ từng phần); trang quản trị `/admin` trên Worker để ẩn hoặc xóa bài xấu.

- 7.7 cảnh báo dung lượng: từ 8 GB báo khi đăng bài, từ 9,5 GB ngừng nhận (mức miễn phí R2 khoảng 10 GB). Sau khi sửa Worker cần chạy lại `npx wrangler deploy`.

- 8.1 Cài đặt > Livestream: nhập địa chỉ và mật khẩu OBS WebSocket rồi "Lưu và thử kết nối". Mật khẩu mã hóa bằng DPAPI, lưu ở obs.json (không nằm trong gói sao lưu).

- 8.2 slide đang chiếu được đưa sang cảnh "SMass" trong OBS (nguồn "SMass Slide"; màn đen/trắng/hình giáo xứ thì để trống). Chữ chạy là nguồn "SMass Chu chay", bật/tắt riêng cho livestream. Cảnh được tạo ở bảng "Phát trực tiếp".

- 8.3 nút "Phát trực tiếp": tạo cảnh, bắt đầu/dừng phát (bấm hai lần), chuyển cảnh. Đồng hồ livestream tự chạy. Thêm máy quay, điện thoại thành các cảnh trong OBS.

- 8.4 hướng dẫn phát YouTube và Facebook cùng lúc: bảng "Phát trực tiếp" > "Hướng dẫn phát YouTube + Facebook cùng lúc" (cài plugin obs-multi-rtmp, luồng chính YouTube, thêm đích Facebook, lưu ý băng thông). App không giữ khoá luồng. Code: `Views/MultiStreamGuide.cs`. Chưa thử với OBS thật; tên menu của plugin có thể khác theo phiên bản.

- 8.5 Kiểm tra trước lễ có thêm mục OBS (chỉ khi đã bật ở Cài đặt > Livestream): OBS kết nối được không (kèm phiên bản), có cảnh "SMass" và nguồn slide chưa, OBS đã điền luồng phát chưa (chỉ báo có/không, không hiện khoá luồng), đang phát hay chưa. Chạy nền nên hộp mở ngay. Chưa bật OBS thì ghi một dòng xám, không báo đỏ. Code: `Services/ObsPreCheck.cs`, `Views/PreCheckDialog.cs`. Chưa thử với OBS thật; cần OBS 28 trở lên.

## Lấy file exe từ GitHub
Workflow: `.github/workflows/build.yml` (chạy trên Windows, ra exe 64-bit tự chứa, không cần cài .NET).

Mỗi lần đẩy code lên nhánh `main` (hoặc **Actions** > "build" > **Run workflow**), GitHub tự:
1. Tính số phiên bản = "số lớn.số nhỏ" ghi ở `<Version>` trong `src/TrinhChieu/TrinhChieu.csproj` + số lần build (tăng dần, ví dụ `0.3.57`, `0.3.58`...). Muốn lên bản 0.4 thì sửa `<Version>0.4.0</Version>`.
2. Build `SMass.exe`, rồi **mở thử chính file exe đó** (`SMass.exe --smoke`: dựng cả 3 màn, thử SQLite, tự thoát). Kết quả và nhật ký in ngay trong bước "Chạy thử exe" của Actions.
3. Tạo bản phát hành mới ở mục **Releases** (thẻ `v0.3.57`...), đính `SMass.exe` (chạy thẳng) và `SMass-win-x64.zip`. Ghi chú bản phát hành có dòng kết quả chạy thử.

Tải `SMass.exe` ở Releases về chạy thẳng, đừng mở khi file còn nằm trong zip. Exe chưa ký số nên SmartScreen có thể cảnh báo ("Thông tin thêm" > "Vẫn chạy").

Nếu exe không mở được: app giờ hiện hộp thoại báo lỗi (trước đây đóng im lặng) và ghi nhật ký ở `%AppData%\TrinhChieu\logs\`. Gửi file `.log` mới nhất để sửa.
Nếu bước build có dấu X đỏ: mở bước "Build và đóng gói exe", chép đoạn lỗi gửi lại.
