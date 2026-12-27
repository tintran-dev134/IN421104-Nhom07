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

        // Mật khẩu mặc định cho các tài khoản mẫu: StockHub@123
        var manager = User.Create(
            "thanhtin",
            "thanhtin@stockhub.local",
            "Thanh Tín",
            hasher.Hash("StockHub@123"),
            UserRole.Manager);

        var accountant = User.Create(
            "thanhduy",
            "thanhduy@stockhub.local",
            "Thanh Duy",
            hasher.Hash("StockHub@123"),
            UserRole.Accountant);

        var staffPhu = User.Create(
            "dacphu",
            "dacphu@stockhub.local",
            "Đắc Phú",
            hasher.Hash("StockHub@123"),
            UserRole.Staff);

        var staffBao = User.Create(
            "quocbao",
            "quocbao@stockhub.local",
            "Quốc Bảo",
            hasher.Hash("StockHub@123"),
            UserRole.Staff);

        // 4 kho hàng mẫu
        var warehouseHcm = Warehouse.Create(
            "WH-HCM-01",
            "Kho TP.HCM",
            "218-220 Trần Quang Khải, P. Tân Định, Q.1, TP. HCM");

        var warehouseDt = Warehouse.Create(
            "WH-DT-01",
            "Kho Đồng Tháp",
            "81 Nguyễn Huệ, P.1, TP. Cao Lãnh, Đồng Tháp");

        var warehouseAg = Warehouse.Create(
            "WH-AG-01",
            "Kho An Giang",
            "1393 Trần Hưng Đạo, P. Mỹ Long, TP. Long Xuyên, An Giang");

        var warehouseHn = Warehouse.Create(
            "WH-HN-01",
            "Kho Hà Nội",
            "35 Ngô Chi Lan, Tổ 2, Sóc Sơn, Thành Phố Hà Nội");

        var warehouses = new[] { warehouseHcm, warehouseDt, warehouseAg, warehouseHn };

        // Phân quyền kho cho từng Thủ kho
        var userWarehouses = new[]
        {
            UserWarehouse.Create(staffPhu.Id, warehouseHcm.Id),
            UserWarehouse.Create(staffPhu.Id, warehouseDt.Id),
            UserWarehouse.Create(staffBao.Id, warehouseAg.Id),
            UserWarehouse.Create(staffBao.Id, warehouseHn.Id)
        };

        // 40 mẫu laptop từ 8 hãng (mỗi hãng 5 máy) theo danh mục CellphoneS
        var products = new[]
        {
            // 1. MacBook (Apple)
            Product.Create("SKU-MAC-001", "MacBook Air M2 13 inch 8GB/256GB", "Chiếc", 22_990_000m),
            Product.Create("SKU-MAC-002", "MacBook Air M3 13 inch 16GB/256GB", "Chiếc", 27_490_000m),
            Product.Create("SKU-MAC-003", "MacBook Air M3 15 inch 16GB/512GB", "Chiếc", 34_990_000m),
            Product.Create("SKU-MAC-004", "MacBook Pro 14 inch M4 16GB/512GB", "Chiếc", 39_990_000m),
            Product.Create("SKU-MAC-005", "MacBook Pro 16 inch M4 Pro 24GB/512GB", "Chiếc", 64_990_000m),

            // 2. ASUS
            Product.Create("SKU-ASU-001", "ASUS Vivobook 15 X1504ZA i5-1235U/16GB/512GB", "Chiếc", 14_490_000m),
            Product.Create("SKU-ASU-002", "ASUS Vivobook Go 14 E1404FA R5-7520U/16GB/512GB", "Chiếc", 12_990_000m),
            Product.Create("SKU-ASU-003", "ASUS Zenbook 14 OLED UX3405MA Ultra 5/16GB/512GB", "Chiếc", 26_990_000m),
            Product.Create("SKU-ASU-004", "ASUS TUF Gaming A15 FA506NF R5-7535HS/RTX 2050", "Chiếc", 16_990_000m),
            Product.Create("SKU-ASU-005", "ASUS ROG Strix G16 G614JU i7-13650HX/RTX 4050", "Chiếc", 33_990_000m),

            // 3. Lenovo
            Product.Create("SKU-LEN-001", "Lenovo IdeaPad Slim 3 15IAH8 i5-12450H/16GB/512GB", "Chiếc", 14_990_000m),
            Product.Create("SKU-LEN-002", "Lenovo IdeaPad Slim 5 14IMH9 Ultra 5/16GB/512GB", "Chiếc", 21_490_000m),
            Product.Create("SKU-LEN-003", "Lenovo ThinkPad E14 Gen 5 i5-1335U/16GB/512GB", "Chiếc", 20_990_000m),
            Product.Create("SKU-LEN-004", "Lenovo LOQ 15IAX9 i5-12450HX/16GB/RTX 3050", "Chiếc", 20_490_000m),
            Product.Create("SKU-LEN-005", "Lenovo Legion 5 16IRX9 i7-14650HX/16GB/RTX 4060", "Chiếc", 38_990_000m),

            // 4. MSI
            Product.Create("SKU-MSI-001", "MSI Modern 14 C12MO i5-1235U/16GB/512GB", "Chiếc", 12_790_000m),
            Product.Create("SKU-MSI-002", "MSI Thin 15 B12UCX i5-12450H/16GB/RTX 2050", "Chiếc", 16_490_000m),
            Product.Create("SKU-MSI-003", "MSI Cyborg 15 A12UC i5-12450H/16GB/RTX 3050", "Chiếc", 19_490_000m),
            Product.Create("SKU-MSI-004", "MSI Katana 15 B13UDXK i7-13620H/16GB/RTX 3050", "Chiếc", 24_990_000m),
            Product.Create("SKU-MSI-005", "MSI Crosshair 16 HX D14VFKG i7-14700HX/RTX 4060", "Chiếc", 39_490_000m),

            // 5. Acer
            Product.Create("SKU-ACE-001", "Acer Aspire 3 A315-59 i5-1235U/8GB/512GB", "Chiếc", 11_990_000m),
            Product.Create("SKU-ACE-002", "Acer Aspire Lite 14 AL14-51M i5-1235U/16GB/512GB", "Chiếc", 12_990_000m),
            Product.Create("SKU-ACE-003", "Acer Swift Go 14 AI SFG14 Ultra 5/16GB/512GB", "Chiếc", 23_490_000m),
            Product.Create("SKU-ACE-004", "Acer Gaming Nitro V 15 ANV15-51 i5-13420H/RTX 3050", "Chiếc", 19_990_000m),
            Product.Create("SKU-ACE-005", "Acer Predator Helios Neo 16 i7-14700HX/RTX 4060", "Chiếc", 36_990_000m),

            // 6. HP
            Product.Create("SKU-HP-001", "HP 15-fd0234TU i5-1334U/16GB/512GB", "Chiếc", 15_490_000m),
            Product.Create("SKU-HP-002", "HP Pavilion 15-eg3093TU i5-1335U/16GB/512GB", "Chiếc", 17_990_000m),
            Product.Create("SKU-HP-003", "HP Envy x360 14-fa0047AU R5-8640HS/16GB/512GB", "Chiếc", 25_490_000m),
            Product.Create("SKU-HP-004", "HP Victus 15-fa1139TX i5-12450H/16GB/RTX 2050", "Chiếc", 17_490_000m),
            Product.Create("SKU-HP-005", "HP OMEN 16-wf1131TX i7-14700HX/32GB/RTX 4060", "Chiếc", 42_990_000m),

            // 7. Dell
            Product.Create("SKU-DEL-001", "Dell Inspiron 15 3520 i5-1235U/16GB/512GB", "Chiếc", 15_290_000m),
            Product.Create("SKU-DEL-002", "Dell Vostro 15 3530 i5-1334U/16GB/512GB", "Chiếc", 16_990_000m),
            Product.Create("SKU-DEL-003", "Dell Latitude 3540 i5-1335U/16GB/512GB", "Chiếc", 19_990_000m),
            Product.Create("SKU-DEL-004", "Dell XPS 13 9340 Ultra 7/16GB/1TB", "Chiếc", 44_990_000m),
            Product.Create("SKU-DEL-005", "Dell Gaming G15 5530 i7-13650HX/16GB/RTX 4060", "Chiếc", 32_990_000m),

            // 8. GIGABYTE
            Product.Create("SKU-GIG-001", "GIGABYTE G5 MF5 i5-13500H/16GB/RTX 4050", "Chiếc", 21_990_000m),
            Product.Create("SKU-GIG-002", "GIGABYTE G5 KF5 i5-13500H/16GB/RTX 4060", "Chiếc", 25_490_000m),
            Product.Create("SKU-GIG-003", "GIGABYTE G6 MF i7-13620H/16GB/RTX 4050", "Chiếc", 24_990_000m),
            Product.Create("SKU-GIG-004", "GIGABYTE G6X 9KG i7-13650HX/16GB/RTX 4060", "Chiếc", 29_990_000m),
            Product.Create("SKU-GIG-005", "GIGABYTE AORUS 16X ASG i7-14650HX/32GB/RTX 4070", "Chiếc", 48_990_000m)
        };

        // Phân bổ tồn kho mẫu cho cả 4 kho
        var stocks = new List<WarehouseStock>();
        for (var i = 0; i < products.Length; i++)
        {
            var primaryWarehouse = warehouses[i % warehouses.Length];
            var secondaryWarehouse = warehouses[(i + 1) % warehouses.Length];

            stocks.Add(WarehouseStock.Create(primaryWarehouse.Id, products[i].Id, 10 + (i % 15)));
            stocks.Add(WarehouseStock.Create(secondaryWarehouse.Id, products[i].Id, 5 + (i % 10)));
        }

        // 1. Phiếu nhập đã duyệt (Kho TP.HCM - Đắc Phú tạo, Thanh Duy duyệt)
        var approvedImportVoucher = StockVoucher.Create(
            "PN-20261227-0001",
            warehouseHcm.Id,
            VoucherType.Import,
            staffPhu.Id,
            "Nhập lô MacBook và ASUS đầu kỳ tại Kho TP.HCM");
        approvedImportVoucher.AddItem(products[0].Id, 10);
        approvedImportVoucher.AddItem(products[5].Id, 12);
        approvedImportVoucher.SubmitForApproval();
        approvedImportVoucher.Approve(accountant.Id, now.AddHours(-3));

        // 2. Phiếu nhập đang chờ duyệt (Kho Hà Nội - Quốc Bảo tạo)
        var pendingImportVoucher = StockVoucher.Create(
            "PN-20261227-0002",
            warehouseHn.Id,
            VoucherType.Import,
            staffBao.Id,
            "Nhập bổ sung laptop Lenovo và Dell tại Kho Hà Nội");
        pendingImportVoucher.AddItem(products[10].Id, 8);
        pendingImportVoucher.AddItem(products[30].Id, 6);
        pendingImportVoucher.SubmitForApproval();

        var sampleTokenHash = ComputeSha256Hex("stockhub-dev-approval-token");
        var approvalToken = ApprovalToken.Create(
            pendingImportVoucher.Id,
            sampleTokenHash,
            accountant.Email,
            now.AddHours(24));

        // 3. Phiếu xuất nháp (Kho Đồng Tháp - Đắc Phú tạo)
        var draftExportVoucher = StockVoucher.Create(
            "PX-20261227-0001",
            warehouseDt.Id,
            VoucherType.Export,
            staffPhu.Id,
            "Xuất máy mẫu trưng bày showroom Đồng Tháp");
        draftExportVoucher.AddItem(products[15].Id, 3);
        draftExportVoucher.AddItem(products[20].Id, 2);

        await context.Users.AddRangeAsync(new[] { manager, accountant, staffPhu, staffBao }, cancellationToken);
        await context.Warehouses.AddRangeAsync(warehouses, cancellationToken);
        await context.UserWarehouses.AddRangeAsync(userWarehouses, cancellationToken);
        await context.Products.AddRangeAsync(products, cancellationToken);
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
