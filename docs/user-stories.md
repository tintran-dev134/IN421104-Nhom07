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

---

## Module Gửi Duyệt & Duyệt Phiếu 1 Lần (TV4)

- **US-09 (Thủ kho — Gửi duyệt phiếu & Sinh liên kết bảo mật 1 lần)**:
  - *Là* một Thủ kho (`Staff`), *tôi muốn* gửi duyệt một phiếu nhập/xuất ở trạng thái `Draft`, *để* hệ thống sinh liên kết duyệt dùng một lần và tự động gửi thông báo đến Kế toán (`Accountant`) qua kênh phù hợp.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** Thủ kho đã đăng nhập, được gán quyền kho chứa phiếu (`UserWarehouses`), và phiếu đang ở trạng thái `Draft` có ít nhất 1 mặt hàng (`Quantity > 0`), **When** gửi yêu cầu `POST /api/approvals/vouchers/{voucherId}/submit`, **Then** hệ thống chuyển trạng thái phiếu sang `PendingApproval`, sinh token ngẫu nhiên 32 bytes (`RandomNumberGenerator`), lưu `SHA-256(rawToken)` vào `ApprovalTokens` (`ExpiresAt = UtcNow + 24h`, `IsUsed = false`), gọi **Factory Pattern** gửi thông báo kèm link duyệt cho Kế toán và trả `200 OK`.
    2. **Given** Thủ kho gửi duyệt phiếu thuộc kho mình **không** được gán quyền (IDOR), **When** gọi `POST /api/approvals/vouchers/{voucherId}/submit`, **Then** hệ thống kiểm tra `sub` từ JWT không khớp `UserWarehouses` và trả `403 Forbidden` (`ProblemDetails`).
    3. **Given** phiếu không ở trạng thái `Draft` (đã `PendingApproval`, `Approved` hoặc `Rejected`), **When** Thủ kho gửi duyệt lại, **Then** hệ thống từ chối và trả `409 Conflict` (`ProblemDetails`).

- **US-10 (Kế toán — Duyệt phiếu Nhập/Xuất qua link 1 lần & Đảm bảo tồn kho không âm)**:
  - *Là* một Kế toán (`Accountant`), *tôi muốn* duyệt phiếu nhập/xuất thông qua liên kết bảo mật dùng một lần, *để* cập nhật tồn kho chính xác theo loại phiếu (Nhập/Xuất) mà không bao giờ làm tồn kho bị âm hoặc xử lý trùng lặp.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** liên kết chứa `rawToken` hợp lệ (`SHA-256` khớp bản ghi `ApprovalTokens`, `IsUsed = false`, `ExpiresAt > UtcNow`) và phiếu đang ở trạng thái `PendingApproval`, **When** Kế toán gọi `POST /api/approvals/approve` kèm token, **Then** trong cùng một **DB Transaction** (có khóa lạc quan `xmin`), hệ thống đánh dấu `IsUsed = true`, `UsedAt = UtcNow`, chuyển phiếu sang `Approved`, dùng **Strategy Pattern** cập nhật `WarehouseStocks` (phiếu `Import`: cộng tồn; phiếu `Export`: trừ tồn khi `Quantity >= số lượng xuất`), gọi `SaveChangesAsync` 1 lần và trả `200 OK`.
    2. **Given** phiếu là phiếu `Export` và số lượng xuất lớn hơn tồn kho hiện tại (`Quantity - ExportQty < 0`), **When** Kế toán gọi `POST /api/approvals/approve`, **Then** hệ thống ném lỗi nghiệp vụ, **rollback** toàn bộ transaction (không đánh dấu token đã dùng, không đổi trạng thái phiếu, giữ tồn kho `>= 0`) và trả `400 Bad Request` / `409 Conflict` theo chuẩn `ProblemDetails`.
    3. **Given** hai yêu cầu duyệt đồng thời cùng tác động vào một dòng `WarehouseStocks` (xung đột `xmin`), **When** transaction thứ hai lưu dữ liệu, **Then** PostgreSQL/EF Core phát hiện `DbUpdateConcurrencyException`, rollback an toàn và trả `409 Conflict` (`ProblemDetails`).

- **US-11 (Kế toán — Từ chối phiếu qua link 1 lần)**:
  - *Là* một Kế toán (`Accountant`), *tôi muốn* từ chối phiếu nhập/xuất qua liên kết bảo mật dùng một lần kèm lý do, *để* Thủ kho biết và không làm thay đổi tồn kho.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** `rawToken` hợp lệ (`IsUsed = false`, còn hạn) và phiếu đang `PendingApproval`, **When** Kế toán gọi `POST /api/approvals/reject` kèm token và lý do từ chối, **Then** hệ thống đánh dấu `IsUsed = true`, `UsedAt = UtcNow`, chuyển trạng thái phiếu sang `Rejected`, giữ nguyên `WarehouseStocks` và trả `200 OK`.

- **US-12 (Hệ thống — Chặn dùng lại link lần 2 & Từ chối link hết hạn/không hợp lệ)**:
  - *Là* hệ thống StockHub, *tôi muốn* vô hiệu hóa liên kết ngay sau lần duyệt/từ chối đầu tiên và kiểm tra hạn sử dụng, *để* ngăn chặn mọi hành vi bấm lại link lần 2 hoặc tấn công dùng token cũ.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** một liên kết đã được Kế toán sử dụng để duyệt hoặc từ chối thành công trước đó (`IsUsed = true`), **When** Kế toán (hoặc bất kỳ ai) bấm lại liên kết đó lần thứ 2 (`approve` hoặc `reject`), **Then** hệ thống phát hiện `IsUsed == true`, không thay đổi dữ liệu và trả về `409 Conflict` (`ProblemDetails`).
    2. **Given** liên kết đã quá hạn (`ExpiresAt <= UtcNow`) hoặc `SHA-256(rawToken)` không tồn tại trong `ApprovalTokens`, **When** gọi endpoint duyệt/từ chối, **Then** hệ thống từ chối xử lý và trả `400 Bad Request` hoặc `404 Not Found` (`ProblemDetails`); nếu vượt ngưỡng Rate Limit trả `429 Too Many Requests`.

---

## Module Quản Lý Phiếu Nhập/Xuất (TV3)

- **US-13 (Thủ kho — Tạo phiếu Nhập/Xuất ở trạng thái `Draft`)**:
  - *Là* một Thủ kho (`Staff`), *tôi muốn* tạo mới phiếu Nhập kho (`Import`) hoặc Xuất kho (`Export`) cho kho mình phụ trách ở trạng thái `Draft`, *để* chuẩn bị và kiểm tra lại danh sách mặt hàng trước khi gửi Kế toán duyệt.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** Thủ kho đã đăng nhập (`Role = Staff`), được gán quyền trên `warehouseId` trong `UserWarehouses`, và danh sách chi tiết mặt hàng (`Items`) có ít nhất 1 dòng với `Quantity > 0` và `ProductId` tồn tại, **When** gửi `POST /api/vouchers` với `Type` thuộc `{Import, Export}`, `WarehouseId`, `Note` (tùy chọn) và `Items`, **Then** hệ thống bỏ qua mọi `createdBy`/`status` giả mạo từ client, gán `CreatedBy = CurrentUserId` (từ JWT `sub`), khởi tạo phiếu với `Status = Draft`, lưu qua `IUnitOfWork.SaveChangesAsync` và trả `201 Created` kèm thông tin phiếu vừa tạo.
    2. **Given** Thủ kho tạo phiếu với `Items` rỗng, có dòng `Quantity <= 0`, hoặc `ProductId` không tồn tại, **When** gửi `POST /api/vouchers`, **Then** hệ thống từ chối lưu và trả `400 Bad Request` (`ProblemDetails`).
    3. **Given** Thủ kho gửi `POST /api/vouchers` với `WarehouseId` không nằm trong danh sách `UserWarehouses` của mình (IDOR), **When** hệ thống kiểm tra quyền kho, **Then** hệ thống chặn yêu cầu và trả `403 Forbidden` (`ProblemDetails`).

- **US-14 (Thủ kho — Sửa phiếu `Draft` & Chặn sửa khi đã `Approved`)**:
  - *Là* một Thủ kho (`Staff`), *tôi muốn* chỉnh sửa thông tin và danh sách mặt hàng của phiếu khi phiếu còn ở trạng thái `Draft`, *để* điều chỉnh sai sót trước khi gửi duyệt, đồng thời đảm bảo phiếu đã duyệt không thể bị thay đổi.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** phiếu tồn tại, thuộc kho được gán trong `UserWarehouses`, và đang ở trạng thái `Draft`, **When** Thủ kho gửi `PUT /api/vouchers/{voucherId}` với `Note` hoặc danh sách `Items` hợp lệ (`Quantity > 0`, tối thiểu 1 mặt hàng), **Then** hệ thống cập nhật thông tin phiếu và chi tiết mặt hàng trong `IUnitOfWork.SaveChangesAsync` (giữ nguyên `Status = Draft`, không làm thay đổi `WarehouseStocks`) và trả `200 OK`.
    2. **Given** phiếu đang ở trạng thái `Approved` (hoặc `PendingApproval`, `Rejected`), **When** Thủ kho (hoặc bất kỳ người dùng nào) gửi `PUT /api/vouchers/{voucherId}`, **Then** hệ thống **chặn sửa**, giữ nguyên toàn bộ dữ liệu phiếu và trả về `409 Conflict` (`ProblemDetails`) kèm thông báo trạng thái hiện tại không cho phép chỉnh sửa.
    3. **Given** Thủ kho gửi `PUT /api/vouchers/{voucherId}` cho phiếu thuộc kho mình **không** được gán quyền (IDOR), **When** hệ thống kiểm tra `UserWarehouses`, **Then** hệ thống trả `403 Forbidden` (`ProblemDetails`); nếu `voucherId` không tồn tại trả `404 Not Found`.

- **US-15 (Thủ kho — Xóa phiếu Nhập/Xuất ở trạng thái `Draft`)**:
  - *Là* một Thủ kho (`Staff`), *tôi muốn* xóa một phiếu Nhập/Xuất còn ở trạng thái `Draft`, *để* loại bỏ các phiếu nháp tạo nhầm hoặc không còn nhu cầu sử dụng.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** phiếu tồn tại, thuộc kho được gán trong `UserWarehouses`, và đang ở trạng thái `Draft`, **When** Thủ kho gửi `DELETE /api/vouchers/{voucherId}`, **Then** hệ thống xóa phiếu (cùng các dòng `StockVoucherItems` liên quan) trong `IUnitOfWork.SaveChangesAsync` và trả `204 No Content` (hoặc `200 OK`).
    2. **Given** phiếu không ở trạng thái `Draft` (đang `PendingApproval`, đã `Approved` hoặc `Rejected`), **When** gửi `DELETE /api/vouchers/{voucherId}`, **Then** hệ thống từ chối xóa để bảo toàn lịch sử kiểm toán và trả `409 Conflict` (`ProblemDetails`).
    3. **Given** Thủ kho gửi `DELETE /api/vouchers/{voucherId}` cho phiếu thuộc kho khác không được gán quyền (IDOR), **When** hệ thống kiểm tra `UserWarehouses`, **Then** hệ thống trả `403 Forbidden` (`ProblemDetails`).

- **US-16 (Thủ kho / Quản lý / Kế toán — Xem chi tiết & Lọc danh sách Phiếu Nhập/Xuất)**:
  - *Là* một người dùng (`Staff`, `Manager`, `Accountant`), *tôi muốn* xem chi tiết phiếu và lọc danh sách phiếu Nhập/Xuất theo kho, loại phiếu, trạng thái và khoảng thời gian, *để* dễ dàng theo dõi tiến độ xử lý phiếu và tra cứu chứng từ.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** người dùng đã đăng nhập với vai trò `Manager` hoặc `Accountant`, **When** gửi `GET /api/vouchers` kèm các tham số lọc tùy chọn (`warehouseId`, `type`, `status`, `fromDate`, `toDate`, `page`, `pageSize`), **Then** hệ thống truy vấn phân trang, trả `200 OK` gồm danh sách phiếu khớp điều kiện lọc và tổng số bản ghi.
    2. **Given** người dùng có vai trò `Staff` chỉ được gán Kho A trong `UserWarehouses`, **When** gửi `GET /api/vouchers` (kể cả khi truyền `warehouseId` của Kho B hoặc không truyền `warehouseId`), **Then** hệ thống tự động giới hạn kết quả chỉ thuộc Kho A (hoặc trả `403 Forbidden` nếu cố tình lọc đích danh Kho B), chống rò rỉ dữ liệu liên kho (IDOR).
    3. **Given** người dùng gọi `GET /api/vouchers/{voucherId}`, **When** phiếu tồn tại và người dùng có quyền xem kho tương ứng, **Then** hệ thống trả `200 OK` kèm đầy đủ thông tin phiếu và danh sách `Items`; nếu `Staff` truy cập phiếu thuộc kho không được gán thì trả `403 Forbidden` (`ProblemDetails`).


---

## Module Quản lý Kho, Sản Phẩm & Báo Cáo Tồn Kho (TV2)

- **US-17 (Quản lý — Quản lý danh mục Kho hàng)**:
  - *Là* một Quản lý (`Manager`), *tôi muốn* tạo, cập nhật và xem danh sách kho hàng (`Code`, `Name`, `Address`), *để* chuẩn hóa thông tin các kho phục vụ phân quyền và nhập/xuất.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** `Manager` đã đăng nhập hợp lệ, **When** gửi `POST /api/warehouses` với `Code` chưa tồn tại, `Name` và `Address` hợp lệ, **Then** hệ thống tạo `Warehouse` qua `Warehouse.Create(...)` và trả `201 Created` (Response DTO không lộ Entity trực tiếp).
    2. **Given** `Code` kho đã tồn tại trong hệ thống, **When** gửi `POST /api/warehouses` trùng `Code`, **Then** hệ thống từ chối và trả `409 Conflict` theo chuẩn `ProblemDetails`.
    3. **Given** người gọi có vai trò `Staff` hoặc `Accountant`, **When** gọi `POST` / `PUT` trên `/api/warehouses`, **Then** hệ thống trả `403 Forbidden`.

- **US-18 (Quản lý — Quản lý danh mục Sản phẩm)**:
  - *Là* một Quản lý (`Manager`), *tôi muốn* tạo, cập nhật và tra cứu danh mục sản phẩm (`Sku`, `Name`, `Unit`, `UnitPrice`) có phân trang và tìm kiếm, *để* Thủ kho chọn đúng mặt hàng khi lập phiếu.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** `Manager` đã đăng nhập hợp lệ, **When** gửi `POST /api/products` với `Sku` duy nhất, `Name`, `Unit` và `UnitPrice >= 0` hợp lệ, **Then** hệ thống tạo mới `Product` qua `Product.Create(...)` và trả `201 Created`.
    2. **Given** `Sku` đã tồn tại, **When** tạo sản phẩm trùng `Sku`, **Then** hệ thống trả `409 Conflict` (`ProblemDetails`).
    3. **Given** người dùng đã đăng nhập gọi `GET /api/products` với `PageNumber`, `PageSize` (tối đa `MaxPageSize = 50`), `Keyword` và `SortBy`, **When** hệ thống truy vấn, **Then** hệ thống lọc, sắp xếp theo whitelist kết hợp `.ThenBy(x => x.Id)` và trả `200 OK` dạng `PagedResult<ProductResponseDto>`.

- **US-19 (Thủ kho / Quản lý / Kế toán — Xem tồn kho theo từng kho & chống IDOR)**:
  - *Là* người dùng hệ thống, *tôi muốn* xem số lượng tồn kho hiện tại (`WarehouseStocks`) theo kho và sản phẩm có phân trang, *để* theo dõi hàng hóa thực tế và tránh xuất vượt tồn.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** `Staff` được gán Kho A trong `UserWarehouses`, **When** gọi `GET /api/inventory?warehouseId={KhoA}` kèm phân trang, **Then** hệ thống trả `200 OK` danh sách tồn kho (`Quantity >= 0`) của Kho A dưới dạng `PagedResult`.
    2. **Given** `Staff` chỉ được gán Kho A, **When** truyền `warehouseId` là Kho B trên query/route (IDOR), **Then** hệ thống kiểm tra `sub` từ JWT không khớp `UserWarehouses` và trả `403 Forbidden` (`ProblemDetails`).
    3. **Given** `Manager` hoặc `Accountant`, **When** xem tồn kho bất kỳ kho nào, **Then** hệ thống cho phép truy cập và trả `200 OK`.

- **US-20 (Quản lý / Kế toán — Xem báo cáo tồn kho & lịch sử nhập/xuất bằng Dapper)**:
  - *Là* `Manager` hoặc `Accountant`, *tôi muốn* xem báo cáo tổng hợp tồn kho và lịch sử nhập/xuất theo khoảng thời gian, kho và từ khóa, *để* đối soát số liệu nhanh chóng và an toàn.
  - **Tiêu chí nghiệm thu (Given–When–Then)**:
    1. **Given** `Manager` hoặc `Accountant` gọi endpoint báo cáo trên `InventoryController` với bộ lọc (`warehouseId`, `fromDate`, `toDate`, `keyword`, `pageNumber`, `pageSize`), **When** hệ thống thực thi truy vấn **Dapper** với tham số hóa (`@Keyword`, `@WarehouseId`,...) và sort whitelist, **Then** hệ thống trả `200 OK` với dữ liệu báo cáo chính xác, không bị lỗi SQL Injection.
    2. **Given** client truyền chuỗi độc hại vào `keyword` hoặc giá trị lạ vào `sortBy`, **When** hệ thống xử lý, **Then** `keyword` được bind qua tham số SQL (`@Keyword`) và `sortBy` không nằm trong whitelist sẽ rơi về cột sắp xếp mặc định.
