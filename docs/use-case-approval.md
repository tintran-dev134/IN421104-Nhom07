# Use Case — Module Gửi Duyệt & Duyệt Phiếu 1 Lần (TV4)

## 1. Biểu đồ Use Case

```mermaid
flowchart LR
    Staff["Thủ kho (Staff)"]
    Accountant["Kế toán (Accountant)"]
    Notifier["Hệ thống Thông báo\n(Notification Factory)"]

    subgraph StockHub_Approval["StockHub — Gửi duyệt & Duyệt phiếu 1 lần (ApprovalController)"]
        UC1(["UC-Approval-01: Gửi duyệt phiếu & Sinh token SHA-256"])
        UC2(["UC-Approval-02: Duyệt phiếu qua link 1 lần (Approve)"])
        UC3(["UC-Approval-03: Từ chối phiếu qua link 1 lần (Reject)"])
        UC4(["UC-Approval-04: Xác thực token 1 lần & Chặn dùng lại (409)"])
        UC5(["UC-Approval-05: Cập nhật tồn kho >= 0 (Strategy + xmin)"])
    end

    Staff --> UC1
    Accountant --> UC2
    Accountant --> UC3
    UC1 -.->|gửi link qua Factory| Notifier
    UC2 -.->|"<<include>>"| UC4
    UC2 -.->|"<<include>>"| UC5
    UC3 -.->|"<<include>>"| UC4
```

---

## 2. Đặc tả Use Case chi tiết

### UC-Approval-01: Gửi duyệt phiếu & Sinh liên kết bảo mật 1 lần
- **Actor**: `Thủ kho (Staff)` (tác nhân phụ: `Hệ thống Thông báo / Notification Factory`).
- **Tiền điều kiện**:
  - `Staff` đã đăng nhập với JWT hợp lệ (`sub`, `role = Staff`).
  - Phiếu (`StockVouchers`) tồn tại, thuộc kho được gán trong `UserWarehouses`, đang ở trạng thái `Draft` và có ít nhất 1 dòng `StockVoucherItems` (`Quantity > 0`).
- **Luồng chính**:
  1. `Staff` gửi yêu cầu `POST /api/approvals/vouchers/{voucherId}/submit` kèm thông tin người nhận/kênh thông báo (ví dụ `AccountantEmail`, `Channel`).
  2. Hệ thống lấy `CurrentUserId` từ JWT (`ICurrentUserService`) và kiểm tra quyền kho qua `UserWarehouses` (chống IDOR).
  3. Hệ thống kiểm tra trạng thái phiếu phải là `Draft` và có chi tiết mặt hàng hợp lệ.
  4. Hệ thống sinh token ngẫu nhiên 32 bytes (`RandomNumberGenerator.GetBytes(32)` -> encode URL-safe `rawToken`), băm `SHA-256(rawToken)` thành `TokenHash` (64 ký tự hex).
  5. Trong `IUnitOfWork`:
     - Chuyển trạng thái phiếu sang `PendingApproval`.
     - Tạo bản ghi `ApprovalToken` với `TokenHash`, `AccountantEmail`, `ExpiresAt = DateTime.UtcNow.AddHours(24)`, `IsUsed = false`.
     - Gọi `await _unitOfWork.SaveChangesAsync(ct)` **1 lần duy nhất**.
  6. Dùng **Factory Pattern** (`INotificationChannelFactory`) khởi tạo kênh gửi phù hợp (Email / In-App / Log) và gửi liên kết duyệt chứa `rawToken` cho Kế toán.
  7. Ghi log Serilog theo message template và trả `200 OK`.
- **Luồng ngoại lệ**:
  - Phiếu không tồn tại -> `404 Not Found` (`ProblemDetails`).
  - `Staff` không có quyền trên kho chứa phiếu -> `403 Forbidden` (`ProblemDetails`).
  - Phiếu không ở trạng thái `Draft` (đã gửi duyệt, đã duyệt hoặc đã từ chối) -> `409 Conflict` (`ProblemDetails`).
  - Phiếu rỗng (không có mặt hàng) -> `400 Bad Request` (`ProblemDetails`).
- **Hậu điều kiện**: Phiếu chuyển sang `PendingApproval`; bảng `ApprovalTokens` lưu `TokenHash` (chưa dùng, hạn 24h); Kế toán nhận được link duyệt 1 lần.

---

### UC-Approval-02: Kế toán duyệt phiếu qua link 1 lần (`Approve`)
- **Actor**: `Kế toán (Accountant)`.
- **Tiền điều kiện**:
  - Kế toán nhận được liên kết chứa `rawToken`.
  - Phiếu tương ứng đang ở trạng thái `PendingApproval`.
- **Luồng chính**:
  1. Kế toán truy cập link và gửi yêu cầu `POST /api/approvals/approve` kèm `token` (`rawToken`).
  2. Hệ thống kiểm tra `RateLimiter` cho endpoint `/approve`.
  3. Thực hiện **UC-Approval-04**: băm `SHA-256(rawToken)` để tra cứu `ApprovalToken`, xác nhận bản ghi tồn tại, `!IsUsed`, `ExpiresAt > DateTime.UtcNow`, và phiếu đang `PendingApproval`.
  4. Mở **DB Transaction** (`BeginTransactionAsync`):
     - Đánh dấu token đã dùng: `IsUsed = true`, `UsedAt = DateTime.UtcNow`.
     - Cập nhật phiếu: `Status = Approved`, `ApprovedBy`, `ApprovedAt = DateTime.UtcNow`.
     - Thực hiện **UC-Approval-05**: dựa trên `Voucher.Type` (`Import` / `Export`), dùng **Strategy Pattern** (`IStockAdjustmentStrategy`) để cộng hoặc trừ `Quantity` trong `WarehouseStocks` (có khóa lạc quan `xmin` qua `IsRowVersion()`).
     - Gọi `await _unitOfWork.SaveChangesAsync(ct)` 1 lần và `CommitAsync`.
  5. Ghi log Serilog (`"Approved {VoucherId}"`) và trả `200 OK`.
- **Luồng ngoại lệ**:
  - Token đã được sử dụng trước đó (`IsUsed == true`) -> `409 Conflict` (`ProblemDetails`).
  - Token hết hạn (`ExpiresAt <= UtcNow`) -> `400 Bad Request` (`ProblemDetails`).
  - Token không tồn tại -> `404 Not Found` (`ProblemDetails`).
  - Phiếu `Export` có số lượng xuất lớn hơn tồn kho hiện tại (`Quantity - ExportQty < 0`, vi phạm `CHECK ("Quantity" >= 0)`) -> Rollback transaction, trả `400 Bad Request` / `409 Conflict` (`ProblemDetails`), **không** đánh dấu `IsUsed = true`.
  - Xung đột cập nhật đồng thời (`DbUpdateConcurrencyException` từ `xmin`) -> Rollback transaction, trả `409 Conflict` (`ProblemDetails`).
- **Hậu điều kiện**: Token bị vô hiệu hóa vĩnh viễn (`IsUsed = true`); phiếu chuyển sang `Approved`; tồn kho `WarehouseStocks` được cập nhật chính xác và luôn `>= 0`.

---

### UC-Approval-03: Kế toán từ chối phiếu qua link 1 lần (`Reject`)
- **Actor**: `Kế toán (Accountant)`.
- **Tiền điều kiện**: Kế toán sở hữu `rawToken` hợp lệ; phiếu đang ở trạng thái `PendingApproval`.
- **Luồng chính**:
  1. Kế toán gửi yêu cầu `POST /api/approvals/reject` kèm `token` (`rawToken`) và `reason` (lý do từ chối).
  2. Thực hiện **UC-Approval-04**: xác thực `SHA-256(rawToken)` tồn tại, `!IsUsed`, còn hạn, và phiếu đang `PendingApproval`.
  3. Trong **DB Transaction**:
     - Đánh dấu token đã dùng: `IsUsed = true`, `UsedAt = DateTime.UtcNow`.
     - Cập nhật phiếu: `Status = Rejected`, `ApprovedBy`, `ApprovedAt = DateTime.UtcNow`, lưu lý do từ chối.
     - Không thay đổi bảng `WarehouseStocks`.
     - Gọi `await _unitOfWork.SaveChangesAsync(ct)` 1 lần và `CommitAsync`.
  4. Ghi log Serilog và trả `200 OK`.
- **Luồng ngoại lệ**:
  - Dùng lại link đã `IsUsed == true` lần 2 -> `409 Conflict` (`ProblemDetails`).
  - Token hết hạn hoặc không hợp lệ -> `400 Bad Request` / `404 Not Found` (`ProblemDetails`).
- **Hậu điều kiện**: Token bị vô hiệu hóa (`IsUsed = true`); phiếu chuyển sang `Rejected`; tồn kho giữ nguyên.

---

### UC-Approval-04: Xác thực token 1 lần & Chặn dùng lại (Include)
- **Mục đích**: Dùng chung cho cả `Approve` và `Reject` để đảm bảo tính duy nhất của liên kết.
- **Quy tắc xử lý**:
  1. Băm `rawToken` bằng `SHA-256` (không lưu hoặc so sánh raw token trong DB).
  2. Nếu không tìm thấy trong `ApprovalTokens` -> trả `404 Not Found`.
  3. Nếu `IsUsed == true` (bấm lại link lần 2 sau khi đã duyệt hoặc đã từ chối) -> trả **`409 Conflict`** (`ProblemDetails`).
  4. Nếu `ExpiresAt <= DateTime.UtcNow` -> trả `400 Bad Request` (`ProblemDetails`).

---

### UC-Approval-05: Cập nhật tồn kho không âm bằng Strategy Pattern & `xmin` (Include)
- **Mục đích**: Tách biệt logic xử lý Nhập/Xuất kho theo chuẩn SOLID và bảo toàn ràng buộc `Quantity >= 0`.
- **Quy tắc xử lý**:
  - `ImportStockStrategy` (`Type == Import`): Nếu dòng `(WarehouseId, ProductId)` chưa có trong `WarehouseStocks` thì tạo mới; ngược lại cộng `Quantity += item.Quantity`.
  - `ExportStockStrategy` (`Type == Export`): Kiểm tra bản ghi tồn kho phải tồn tại và `stock.Quantity >= item.Quantity`. Nếu thiếu hàng -> ném `BusinessException` để hủy transaction; ngược lại trừ `Quantity -= item.Quantity`.
  - Kết hợp `Version (uint -> xmin)` trên `WarehouseStocks` và `CHECK ("Quantity" >= 0)` ở PostgreSQL để chống race condition khi nhiều phiếu xuất được duyệt song song.
