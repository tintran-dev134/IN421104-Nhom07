namespace StockHub.Domain.Enums;

/// <summary>
/// Vai trò người dùng trong hệ thống StockHub (RBAC 3 role).
/// </summary>
public enum UserRole
{
    Staff = 1,
    Manager = 2,
    Accountant = 3
}

/// <summary>
/// Loại phiếu kho (Nhập hoặc Xuất).
/// </summary>
public enum VoucherType
{
    Import = 1,
    Export = 2
}

/// <summary>
/// Trạng thái vòng đời của phiếu kho.
/// </summary>
public enum VoucherStatus
{
    Draft = 1,
    PendingApproval = 2,
    Approved = 3,
    Rejected = 4
}
