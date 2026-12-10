# User Stories — StockHub (ĐT07)

- **US-01 (Nhân viên kho)**: Tạo phiếu nhập/xuất hàng cho một kho cụ thể.
  - Tiêu chí: Số lượng từng mặt hàng > 0; phiếu mới tạo có trạng thái `Pending`.
- **US-02 (Nhân viên kho)**: Sửa hoặc huỷ phiếu khi chưa duyệt.
  - Tiêu chí: Chỉ sửa/huỷ được khi trạng thái là `Pending`; phiếu đã `Approved` không được sửa.
- **US-03 (Kế toán)**: Duyệt phiếu qua liên kết bảo mật dùng một lần.
  - Tiêu chí: Liên kết hợp lệ, còn hạn và chưa từng sử dụng mới duyệt được; bấm lại lần 2 bị từ chối; nếu là phiếu xuất mà tồn kho sau khi trừ < 0 thì từ chối duyệt.
- **US-04 (Quản lý / Kế toán)**: Xem báo cáo tồn kho theo từng kho và lịch sử nhập/xuất.
