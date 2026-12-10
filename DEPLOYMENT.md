# Triển khai độc lập Finance

## Cấu hình

- Cấp cấu hình backend qua `APP_CONFIG_ENV_FILE`, mặc định `.env.production.local` đã được bỏ qua trong Git. Khi triển khai qua công cụ quản lý container, cấp các khóa tương đương từ kho bí mật.
- Tài khoản và phạm vi ban đầu cần `FinanceUsers__0__Username`, `FinanceUsers__0__PasswordHash`, `FinanceUsers__0__Roles__0=Admin`, `FinanceUsers__0__Shops__0`. Tăng chỉ số `__0__` để bổ sung tài khoản.
- `PasswordHash` dùng định dạng ASP.NET Core Identity PasswordHasher V3. Tạo hash bằng `new PasswordHasher<string>().HashPassword(username, password)` trong một công cụ nội bộ có nhập mật khẩu ẩn. Chỉ cấp hash qua cấu hình backend.
- Đặt `APP_TLS_CERT_FILE` trỏ tới chứng chỉ backend PKCS12 trên host. Cấp `Kestrel__Certificates__Default__Password` trong cấu hình backend. Đặt reverse proxy HTTPS chuyển `/api/` tới cổng TLS backend `5416` và các tuyến khác tới frontend. Giữ nguyên host công khai khi proxy và xác minh chứng chỉ backend. Cả hai cổng bind loopback mặc định.
- Dùng một replica backend với volume bền vững `/app/data`. Lưu cùng volume cả dữ liệu và khóa phiên. Sao lưu trước khi cập nhật, và khôi phục thử vào volume riêng. Nếu sao lưu ở mức file, dừng backend trước khi sao chép toàn bộ volume để giữ nhất quán các file SQLite.

```powershell
docker compose -f docker-compose.yml -f compose.production.yaml config --quiet
docker compose -f docker-compose.yml -f compose.production.yaml up -d --build --wait
docker compose -f docker-compose.yml -f compose.production.yaml ps
```

## Nghiệm thu

Kiểm tra endpoint backend `/health` trả 200. Mở frontend qua HTTPS. Kiểm tra đăng nhập thành công với tài khoản đã cấp, đăng nhập sai bị từ chối, và dữ liệu vẫn còn sau khi khởi động lại backend.

Cấp Maker và Checker riêng cho cùng shop. Nhập sao kê, đối soát, kiểm tra sổ và báo cáo. Thử tạo, duyệt và xác nhận hoàn tiền D2C theo đúng quyền.

## Phần cần cấu hình thêm

Luồng độc lập dùng CSV. Tự lấy sao kê và thực hiện hoàn tiền qua đối tác cần API và quyền được cấp.
