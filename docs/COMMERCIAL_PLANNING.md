# Dòng tiền 13 tuần và lãi lỗ ngày

Mở Vận hành Finance → Kế hoạch thương mại. Chọn shop, đồng tiền và kỳ. Bản kế hoạch được lưu trong database Finance theo quyền shop. Chỉnh sửa dùng phiên bản đã tải. Hai người lưu cùng phiên bản sẽ được yêu cầu tải lại dữ liệu mới.

API cùng origin dùng phiên đăng nhập Finance. `GET/PUT /api/finance/planning/cash` dùng `shopCode` và `currency`. Bản lưu có `version`, `weekStart` (thứ Hai), `openingBalance`, `minimumBalance` và `entries` (ngày dự kiến, chiều thu/chi, số tiền dương và diễn giải). Dự báo có 13 tuần liên tiếp, tính từ số dư đầu kỳ và các khoản thuộc tuần. Đổi ngày bắt đầu cần nhập lại số dư đầu kỳ tương ứng. Các khoản ngoài cửa sổ vẫn được lưu để xem lại khi dời tuần.

`GET/PUT /api/finance/planning/daily` dùng thêm `month` ở dạng ngày đầu tháng. Mỗi dòng ngày tối đa một bản ghi, với đơn, sản phẩm, doanh thu trước phí và hoàn tiền, phí thanh toán, quảng cáo, giá vốn, hoàn tiền và chi phí vận hành. Ngày chưa có dữ liệu để trống. AOV, CPA (chi phí quảng cáo trên mỗi đơn), ROAS và biên lãi tính lại từ tổng của kỳ. Mẫu số bằng 0 hiển thị trống. Lãi tính sau phí, quảng cáo, giá vốn, hoàn tiền và chi phí vận hành. Tiền tệ hỗ trợ VND và USD, mỗi lần tính dùng một đồng tiền.

Số liệu do người dùng nhập. Các bảng này là kế hoạch và báo cáo quản trị, không tự ghi bút toán hoặc kéo sao kê, payout, chi phí quảng cáo và công nợ.
