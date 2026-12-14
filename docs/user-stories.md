# User Stories — StockHub (ĐT07)

- **US-01 (Nhân viên kho)**: Tạo phiếu nhập/xuất hàng cho một kho cụ thể.
  - Tiêu chí: Số lượng từng mặt hàng > 0; phiếu mới tạo có trạng thái `Pending`.
- **US-02 (Nhân viên kho)**: Sửa hoặc huỷ phiếu khi chưa duyệt.
  - Tiêu chí: Chỉ sửa/huỷ được khi trạng thái là `Pending`; phiếu đã `Approved` không được sửa.
- **US-03 (Kế toán)**: Duyệt phiếu qua liên kết bảo mật dùng một lần.
  - Tiêu chí: Liên kết hợp lệ, còn hạn và chưa từng sử dụng mới duyệt được; bấm lại lần 2 bị từ chối; nếu là phiếu xuất mà tồn kho sau khi trừ < 0 thì từ chối duyệt.
- **US-04 (Quản lý / Kế toán)**: Xem báo cáo tồn kho theo từng kho và lịch sử nhập/xuất.

---

## Module Auth, User & Phân Quyền Kho (TV1)

- **US-05 (Người dùng — Đăng nhập an toàn với Argon2id & JWT)**:
  - *Là* một người dùng (`Staff`, `Manager` hoặc `Accountant`), *tôi muốn* đăng nhập bằng tài khoản/mật khẩu, *để* nhận `Access Token` và `Refresh Token` truy cập hệ thống an toàn.
  - **Tiêu chí nghiệm thu**:
    1. **Given** tài khoản hợp lệ đã lưu mật khẩu băm bằng **Argon2id + salt**, **When** người dùng gửi yêu cầu `POST /api/auth/login` đúng mật khẩu, **Then** hệ thống trả `200 OK` kèm `AccessToken` (JWT chứa claim `sub`, `role`) và `RefreshToken` (lưu hash trong DB).
    2. **Given** người dùng nhập sai mật khẩu hoặc vượt quá giới hạn Rate Limit, **When** gửi `POST /api/auth/login`, **Then** hệ thống trả `401 Unauthorized` (hoặc `429 Too Many Requests`) theo chuẩn `ProblemDetails` và không tiết lộ tài khoản có tồn tại hay không.

- **US-06 (Người dùng — Xoay vòng & Thu hồi Refresh Token)**:
  - *Là* một người dùng đã đăng nhập, *tôi muốn* làm mới `Access Token` khi hết hạn và thu hồi token khi đăng xuất, *để* phiên làm việc liên tục nhưng vẫn an toàn nếu lộ token cũ.
  - **Tiêu chí nghiệm thu**:
    1. **Given** `RefreshToken` còn hạn và chưa bị thu hồi (`IsRevoked = false`), **When** gửi `POST /api/auth/refresh`, **Then** hệ thống đánh dấu token cũ đã thu hồi, phát hành cặp `AccessToken` + `RefreshToken` mới (Token Rotation).
    2. **Given** `RefreshToken` đã bị thu hồi hoặc hết hạn, **When** gửi `POST /api/auth/refresh` (hoặc sau khi `POST /api/auth/logout`), **Then** hệ thống từ chối với mã `401 Unauthorized` (`ProblemDetails`).

- **US-07 (Quản lý — Quản lý tài khoản & Phân vai trò 3 Role)**:
  - *Là* `Manager`, *tôi muốn* tạo tài khoản mới và gán đúng vai trò (`Staff`, `Manager`, `Accountant`), *để* mỗi nhân sự chỉ thực hiện đúng chức năng nghiệp vụ của mình.
  - **Tiêu chí nghiệm thu**:
    1. **Given** người gọi có vai trò `Manager`, **When** gửi `POST /api/users` với thông tin hợp lệ và `Role` thuộc `{Staff, Manager, Accountant}`, **Then** hệ thống băm mật khẩu bằng **Argon2id**, tạo user mới và trả `201 Created` (không trả `PasswordHash` trong Response DTO).
    2. **Given** người gọi có vai trò `Staff` hoặc `Accountant`, **When** gọi `POST /api/users` hoặc các endpoint quản trị user, **Then** hệ thống chặn lại và trả `403 Forbidden`.

- **US-08 (Quản lý & Thủ kho — Phân quyền kho & Chống IDOR)**:
  - *Là* `Manager`, *tôi muốn* gán danh sách kho phụ trách (`UserWarehouses`) cho từng `Staff`, *để* Thủ kho chỉ xem và thao tác được trên kho của mình, chống lỗi IDOR.
  - **Tiêu chí nghiệm thu**:
    1. **Given** `Manager` gán Kho A cho Thủ kho 1 qua `PUT /api/users/{userId}/warehouses`, **When** Thủ kho 1 gọi API xem/tạo/sửa dữ liệu thuộc Kho A, **Then** hệ thống xác thực `sub` từ JWT khớp `UserWarehouses` và cho phép thực hiện (`200 OK`).
    2. **Given** Thủ kho 1 chỉ được gán Kho A, **When** Thủ kho 1 đổi `warehouseId` hoặc `voucherId` trên URL sang Kho B (hoặc truyền `userId` giả mạo trong body), **Then** hệ thống bỏ qua `userId` từ client, chỉ dùng `sub` từ JWT và trả `403 Forbidden` (`ProblemDetails`).
