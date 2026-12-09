# Finance: dữ liệu test local

Tại thư mục repo, chạy:

```cmd
START-LOCAL.cmd
```

Lệnh mở hai cửa sổ FE/BE. Đợi backend báo Now listening, rồi mở http://localhost:3216.
Nếu đã chạy phiên bản cũ, dừng các terminal cũ bằng Ctrl+C trước khi chạy launcher.
Có thể chạy `start-backend.cmd` và `start-frontend.cmd` ở hai tab CMD riêng.
API: http://localhost:5082. Yêu cầu .NET SDK 10, Node/npm; lần cài dependency đầu cần mạng.

## Tài khoản, scope và dữ liệu

Đăng nhập `maker` / `FinanceDemo!2026`. checker, controller và admin dùng cùng mật khẩu.
Chọn shop `TIKTOK-HCM`, tiền tệ `VND`, kỳ tháng nạp dữ liệu (lần đầu: 12/2026).
Dùng maker đề xuất; checker duyệt; controller thực hiện các thao tác cần quyền kiểm soát.

Bổ sung 8 payout, 20 giao dịch ngân hàng, 8 ca đối soát, 12 bút toán cân bằng, 4 ngoại lệ.
Có 12 dòng đơn snapshot, 12 lớp giá vốn, 6 đánh giá giá vốn tạm, 3 yêu cầu hoàn tiền và 3 chứng từ mẫu với đủ trạng thái review.
Tài khoản nhận tiền DEMO-ACCOUNT-NOT-A-REAL-BANK chỉ là chuỗi giả lập; không phải thông tin ngân hàng thật.
Có kế hoạch dòng tiền 13 tuần và lãi/lỗ ngày của tháng hiện tại. Dữ liệu kế hoạch là giả lập nhập tay, không được hiểu là báo cáo tự động đối soát từ sổ cái.
Các khoản hoàn tiền mới ở Requested, chưa tạo xác nhận hoàn và không thay đổi tồn kho.

Cổng API mặc định profile local và proxy FE là 5082 để tránh trùng OMS 5080.
Nếu chạy lệnh cũ có --urls 5080, cần dừng cửa sổ đó và dùng launcher mới.

## Cách seed hoạt động

- Chỉ bộ demo mới khi Development **và** `DemoData__Enabled=true`. Launcher đã đặt hai giá trị này.
- Marker `ui-demo-v1` ngăn tạo lại dữ liệu sau restart. Không reset DB và không đổi ngày lịch sử mỗi lần chạy.
- `DEMO-*` / `UI-DEMO-*` nhận diện dữ liệu giả lập. Các backend chưa tự đồng bộ liên phân hệ; SKU/mã tham chiếu giúp đối chiếu thủ công, không chứng minh đã có tích hợp live.
- Tắt flag chỉ ngăn nạp vào DB mới, không xóa dữ liệu đã nạp. Muốn test từ đầu, dùng ConnectionStrings/DataPath trỏ DB khác; không xóa DB đang dùng.
- Production không nạp bộ demo mới, kể cả flag bật. Các seed nhỏ có sẵn trước đó vẫn theo hành vi gốc của repo.
- Source và lệnh chạy đều nằm trong repo này; clone repo riêng không cần đường dẫn ngoài repo để seed.
