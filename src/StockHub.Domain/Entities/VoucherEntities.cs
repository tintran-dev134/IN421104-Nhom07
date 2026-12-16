using StockHub.Domain.Enums;

namespace StockHub.Domain.Entities;

/// <summary>
/// Thực thể Phiếu nhập / xuất kho.
/// </summary>
public sealed class StockVoucher
{
    private readonly List<StockVoucherItem> _items = new();
    private readonly List<ApprovalToken> _approvalTokens = new();

    public Guid Id { get; private set; }
    public string VoucherCode { get; private set; } = null!;
    public Guid WarehouseId { get; private set; }
    public VoucherType Type { get; private set; }
    public VoucherStatus Status { get; private set; }
    public string? Note { get; private set; }
    public string? RejectionReason { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public uint Version { get; private set; }

    public Warehouse Warehouse { get; private set; } = null!;
    public User Creator { get; private set; } = null!;
    public User? Approver { get; private set; }
    public IReadOnlyCollection<StockVoucherItem> Items => _items.AsReadOnly();
    public IReadOnlyCollection<ApprovalToken> ApprovalTokens => _approvalTokens.AsReadOnly();

    private StockVoucher() { }

    /// <summary>
    /// Tạo mới phiếu nhập/xuất kho ở trạng thái Draft.
    /// </summary>
    public static StockVoucher Create(
        string voucherCode,
        Guid warehouseId,
        VoucherType type,
        Guid createdBy,
        string? note = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(voucherCode);

        if (warehouseId == Guid.Empty)
        {
            throw new ArgumentException("WarehouseId cannot be empty.", nameof(warehouseId));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), "Invalid voucher type.");
        }

        if (createdBy == Guid.Empty)
        {
            throw new ArgumentException("CreatedBy cannot be empty.", nameof(createdBy));
        }

        return new StockVoucher
        {
            Id = Guid.NewGuid(),
            VoucherCode = voucherCode.Trim().ToUpperInvariant(),
            WarehouseId = warehouseId,
            Type = type,
            Status = VoucherStatus.Draft,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Thêm mặt hàng vào phiếu (chỉ cho phép khi phiếu ở trạng thái Draft).
    /// </summary>
    public void AddItem(Guid productId, int quantity)
    {
        EnsureDraftStatus();

        if (productId == Guid.Empty)
        {
            throw new ArgumentException("ProductId cannot be empty.", nameof(productId));
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than 0.");
        }

        var existingItem = _items.FirstOrDefault(i => i.ProductId == productId);
        if (existingItem is not null)
        {
            existingItem.UpdateQuantity(checked(existingItem.Quantity + quantity));
        }
        else
        {
            _items.Add(StockVoucherItem.Create(Id, productId, quantity));
        }

        UpdatedAt = DateTime.UtcNow;
    }

    public void UpdateNote(string? note)
    {
        EnsureDraftStatus();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void ClearItems()
    {
        EnsureDraftStatus();
        _items.Clear();
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Chuyển phiếu từ Draft sang PendingApproval khi đã có ít nhất 1 mặt hàng.
    /// </summary>
    public void SubmitForApproval()
    {
        if (Status != VoucherStatus.Draft)
        {
            throw new InvalidOperationException(
                $"Only Draft vouchers can be submitted for approval. Current status: {Status}.");
        }

        if (_items.Count == 0)
        {
            throw new InvalidOperationException("Cannot submit an empty voucher without any items.");
        }

        Status = VoucherStatus.PendingApproval;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Duyệt phiếu (chỉ hợp lệ khi đang PendingApproval).
    /// </summary>
    public void Approve(Guid approvedBy, DateTime utcNow)
    {
        if (Status != VoucherStatus.PendingApproval)
        {
            throw new InvalidOperationException(
                $"Only PendingApproval vouchers can be approved. Current status: {Status}.");
        }

        if (approvedBy == Guid.Empty)
        {
            throw new ArgumentException("ApprovedBy cannot be empty.", nameof(approvedBy));
        }

        Status = VoucherStatus.Approved;
        ApprovedBy = approvedBy;
        ApprovedAt = utcNow;
        UpdatedAt = utcNow;
    }

    /// <summary>
    /// Từ chối phiếu kèm lý do (chỉ hợp lệ khi đang PendingApproval).
    /// </summary>
    public void Reject(Guid rejectedBy, string reason, DateTime utcNow)
    {
        if (Status != VoucherStatus.PendingApproval)
        {
            throw new InvalidOperationException(
                $"Only PendingApproval vouchers can be rejected. Current status: {Status}.");
        }

        if (rejectedBy == Guid.Empty)
        {
            throw new ArgumentException("RejectedBy cannot be empty.", nameof(rejectedBy));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        Status = VoucherStatus.Rejected;
        ApprovedBy = rejectedBy;
        ApprovedAt = utcNow;
        RejectionReason = reason.Trim();
        UpdatedAt = utcNow;
    }

    private void EnsureDraftStatus()
    {
        if (Status != VoucherStatus.Draft)
        {
            throw new InvalidOperationException(
                $"Cannot modify voucher when status is {Status}. Only Draft vouchers can be modified.");
        }
    }
}

/// <summary>
/// Chi tiết mặt hàng trong phiếu nhập/xuất kho.
/// </summary>
public sealed class StockVoucherItem
{
    public Guid Id { get; private set; }
    public Guid StockVoucherId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }

    public StockVoucher StockVoucher { get; private set; } = null!;
    public Product Product { get; private set; } = null!;

    private StockVoucherItem() { }

    /// <summary>
    /// Tạo dòng chi tiết phiếu với số lượng lớn hơn 0.
    /// </summary>
    public static StockVoucherItem Create(Guid stockVoucherId, Guid productId, int quantity)
    {
        if (stockVoucherId == Guid.Empty)
        {
            throw new ArgumentException("StockVoucherId cannot be empty.", nameof(stockVoucherId));
        }

        if (productId == Guid.Empty)
        {
            throw new ArgumentException("ProductId cannot be empty.", nameof(productId));
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than 0.");
        }

        return new StockVoucherItem
        {
            Id = Guid.NewGuid(),
            StockVoucherId = stockVoucherId,
            ProductId = productId,
            Quantity = quantity
        };
    }

    public void UpdateQuantity(int newQuantity)
    {
        if (newQuantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newQuantity), "Quantity must be greater than 0.");
        }

        Quantity = newQuantity;
    }
}

/// <summary>
/// Token duyệt phiếu một lần (lưu SHA-256 hash, hạn 24h, vô hiệu hóa sau 1 lần dùng).
/// </summary>
public sealed class ApprovalToken
{
    public Guid Id { get; private set; }
    public Guid StockVoucherId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public string AccountantEmail { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }
    public bool IsUsed { get; private set; }
    public DateTime? UsedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public StockVoucher StockVoucher { get; private set; } = null!;

    private ApprovalToken() { }

    /// <summary>
    /// Tạo ApprovalToken mới với TokenHash SHA-256 và thời điểm hết hạn hợp lệ.
    /// </summary>
    public static ApprovalToken Create(
        Guid stockVoucherId,
        string tokenHash,
        string accountantEmail,
        DateTime expiresAt)
    {
        if (stockVoucherId == Guid.Empty)
        {
            throw new ArgumentException("StockVoucherId cannot be empty.", nameof(stockVoucherId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(accountantEmail);

        var now = DateTime.UtcNow;
        if (expiresAt <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(expiresAt), "ExpiresAt must be in the future.");
        }

        return new ApprovalToken
        {
            Id = Guid.NewGuid(),
            StockVoucherId = stockVoucherId,
            TokenHash = tokenHash.Trim(),
            AccountantEmail = accountantEmail.Trim().ToLowerInvariant(),
            ExpiresAt = expiresAt,
            IsUsed = false,
            CreatedAt = now
        };
    }

    public bool IsValid(DateTime utcNow) => !IsUsed && ExpiresAt > utcNow;

    /// <summary>
    /// Đánh dấu token đã sử dụng một lần; ném lỗi nếu đã dùng hoặc hết hạn.
    /// </summary>
    public void MarkAsUsed(DateTime utcNow)
    {
        if (IsUsed)
        {
            throw new InvalidOperationException("Approval token has already been used.");
        }

        if (ExpiresAt <= utcNow)
        {
            throw new InvalidOperationException("Approval token has expired.");
        }

        IsUsed = true;
        UsedAt = utcNow;
    }
}
