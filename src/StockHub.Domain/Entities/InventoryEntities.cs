namespace StockHub.Domain.Entities;

/// <summary>
/// Thực thể Kho hàng.
/// </summary>
public sealed class Warehouse
{
    private readonly List<WarehouseStock> _stocks = new();
    private readonly List<UserWarehouse> _userWarehouses = new();
    private readonly List<StockVoucher> _vouchers = new();

    public Guid Id { get; private set; }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public IReadOnlyCollection<WarehouseStock> Stocks => _stocks.AsReadOnly();
    public IReadOnlyCollection<UserWarehouse> UserWarehouses => _userWarehouses.AsReadOnly();
    public IReadOnlyCollection<StockVoucher> Vouchers => _vouchers.AsReadOnly();

    private Warehouse() { }

    /// <summary>
    /// Tạo mới kho hàng với mã kho duy nhất.
    /// </summary>
    public static Warehouse Create(string code, string name, string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        return new Warehouse
        {
            Id = Guid.NewGuid(),
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Address = address.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Update(string name, string address)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        Name = name.Trim();
        Address = address.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        UpdatedAt = DateTime.UtcNow;
    }
}

/// <summary>
/// Thực thể Sản phẩm / Mặt hàng trong kho.
/// </summary>
public sealed class Product
{
    private readonly List<WarehouseStock> _warehouseStocks = new();

    public Guid Id { get; private set; }
    public string Sku { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Unit { get; private set; } = null!;
    public decimal UnitPrice { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public IReadOnlyCollection<WarehouseStock> WarehouseStocks => _warehouseStocks.AsReadOnly();

    private Product() { }

    /// <summary>
    /// Tạo mới mặt hàng với SKU duy nhất và đơn giá không âm.
    /// </summary>
    public static Product Create(string sku, string name, string unit, decimal unitPrice = 0m)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);

        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "UnitPrice cannot be negative.");
        }

        return new Product
        {
            Id = Guid.NewGuid(),
            Sku = sku.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Unit = unit.Trim(),
            UnitPrice = unitPrice,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void Update(string name, string unit, decimal unitPrice)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);

        if (unitPrice < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "UnitPrice cannot be negative.");
        }

        Name = name.Trim();
        Unit = unit.Trim();
        UnitPrice = unitPrice;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        UpdatedAt = DateTime.UtcNow;
    }
}

/// <summary>
/// Thực thể Tồn kho theo từng cặp (WarehouseId, ProductId), sử dụng xmin chống xung đột đồng thời.
/// </summary>
public sealed class WarehouseStock
{
    public Guid Id { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public uint Version { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public Warehouse Warehouse { get; private set; } = null!;
    public Product Product { get; private set; } = null!;

    private WarehouseStock() { }

    /// <summary>
    /// Khởi tạo bản ghi tồn kho với số lượng ban đầu không âm (>= 0).
    /// </summary>
    public static WarehouseStock Create(Guid warehouseId, Guid productId, int initialQuantity = 0)
    {
        if (warehouseId == Guid.Empty)
        {
            throw new ArgumentException("WarehouseId cannot be empty.", nameof(warehouseId));
        }

        if (productId == Guid.Empty)
        {
            throw new ArgumentException("ProductId cannot be empty.", nameof(productId));
        }

        if (initialQuantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialQuantity), "Initial quantity cannot be negative.");
        }

        return new WarehouseStock
        {
            Id = Guid.NewGuid(),
            WarehouseId = warehouseId,
            ProductId = productId,
            Quantity = initialQuantity,
            UpdatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Tăng số lượng tồn kho khi duyệt phiếu nhập.
    /// </summary>
    public void Increase(int quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Increase quantity must be greater than 0.");
        }

        Quantity = checked(Quantity + quantity);
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Giảm số lượng tồn kho khi duyệt phiếu xuất; không cho phép tồn kho âm.
    /// </summary>
    public void Decrease(int quantity)
    {
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Decrease quantity must be greater than 0.");
        }

        if (Quantity < quantity)
        {
            throw new InvalidOperationException(
                $"Insufficient stock quantity. Available: {Quantity}, requested: {quantity}.");
        }

        Quantity -= quantity;
        UpdatedAt = DateTime.UtcNow;
    }
}
