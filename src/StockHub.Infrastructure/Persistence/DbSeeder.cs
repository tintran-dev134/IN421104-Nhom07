using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Infrastructure.Security;

namespace StockHub.Infrastructure.Persistence;

/// <summary>
/// Khởi tạo dữ liệu mẫu phục vụ phát triển và kiểm thử StockHub.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(
        StockHubDbContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var hasher = new Argon2PasswordHasher();

        if (await context.Users.AnyAsync(cancellationToken))
        {
            // Nâng cấp mật khẩu placeholder cũ (nếu DB đã được seed trước khi có T3.1) sang hash Argon2id thật
            var legacyUsers = await context.Users
                .Where(u => u.PasswordHash.Contains("$placeholder_"))
                .ToListAsync(cancellationToken);

            if (legacyUsers.Count > 0)
            {
                foreach (var legacyUser in legacyUsers)
                {
                    legacyUser.UpdatePasswordHash(hasher.Hash("StockHub@123"));
                }

                await context.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        var now = DateTime.UtcNow;

        // Mật khẩu dev mặc định cho 4 tài khoản mẫu: StockHub@123
        var manager = User.Create(
            "manager",
            "manager@stockhub.local",
            "Nguyễn Văn Quản Lý",
            hasher.Hash("StockHub@123"),
            UserRole.Manager);

        var staffHn = User.Create(
            "staff_hn",
            "staff.hn@stockhub.local",
            "Trần Thủ Kho Hà Nội",
            hasher.Hash("StockHub@123"),
            UserRole.Staff);

        var staffHcm = User.Create(
            "staff_hcm",
            "staff.hcm@stockhub.local",
            "Lê Thủ Kho TP.HCM",
            hasher.Hash("StockHub@123"),
            UserRole.Staff);

        var accountant = User.Create(
            "accountant",
            "accountant@stockhub.local",
            "Phạm Kế Toán",
            hasher.Hash("StockHub@123"),
            UserRole.Accountant);

        var warehouseHn = Warehouse.Create("WH-HN-01", "Kho Hà Nội", "KCN Bắc Thăng Long, Đông Anh, Hà Nội");
        var warehouseHcm = Warehouse.Create("WH-HCM-01", "Kho TP.HCM", "KCN Tân Bình, TP. Hồ Chí Minh");

        var userWarehouses = new[]
        {
            UserWarehouse.Create(staffHn.Id, warehouseHn.Id),
            UserWarehouse.Create(staffHcm.Id, warehouseHcm.Id)
        };

        var laptop = Product.Create("SKU-LAP-001", "Laptop Dell Latitude 5540", "Chiếc", 22_500_000m);
        var monitor = Product.Create("SKU-MON-002", "Màn hình LG 27 inch 4K", "Chiếc", 8_500_000m);
        var keyboard = Product.Create("SKU-KEY-003", "Bàn phím cơ Keychron K8", "Cái", 1_950_000m);
        var mouse = Product.Create("SKU-MOU-004", "Chuột Logitech MX Master 3S", "Cái", 2_450_000m);

        var stocks = new[]
        {
            WarehouseStock.Create(warehouseHn.Id, laptop.Id, 25),
            WarehouseStock.Create(warehouseHn.Id, monitor.Id, 40),
            WarehouseStock.Create(warehouseHcm.Id, keyboard.Id, 60),
            WarehouseStock.Create(warehouseHcm.Id, mouse.Id, 80)
        };

        // 1. Phiếu nhập đã duyệt
        var approvedImportVoucher = StockVoucher.Create(
            "PN-20261216-0001",
            warehouseHn.Id,
            VoucherType.Import,
            staffHn.Id,
            "Nhập lô thiết bị đầu kỳ kho Hà Nội");
        approvedImportVoucher.AddItem(laptop.Id, 25);
        approvedImportVoucher.AddItem(monitor.Id, 40);
        approvedImportVoucher.SubmitForApproval();
        approvedImportVoucher.Approve(accountant.Id, now.AddHours(-2));

        // 2. Phiếu nhập đang chờ duyệt kèm token mẫu
        var pendingImportVoucher = StockVoucher.Create(
            "PN-20261216-0002",
            warehouseHcm.Id,
            VoucherType.Import,
            staffHcm.Id,
            "Nhập bổ sung bàn phím và chuột");
        pendingImportVoucher.AddItem(keyboard.Id, 15);
        pendingImportVoucher.AddItem(mouse.Id, 20);
        pendingImportVoucher.SubmitForApproval();

        var sampleTokenHash = ComputeSha256Hex("stockhub-dev-approval-token");
        var approvalToken = ApprovalToken.Create(
            pendingImportVoucher.Id,
            sampleTokenHash,
            accountant.Email,
            now.AddHours(24));

        // 3. Phiếu xuất nháp (Draft)
        var draftExportVoucher = StockVoucher.Create(
            "PX-20261216-0001",
            warehouseHn.Id,
            VoucherType.Export,
            staffHn.Id,
            "Xuất thiết bị cho phòng kỹ thuật");
        draftExportVoucher.AddItem(laptop.Id, 5);

        await context.Users.AddRangeAsync(new[] { manager, staffHn, staffHcm, accountant }, cancellationToken);
        await context.Warehouses.AddRangeAsync(new[] { warehouseHn, warehouseHcm }, cancellationToken);
        await context.UserWarehouses.AddRangeAsync(userWarehouses, cancellationToken);
        await context.Products.AddRangeAsync(new[] { laptop, monitor, keyboard, mouse }, cancellationToken);
        await context.WarehouseStocks.AddRangeAsync(stocks, cancellationToken);
        await context.StockVouchers.AddRangeAsync(
            new[] { approvedImportVoucher, pendingImportVoucher, draftExportVoucher },
            cancellationToken);
        await context.ApprovalTokens.AddAsync(approvalToken, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }
}
