# Sơ đồ lớp — StockHub (ĐT07)

```mermaid
classDiagram
    direction TB

    %% ================= ENUMS =================
    class UserRole {
        <<enumeration>>
        Staff
        Manager
        Accountant
    }

    class VoucherType {
        <<enumeration>>
        Import
        Export
    }

    class VoucherStatus {
        <<enumeration>>
        Draft
        PendingApproval
        Approved
        Rejected
    }

    %% ================= DOMAIN ENTITIES (9 BẢNG) =================
    class User {
        +Guid Id
        +string Username
        +string Email
        +string FullName
        +string PasswordHash
        +UserRole Role
        +bool IsActive
        +DateTime CreatedAt
        +DateTime? UpdatedAt
        -User()
        +Create(username, email, fullName, passwordHash, role)$ User
        +ChangeRole(newRole) void
        +UpdatePasswordHash(newPasswordHash) void
        +SetActive(isActive) void
    }

    class RefreshToken {
        +Guid Id
        +Guid UserId
        +string TokenHash
        +DateTime ExpiresAt
        +bool IsRevoked
        +DateTime CreatedAt
        +DateTime? RevokedAt
        +string? ReplacedByTokenHash
        -RefreshToken()
        +Create(userId, tokenHash, expiresAt)$ RefreshToken
        +IsActive(utcNow) bool
        +Revoke(utcNow, replacedByTokenHash) void
    }

    class Warehouse {
        +Guid Id
        +string Code
        +string Name
        +string Address
        +bool IsActive
        +DateTime CreatedAt
        +DateTime? UpdatedAt
        -Warehouse()
        +Create(code, name, address)$ Warehouse
        +Update(name, address) void
        +SetActive(isActive) void
    }

    class UserWarehouse {
        +Guid UserId
        +Guid WarehouseId
        +DateTime AssignedAt
        -UserWarehouse()
        +Create(userId, warehouseId)$ UserWarehouse
    }

    class Product {
        +Guid Id
        +string Sku
        +string Name
        +string Unit
        +decimal UnitPrice
        +bool IsActive
        +DateTime CreatedAt
        +DateTime? UpdatedAt
        -Product()
        +Create(sku, name, unit, unitPrice)$ Product
        +Update(name, unit, unitPrice) void
        +SetActive(isActive) void
    }

    class WarehouseStock {
        +Guid Id
        +Guid WarehouseId
        +Guid ProductId
        +int Quantity
        +uint Version
        +DateTime UpdatedAt
        -WarehouseStock()
        +Create(warehouseId, productId, initialQuantity)$ WarehouseStock
        +Increase(quantity) void
        +Decrease(quantity) void
    }

    class StockVoucher {
        +Guid Id
        +string VoucherCode
        +Guid WarehouseId
        +VoucherType Type
        +VoucherStatus Status
        +string? Note
        +string? RejectionReason
        +Guid CreatedBy
        +DateTime CreatedAt
        +DateTime? UpdatedAt
        +Guid? ApprovedBy
        +DateTime? ApprovedAt
        +uint Version
        -StockVoucher()
        +Create(voucherCode, warehouseId, type, createdBy, note)$ StockVoucher
        +AddItem(productId, quantity) void
        +UpdateNote(note) void
        +ClearItems() void
        +SubmitForApproval() void
        +Approve(approvedBy, utcNow) void
        +Reject(rejectedBy, reason, utcNow) void
    }

    class StockVoucherItem {
        +Guid Id
        +Guid StockVoucherId
        +Guid ProductId
        +int Quantity
        -StockVoucherItem()
        +Create(stockVoucherId, productId, quantity)$ StockVoucherItem
        +UpdateQuantity(newQuantity) void
    }

    class ApprovalToken {
        +Guid Id
        +Guid StockVoucherId
        +string TokenHash
        +string AccountantEmail
        +DateTime ExpiresAt
        +bool IsUsed
        +DateTime? UsedAt
        +DateTime CreatedAt
        -ApprovalToken()
        +Create(stockVoucherId, tokenHash, accountantEmail, expiresAt)$ ApprovalToken
        +IsValid(utcNow) bool
        +MarkAsUsed(utcNow) void
    }

    %% ================= RELATIONSHIPS =================
    %% Enum associations
    User --> UserRole
    StockVoucher --> VoucherType
    StockVoucher --> VoucherStatus

    %% 1-N: User -> RefreshTokens
    User "1" --> "0..*" RefreshToken : owns >

    %% N-N: User <-> Warehouse (thông qua UserWarehouse)
    User "1" --> "0..*" UserWarehouse : assigned >
    Warehouse "1" --> "0..*" UserWarehouse : accessible by >

    %% N-N: Warehouse <-> Product (thông qua WarehouseStock - Tồn kho)
    Warehouse "1" --> "0..*" WarehouseStock : holds >
    Product "1" --> "0..*" WarehouseStock : stored in >

    %% 1-N: Warehouse -> StockVouchers
    Warehouse "1" --> "0..*" StockVoucher : belongs to >

    %% 1-N: User -> StockVouchers (Người tạo & Người duyệt)
    User "1" --> "0..*" StockVoucher : creates (CreatedBy) >
    User "0..1" --> "0..*" StockVoucher : approves (ApprovedBy) >

    %% 1-N: StockVoucher -> StockVoucherItems
    StockVoucher "1" *-- "1..*" StockVoucherItem : contains >

    %% 1-N: Product -> StockVoucherItems
    Product "1" --> "0..*" StockVoucherItem : referenced in >

    %% 1-N: StockVoucher -> ApprovalTokens
    StockVoucher "1" --> "0..*" ApprovalToken : generates >
```
