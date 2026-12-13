# Cài thư viện chung (làm một lần)
1. Tạo tài khoản ở dash.cloudflare.com, vào mục R2 và bật (Cloudflare yêu cầu thêm thẻ thanh toán dù dùng mức miễn phí).
2. Cài Node.js (bản LTS) từ nodejs.org.
3. Mở Command Prompt trong thư mục `worker` này, chạy lần lượt:
   - `npx wrangler login`
   - `npx wrangler r2 bucket create smass-thu-vien`
   - `npx wrangler deploy`
   - `npx wrangler secret put REGISTER_KEY` (tự đặt một mật khẩu đăng ký dài; chỉ đưa cho giáo xứ bạn tin)
   - `npx wrangler secret put ADMIN_KEY` (mật khẩu trang quản trị `/admin`, khác mật khẩu đăng ký)
4. Lệnh cuối in ra địa chỉ `https://smass-thu-vien.<tên>.workers.dev`. Mở địa chỉ đó thấy `"ok":true` là được. Gửi địa chỉ này để gắn vào app.
