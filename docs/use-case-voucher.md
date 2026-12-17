# Use Case — Module Quản Lý Phiếu Nhập/Xuất (TV3)

## 1. Biểu đồ Use Case

```mermaid
flowchart LR
    Staff["Thủ kho (Staff)"]
    Manager["Quản lý (Manager)"]
    Accountant["Kế toán (Accountant)"]

    subgraph StockHub_Voucher["StockHub — Quản lý Phiếu Nhập/Xuất (VouchersController)"]
        UC1(["UC-Voucher-01: Tạo phiếu Nhập/Xuất (Draft)"])
        UC2(["UC-Voucher-02: Cập nhật phiếu (Draft) & Chặn sửa khi Approved"])
        UC3(["UC-Voucher-03: Xóa phiếu ở trạng thái Draft"])
        UC4(["UC-Voucher-04: Xem chi tiết & Lọc danh sách phiếu"])
        UC5(["UC-Voucher-05: Kiểm tra quyền kho (UserWarehouses) & Trạng thái Draft"])
    end

    Staff --> UC1
    Staff --> UC2
    Staff --> UC3
    Staff --> UC4
    Manager --> UC4
    Accountant --> UC4

    UC1 -.->|"<<include>>"| UC5
    UC2 -.->|"<<include>>"| UC5
    UC3 -.->|"<<include>>"| UC5
    UC4 -.->|"<<include>>"| UC5
```

---

## 2. Đặc tả Use Case chi tiết

### UC-Voucher-01: Tạo phiếu Nhập/Xuất ở trạng thái `Draft`
- **Actor**: `Thủ kho (Staff)`.
- **Tiền điều kiện**:
  - `Staff` đã đăng nhập với JWT hợp lệ (`sub = UserId`, `role = Staff`).
  - Kho đích (`WarehouseId`) tồn tại và được gán cho `Staff` trong bảng `UserWarehouses`.
  - Các mặt hàng (`ProductId`) tồn tại trong hệ thống.
- **Luồng chính**:
  1. `Staff` gửi yêu cầu `POST /api/vouchers` gồm `WarehouseId`, `Type` (`Import` hoặc `Export`), `Note` (tùy chọn) và danh sách `Items` (`ProductId`, `Quantity`).
  2. Thực hiện **UC-Voucher-05**: lấy `CurrentUserId` từ JWT (`ICurrentUserService`), kiểm tra `Staff` có quyền trên `WarehouseId` qua `UserWarehouses` (chống IDOR).
  3. Hệ thống kiểm tra dữ liệu đầu vào: `Items` phải có ít nhất 1 dòng, mọi dòng đều có `Quantity > 0`, không trùng lặp `ProductId` (hoặc validate theo quy tắc nghiệp vụ), và `ProductId` tồn tại.
  4. Hệ thống khởi tạo thực thể `StockVoucher` với `Status = Draft`, `CreatedBy = CurrentUserId`, `CreatedAt = DateTime.UtcNow` (bỏ qua mọi giá trị `Status` hoặc `CreatedBy` nếu client cố tình gửi lên).
  5. Lưu qua Repository và gọi `await _unitOfWork.SaveChangesAsync(ct)` **1 lần duy nhất**.
  6. Ghi log Serilog và trả `201 Created` kèm `VoucherResponseDto`.
- **Luồng ngoại lệ**:
  - `Staff` không có quyền trên `WarehouseId` -> `403 Forbidden` (`ProblemDetails`).
  - `WarehouseId` hoặc `ProductId` không tồn tại -> `404 Not Found` (`ProblemDetails`).
  - Danh sách `Items` rỗng hoặc có dòng `Quantity <= 0` -> `400 Bad Request` (`ProblemDetails`).
- **Hậu điều kiện**: Phiếu mới được lưu trong `StockVouchers` và `StockVoucherItems` với trạng thái `Draft`; tồn kho `WarehouseStocks` chưa thay đổi.

---

### UC-Voucher-02: Cập nhật phiếu `Draft` & Chặn sửa khi đã `Approved`
- **Actor**: `Thủ kho (Staff)`.
- **Tiền điều kiện**:
  - `Staff` đã đăng nhập với JWT hợp lệ (`sub`, `role = Staff`).
  - Phiếu (`StockVouchers`) tồn tại và thuộc kho được gán trong `UserWarehouses`.
- **Luồng chính**:
  1. `Staff` gửi yêu cầu `PUT /api/vouchers/{voucherId}` kèm `Note` và danh sách `Items` mới (`ProductId`, `Quantity`).
  2. Thực hiện **UC-Voucher-05**: kiểm tra phiếu tồn tại, xác thực quyền kho `UserWarehouses` (chống IDOR) và kiểm tra điều kiện `Voucher.Status == Draft`.
  3. Hệ thống validate danh sách `Items` (ít nhất 1 dòng, `Quantity > 0`, `ProductId` tồn tại).
  4. Trong `IUnitOfWork`: cập nhật thông tin `Note`, `UpdatedAt = DateTime.UtcNow` và đồng bộ lại các dòng `StockVoucherItems` của phiếu (giữ nguyên `Status = Draft`).
  5. Gọi `await _unitOfWork.SaveChangesAsync(ct)` 1 lần duy nhất.
  6. Ghi log Serilog và trả `200 OK` kèm `VoucherResponseDto`.
- **Luồng ngoại lệ**:
  - Phiếu không tồn tại -> `404 Not Found` (`ProblemDetails`).
  - `Staff` không có quyền trên kho chứa phiếu -> `403 Forbidden` (`ProblemDetails`).
  - Phiếu đã `Approved` (hoặc đang `PendingApproval`, đã `Rejected`) -> **chặn sửa**, giữ nguyên dữ liệu và trả `409 Conflict` (`ProblemDetails`).
  - Dữ liệu `Items` không hợp lệ (`Items` rỗng hoặc `Quantity <= 0`) -> `400 Bad Request` (`ProblemDetails`).
- **Hậu điều kiện**: Phiếu ở trạng thái `Draft` được cập nhật nội dung; các phiếu đã `Approved` hoặc khác `Draft` được bảo toàn tuyệt đối.

---

### UC-Voucher-03: Xóa phiếu Nhập/Xuất ở trạng thái `Draft`
- **Actor**: `Thủ kho (Staff)`.
- **Tiền điều kiện**:
  - `Staff` đã đăng nhập với JWT hợp lệ (`sub`, `role = Staff`).
  - Phiếu (`StockVouchers`) tồn tại và thuộc kho được gán trong `UserWarehouses`.
- **Luồng chính**:
  1. `Staff` gửi yêu cầu `DELETE /api/vouchers/{voucherId}`.
  2. Thực hiện **UC-Voucher-05**: kiểm tra phiếu tồn tại, xác thực quyền kho `UserWarehouses` (chống IDOR) và kiểm tra `Voucher.Status == Draft`.
  3. Hệ thống xóa bản ghi `StockVoucher` và các dòng `StockVoucherItems` liên quan trong `IUnitOfWork.SaveChangesAsync(ct)`.
  4. Ghi log Serilog và trả `204 No Content`.
- **Luồng ngoại lệ**:
  - Phiếu không tồn tại -> `404 Not Found` (`ProblemDetails`).
  - `Staff` không có quyền trên kho chứa phiếu -> `403 Forbidden` (`ProblemDetails`).
  - Phiếu không ở trạng thái `Draft` (`PendingApproval`, `Approved`, `Rejected`) -> từ chối xóa, trả `409 Conflict` (`ProblemDetails`).
- **Hậu điều kiện**: Phiếu nháp bị xóa khỏi hệ thống; không ảnh hưởng đến `WarehouseStocks`.

---

### UC-Voucher-04: Xem chi tiết & Lọc danh sách Phiếu Nhập/Xuất
- **Actor**: `Thủ kho (Staff)`, `Quản lý (Manager)`, `Kế toán (Accountant)`.
- **Tiền điều kiện**: Người dùng đã đăng nhập với JWT hợp lệ.
- **Luồng chính (Lọc danh sách — `GET /api/vouchers`)**:
  1. Người dùng gửi `GET /api/vouchers` với các query params tùy chọn: `warehouseId`, `type` (`Import`/`Export`), `status` (`Draft`/`PendingApproval`/`Approved`/`Rejected`), `fromDate`, `toDate`, `page`, `pageSize`.
  2. Hệ thống kiểm tra vai trò từ JWT (`ICurrentUserService`):
     - Nếu `Role` là `Manager` hoặc `Accountant`: được phép lọc trên toàn bộ các kho.
     - Nếu `Role` là `Staff`: thực hiện **UC-Voucher-05** để giới hạn truy vấn chỉ trong các kho thuộc `UserWarehouses` của `CurrentUserId`; nếu `Staff` truyền `warehouseId` không thuộc quyền mình thì trả `403 Forbidden`.
  3. Hệ thống áp dụng các điều kiện lọc (`Type`, `Status`, khoảng ngày `CreatedAt`, `WarehouseId`) bằng EF Core LINQ (`AsNoTracking()`) và phân trang kết quả.
  4. Trả `200 OK` kèm danh sách phiếu và thông tin phân trang (`TotalCount`, `Page`, `PageSize`).
- **Luồng chính (Xem chi tiết — `GET /api/vouchers/{voucherId}`)**:
  1. Người dùng gửi `GET /api/vouchers/{voucherId}`.
  2. Hệ thống tìm phiếu kèm danh sách `StockVoucherItems`; nếu là `Staff` thì kiểm tra `UserWarehouses`.
  3. Trả `200 OK` kèm `VoucherResponseDto`.
- **Luồng ngoại lệ**:
  - `voucherId` không tồn tại -> `404 Not Found` (`ProblemDetails`).
  - `Staff` truy cập hoặc lọc đích danh kho không thuộc `UserWarehouses` -> `403 Forbidden` (`ProblemDetails`).
  - Tham số lọc ngày không hợp lệ (`fromDate > toDate`) -> `400 Bad Request` (`ProblemDetails`).
- **Hậu điều kiện**: Người dùng nhận được đúng danh sách/chi tiết phiếu theo bộ lọc và phạm vi quyền hạn.

---

### UC-Voucher-05: Kiểm tra quyền kho (`UserWarehouses`) & Trạng thái `Draft` (Include)
- **Mục đích**: Dùng chung cho các thao tác trên phiếu để chống lỗi IDOR và bảo vệ dữ liệu chứng từ sau khi rời trạng thái `Draft`.
- **Quy tắc xử lý**:
  1. Lấy `CurrentUserId` và `Role` từ `ICurrentUserService` (claim `sub`, `role` trong JWT), tuyệt đối không tin `userId` từ client.
  2. Nếu `Role == Staff`: kiểm tra tồn tại bản ghi `(CurrentUserId, TargetWarehouseId)` trong `UserWarehouses`; nếu không có -> ném `ForbiddenException` (`403 Forbidden`).
  3. Với các thao tác thay đổi dữ liệu (`PUT`, `DELETE`): kiểm tra `Voucher.Status == Draft`. Nếu phiếu đang `PendingApproval`, `Approved` hoặc `Rejected` -> ném `BusinessConflictException` (`409 Conflict`).
