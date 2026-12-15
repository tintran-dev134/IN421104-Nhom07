# Use Case — Module Auth, User & Phân Quyền Kho (TV1)

## 1. Biểu đồ Use Case

```mermaid
flowchart LR
    Staff["Thủ kho (Staff)"]
    Manager["Quản lý (Manager)"]
    Accountant["Kế toán (Accountant)"]

    subgraph StockHub_Auth_RBAC["StockHub — Auth, User & Phân quyền kho"]
        UC1(["UC-Auth-01: Đăng nhập (Argon2id + JWT)"])
        UC2(["UC-Auth-02: Làm mới & Thu hồi Token (Refresh/Logout)"])
        UC3(["UC-User-01: Tạo & Quản lý tài khoản (3 Role)"])
        UC4(["UC-RBAC-01: Gán kho phụ trách (UserWarehouses)"])
        UC5(["UC-RBAC-02: Kiểm tra quyền kho chống IDOR"])
    end

    Staff --> UC1
    Staff --> UC2
    Accountant --> UC1
    Accountant --> UC2
    Manager --> UC1
    Manager --> UC2
    Manager --> UC3
    Manager --> UC4

    UC4 -.->|cấu hình dữ liệu| UC5
```

---

## 2. Đặc tả Use Case chi tiết

### UC-Auth-01: Đăng nhập (Argon2id + JWT)
- **Actor**: `Staff`, `Manager`, `Accountant`.
- **Tiền điều kiện**: Tài khoản đã tồn tại trong bảng `Users` với mật khẩu băm `Argon2id + salt`.
- **Luồng chính**:
  1. Người dùng gửi `POST /api/auth/login` gồm `username` (hoặc `email`) và `password`.
  2. Hệ thống kiểm tra Rate Limiter cho endpoint `/login`.
  3. Hệ thống tìm user theo `username` (EF Core LINQ tham số hóa), xác thực mật khẩu bằng **Argon2id**.
  4. Hệ thống tạo `AccessToken` (JWT ngắn hạn chứa claim `sub = UserId`, `role`) và `RefreshToken` (lưu SHA-256 hash vào bảng `RefreshTokens`).
  5. Trả về `200 OK` với `AuthResponseDto`.
- **Luồng ngoại lệ**:
  - Sai user hoặc sai mật khẩu -> trả `401 Unauthorized` (`ProblemDetails`), ghi log bằng Serilog (không log mật khẩu).
  - Vượt ngưỡng gọi -> trả `429 Too Many Requests`.
- **Hậu điều kiện**: Phiên đăng nhập hợp lệ được cấp phát; `RefreshToken` được lưu hash trong PostgreSQL.

---

### UC-Auth-02: Làm mới & Thu hồi Refresh Token
- **Actor**: `Staff`, `Manager`, `Accountant`.
- **Tiền điều kiện**: Người dùng đã sở hữu `RefreshToken`.
- **Luồng chính (Refresh)**:
  1. Client gửi `POST /api/auth/refresh` kèm `refreshToken`.
  2. Hệ thống băm SHA-256 token nhận được, tìm trong bảng `RefreshTokens`.
  3. Kiểm tra token tồn tại, `!IsRevoked` và `ExpiresAt > DateTime.UtcNow`.
  4. Trong `IUnitOfWork`: đánh dấu token cũ `IsRevoked = true`, lưu `ReplacedByTokenHash`, tạo cặp `AccessToken` + `RefreshToken` mới và gọi `SaveChangesAsync` 1 lần.
  5. Trả `200 OK` kèm cặp token mới.
- **Luồng chính (Logout)**:
  1. Client gửi `POST /api/auth/logout` kèm `refreshToken` (hoặc theo `sub` hiện tại).
  2. Hệ thống đặt `IsRevoked = true` và `SaveChangesAsync`.
- **Luồng ngoại lệ**: Token không tồn tại, hết hạn hoặc đã `IsRevoked = true` -> trả `401 Unauthorized` (`ProblemDetails`).

---

### UC-User-01: Tạo & Quản lý tài khoản (3 Role)
- **Actor**: `Manager` (Policy `RequireManager`).
- **Tiền điều kiện**: `Manager` đã đăng nhập với JWT hợp lệ có claim `role = Manager`.
- **Luồng chính**:
  1. `Manager` gửi `POST /api/users` (hoặc `GET /api/users`, `PATCH /api/users/{id}/role`).
  2. Hệ thống kiểm tra Policy `Manager`; validate Request DTO (`Username`, `Email` không trùng, `Role` thuộc `{Staff, Manager, Accountant}`).
  3. Hệ thống băm mật khẩu bằng **Argon2id** (`Memory: 64 MB`, `Iterations: 4`, `Parallelism: 2`), tạo Entity `User` qua `User.Create(...)`.
  4. Lưu qua Repository + `IUnitOfWork.SaveChangesAsync`.
  5. Trả `201 Created` với `UserResponseDto` (ẩn `PasswordHash`).
- **Luồng ngoại lệ**:
  - Người gọi là `Staff` hoặc `Accountant` -> trả `403 Forbidden`.
  - Trùng `Username`/`Email` -> trả `409 Conflict` (`ProblemDetails`).

---

### UC-RBAC-01: Gán kho phụ trách (`UserWarehouses`) & Chống IDOR
- **Actor**: `Manager` (gán quyền); `Staff` (chịu kiểm soát khi truy cập dữ liệu kho).
- **Tiền điều kiện**: Tài khoản `Staff` và các `Warehouse` đã tồn tại.
- **Luồng chính (Gán kho)**:
  1. `Manager` gửi `PUT /api/users/{userId}/warehouses` kèm danh sách `warehouseIds`.
  2. Hệ thống kiểm tra tồn tại `User` (`Role == Staff`) và các `WarehouseId`.
  3. Cập nhật bảng `UserWarehouses` trong `IUnitOfWork.SaveChangesAsync`.
  4. Trả `200 OK` (hoặc `204 No Content`).
- **Luồng kiểm tra chống IDOR (áp dụng chéo cho các API kho/phiếu)**:
  1. Khi `Staff` gọi API có tham số `warehouseId` hoặc `voucherId`, Backend lấy `CurrentUserId` từ claim `sub` trong JWT (`ICurrentUserService`) — **không** tin `userId` từ body/query.
  2. Nếu `Role == Staff`: truy vấn `UserWarehouses` kiểm tra `(CurrentUserId, TargetWarehouseId)`.
  3. Nếu không có bản ghi -> ném `ForbiddenException` -> `GlobalExceptionHandler` trả `403 Forbidden` (`ProblemDetails`).
