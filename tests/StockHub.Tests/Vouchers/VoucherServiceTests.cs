using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using StockHub.API.Controllers;
using StockHub.API.Middlewares;
using StockHub.Application.Common.Interfaces;
using StockHub.Application.Common.Pagination;
using StockHub.Application.Users.Services;
using StockHub.Application.Vouchers.DTOs;
using StockHub.Application.Vouchers.Services;
using StockHub.Domain.Entities;
using StockHub.Domain.Enums;
using StockHub.Domain.Exceptions;

namespace StockHub.Tests.Vouchers;

public sealed class VoucherServiceTests
{
    [Fact]
    public async Task CreateAsync_StaffWithAssignedWarehouse_CreatesDraftVoucherWithItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        var request = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            "  Nhập hàng đầu tuần  ",
            [
                new VoucherItemRequest(product1.Id, 10),
                new VoucherItemRequest(product2.Id, 5)
            ]);

        // Act
        var result = await service.CreateAsync(request);

        // Assert
        Assert.Equal(VoucherStatus.Draft, result.Status);
        Assert.Equal(VoucherType.Import, result.Type);
        Assert.Equal(warehouseA.Id, result.WarehouseId);
        Assert.Equal(staffA.Id, result.CreatedBy);
        Assert.Equal("Nhập hàng đầu tuần", result.Note);
        Assert.Equal(2, result.Items.Count);
        Assert.Single(uow.Vouchers);
        Assert.Equal(2, uow.VoucherItems.Count);
    }

    [Fact]
    public async Task CreateAsync_StaffUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        var request = new CreateVoucherRequest(
            warehouseB.Id,
            VoucherType.Import,
            "IDOR attempt",
            [new VoucherItemRequest(product1.Id, 3)]);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateAsync(request));
        Assert.Empty(uow.Vouchers);
    }

    [Fact]
    public async Task GetByIdAsync_StaffAccessingVoucherInUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id, "Kho B");
        uow.Vouchers.Add(voucherInB);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucherInB.Id, product1.Id, 4));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByIdAsync(voucherInB.Id));
    }

    [Fact]
    public async Task GetVouchersAsync_StaffWithoutWarehouseFilter_ReturnsOnlyAssignedWarehousesAndPaginates()
    {
        // Arrange
        var (uow, warehouseA, warehouseB, product1, _, staffA, staffB) = SeedTestData();

        var vA1 = StockVoucher.Create("PN-A-001", warehouseA.Id, VoucherType.Import, staffA.Id);
        var vA2 = StockVoucher.Create("PX-A-002", warehouseA.Id, VoucherType.Export, staffA.Id);
        var vB1 = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.AddRange([vA1, vA2, vB1]);
        uow.VoucherItems.Add(StockVoucherItem.Create(vA1.Id, product1.Id, 2));
        uow.VoucherItems.Add(StockVoucherItem.Create(vA2.Id, product1.Id, 1));
        uow.VoucherItems.Add(StockVoucherItem.Create(vB1.Id, product1.Id, 5));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var query = new VoucherQuery { PageNumber = 1, PageSize = 1, SortBy = "vouchercode" };

        // Act
        var page = await service.GetVouchersAsync(query);

        // Assert
        Assert.Equal(2, page.TotalCount);
        Assert.Single(page.Items);
        Assert.All(page.Items, item => Assert.Equal(warehouseA.Id, item.WarehouseId));
    }

    [Fact]
    public async Task GetVouchersAsync_StaffFilteringUnassignedWarehouse_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, _, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetVouchersAsync(new VoucherQuery { WarehouseId = warehouseB.Id }));
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Accountant)]
    public async Task GetVouchersAsync_ManagerOrAccountant_CanViewAllWarehouses(UserRole role)
    {
        // Arrange
        var (uow, warehouseA, warehouseB, _, _, staffA, staffB) = SeedTestData();
        uow.Vouchers.Add(StockVoucher.Create("PN-A-001", warehouseA.Id, VoucherType.Import, staffA.Id));
        uow.Vouchers.Add(StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id));

        var service = CreateVoucherService(uow, Guid.NewGuid(), role);

        // Act
        var page = await service.GetVouchersAsync(new VoucherQuery());

        // Assert
        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public async Task UpdateAsync_DraftVoucher_UpdatesNoteAndItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-DRAFT-01", warehouseA.Id, VoucherType.Import, staffA.Id, "Old note");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucher.Id, product1.Id, 2));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var updateRequest = new UpdateVoucherRequest(
            "Updated note",
            [new VoucherItemRequest(product2.Id, 9)]);

        // Act
        var updated = await service.UpdateAsync(voucher.Id, updateRequest);

        // Assert
        Assert.Equal("Updated note", updated.Note);
        Assert.Single(updated.Items);
        Assert.Equal(product2.Id, updated.Items[0].ProductId);
        Assert.Equal(9, updated.Items[0].Quantity);
        Assert.Single(uow.VoucherItems);
    }

    [Fact]
    public async Task UpdateAsync_StaffModifyingUnassignedWarehouseVoucher_ThrowsForbiddenIdor()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-001", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.Add(voucherInB);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.UpdateAsync(voucherInB.Id, new UpdateVoucherRequest("Hack", [new VoucherItemRequest(product1.Id, 1)])));
    }

    [Fact]
    public async Task DeleteAsync_DraftVoucher_RemovesVoucherAndItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-DRAFT-DEL", warehouseA.Id, VoucherType.Import, staffA.Id);
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucher.Id, product1.Id, 3));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act
        await service.DeleteAsync(voucher.Id);

        // Assert
        Assert.Empty(uow.Vouchers);
        Assert.Empty(uow.VoucherItems);
    }

    [Fact]
    public async Task UpdateAsync_ApprovedVoucher_ThrowsConflictAndPreservesData()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var voucher = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Original note");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync(
                voucher.Id,
                new UpdateVoucherRequest("Tampered note", [new VoucherItemRequest(product2.Id, 99)])));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("Original note", voucher.Note);
        Assert.Equal(VoucherStatus.Approved, voucher.Status);
        Assert.Single(uow.VoucherItems);
        Assert.Equal(product1.Id, uow.VoucherItems[0].ProductId);
    }

    [Fact]
    public async Task DeleteAsync_ApprovedVoucher_ThrowsConflictAndPreservesData()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Locked");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(voucher.Id));

        Assert.Equal(409, ex.StatusCode);
        Assert.Single(uow.Vouchers);
        Assert.Single(uow.VoucherItems);
    }

    [Fact]
    public async Task VouchersController_PutAndDeleteApprovedVoucher_MappedTo409ProblemDetails()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Approved");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var controller = new VouchersController(service);
        var exceptionHandler = CreateExceptionHandler();

        // Act 1: PUT Approved -> ConflictException -> 409 ProblemDetails
        var putException = await Assert.ThrowsAsync<ConflictException>(() =>
            controller.Update(
                voucher.Id,
                new UpdateVoucherRequest("New", [new VoucherItemRequest(product1.Id, 5)]),
                CancellationToken.None));

        var putProblem = await ExecuteExceptionHandlerAsync(exceptionHandler, "PUT", $"/api/vouchers/{voucher.Id}", putException);

        // Assert 1
        Assert.Equal(409, putProblem.Status);
        Assert.Equal("Conflict", putProblem.Title);

        // Act 2: DELETE Approved -> ConflictException -> 409 ProblemDetails
        var deleteException = await Assert.ThrowsAsync<ConflictException>(() =>
            controller.Delete(voucher.Id, CancellationToken.None));

        var deleteProblem = await ExecuteExceptionHandlerAsync(exceptionHandler, "DELETE", $"/api/vouchers/{voucher.Id}", deleteException);

        // Assert 2
        Assert.Equal(409, deleteProblem.Status);
        Assert.Equal("Conflict", deleteProblem.Title);
    }

    [Fact]
    public async Task CreateAsync_ExportVoucherWithoutCode_GeneratesPxPrefixAndMapsResponse()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var request = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Export,
            "Xuất hàng",
            [new VoucherItemRequest(product1.Id, 4)]);

        // Act
        var result = await service.CreateAsync(request);

        // Assert
        Assert.StartsWith("PX-", result.VoucherCode);
        Assert.Equal(VoucherStatus.Draft, result.Status);
        Assert.Equal(VoucherType.Export, result.Type);
        Assert.Equal(warehouseA.Code, result.WarehouseCode);
        Assert.Equal(warehouseA.Name, result.WarehouseName);
        Assert.Equal(staffA.Username, result.CreatorUsername);
        var item = Assert.Single(result.Items);
        Assert.Equal(product1.Sku, item.ProductSku);
        Assert.Equal(product1.Name, item.ProductName);
        Assert.Equal(product1.Unit, item.Unit);
        Assert.Equal(4, item.Quantity);
    }

    [Fact]
    public async Task CreateAsync_WithCustomCode_TrimsAndUppercasesCode()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var request = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            null,
            [new VoucherItemRequest(product1.Id, 2)],
            "  pn-custom-01  ");

        // Act
        var result = await service.CreateAsync(request);

        // Assert
        Assert.Equal("PN-CUSTOM-01", result.VoucherCode);
    }

    [Fact]
    public async Task CreateAsync_DuplicateVoucherCode_ThrowsConflict()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        uow.Vouchers.Add(StockVoucher.Create("PN-DUP-01", warehouseA.Id, VoucherType.Import, staffA.Id));
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var request = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            null,
            [new VoucherItemRequest(product1.Id, 2)],
            "pn-dup-01");

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(request));
        Assert.Equal(409, ex.StatusCode);
        Assert.Single(uow.Vouchers);
    }

    [Fact]
    public async Task CreateAsync_InactiveWarehouse_ThrowsBadRequest()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        warehouseA.SetActive(false);
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var request = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            null,
            [new VoucherItemRequest(product1.Id, 2)]);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(request));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_EmptyOrInvalidItems_ThrowsBadRequest()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        var emptyItems = new CreateVoucherRequest(warehouseA.Id, VoucherType.Import, null, []);
        var zeroQty = new CreateVoucherRequest(warehouseA.Id, VoucherType.Import, null, [new VoucherItemRequest(product1.Id, 0)]);
        var duplicateProduct = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            null,
            [new VoucherItemRequest(product1.Id, 1), new VoucherItemRequest(product1.Id, 2)]);

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(emptyItems));
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(zeroQty));
        await Assert.ThrowsAsync<BadRequestException>(() => service.CreateAsync(duplicateProduct));
    }

    [Fact]
    public async Task CreateAsync_MissingProductOrWarehouse_ThrowsNotFound()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var managerService = CreateVoucherService(uow, Guid.NewGuid(), UserRole.Manager);
        var staffService = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        var missingWarehouse = new CreateVoucherRequest(
            Guid.NewGuid(),
            VoucherType.Import,
            null,
            [new VoucherItemRequest(product1.Id, 1)]);
        var missingProduct = new CreateVoucherRequest(
            warehouseA.Id,
            VoucherType.Import,
            null,
            [new VoucherItemRequest(Guid.NewGuid(), 1)]);

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => managerService.CreateAsync(missingWarehouse));
        await Assert.ThrowsAsync<NotFoundException>(() => staffService.CreateAsync(missingProduct));
    }

    [Fact]
    public async Task GetByIdAsync_StaffAssignedWarehouse_ReturnsVoucherDetails()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-A-100", warehouseA.Id, VoucherType.Import, staffA.Id, "Chi tiết");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucher.Id, product1.Id, 7));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act
        var result = await service.GetByIdAsync(voucher.Id);

        // Assert
        Assert.Equal(voucher.Id, result.Id);
        Assert.Equal("PN-A-100", result.VoucherCode);
        Assert.Equal("Chi tiết", result.Note);
        var item = Assert.Single(result.Items);
        Assert.Equal(product1.Id, item.ProductId);
        Assert.Equal(7, item.Quantity);
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentVoucher_ThrowsNotFound()
    {
        // Arrange
        var (uow, _, _, _, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetByIdAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(UserRole.Manager)]
    [InlineData(UserRole.Accountant)]
    public async Task GetByIdAsync_ManagerOrAccountant_CanAccessAnyWarehouse(UserRole role)
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, _, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-200", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.Add(voucherInB);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucherInB.Id, product1.Id, 3));

        var service = CreateVoucherService(uow, Guid.NewGuid(), role);

        // Act
        var result = await service.GetByIdAsync(voucherInB.Id);

        // Assert
        Assert.Equal(voucherInB.Id, result.Id);
        Assert.Equal(warehouseB.Id, result.WarehouseId);
    }

    [Fact]
    public async Task GetVouchersAsync_StaffWithNoAssignedWarehouses_ReturnsEmptyPagedResult()
    {
        // Arrange
        var (uow, warehouseA, _, _, _, staffA, _) = SeedTestData();
        uow.Vouchers.Add(StockVoucher.Create("PN-A-001", warehouseA.Id, VoucherType.Import, staffA.Id));
        var unassignedStaffId = Guid.NewGuid();
        var service = CreateVoucherService(uow, unassignedStaffId, UserRole.Staff);

        // Act
        var page = await service.GetVouchersAsync(new VoucherQuery());

        // Assert
        Assert.Equal(0, page.TotalCount);
        Assert.Empty(page.Items);
    }

    [Fact]
    public async Task GetVouchersAsync_FromDateGreaterThanToDate_ThrowsBadRequest()
    {
        // Arrange
        var (uow, _, _, _, _, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var query = new VoucherQuery
        {
            FromDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() => service.GetVouchersAsync(query));
    }

    [Fact]
    public async Task GetVouchersAsync_FilterByTypeStatusAndKeyword_ReturnsMatchingVouchers()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var draftImport = StockVoucher.Create("PN-MATCH-01", warehouseA.Id, VoucherType.Import, staffA.Id, "Hàng điện tử");
        var draftExport = StockVoucher.Create("PX-OTHER-02", warehouseA.Id, VoucherType.Export, staffA.Id, "Xuất kho");
        var approvedImport = CreateApprovedVoucher(warehouseA.Id, staffA.Id, product1.Id, "Hàng điện tử");
        uow.Vouchers.AddRange([draftImport, draftExport, approvedImport]);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var query = new VoucherQuery
        {
            Type = VoucherType.Import,
            Status = VoucherStatus.Draft,
            Keyword = "điện tử"
        };

        // Act
        var page = await service.GetVouchersAsync(query);

        // Assert
        Assert.Equal(1, page.TotalCount);
        var item = Assert.Single(page.Items);
        Assert.Equal(draftImport.Id, item.Id);
    }

    [Fact]
    public async Task UpdateAsync_InvalidItems_ThrowsBadRequestAndPreservesExistingItems()
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = StockVoucher.Create("PN-DRAFT-ERR", warehouseA.Id, VoucherType.Import, staffA.Id, "Keep me");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucher.Id, product1.Id, 5));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<BadRequestException>(() =>
            service.UpdateAsync(voucher.Id, new UpdateVoucherRequest("Changed", [])));

        Assert.Equal("Keep me", voucher.Note);
        var existingItem = Assert.Single(uow.VoucherItems);
        Assert.Equal(5, existingItem.Quantity);
    }

    [Fact]
    public async Task DeleteAsync_StaffDeletingUnassignedWarehouseVoucher_ThrowsForbiddenIdorAndPreservesVoucher()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-DEL", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.Add(voucherInB);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucherInB.Id, product1.Id, 3));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteAsync(voucherInB.Id));
        Assert.Single(uow.Vouchers);
        Assert.Single(uow.VoucherItems);
    }

    [Theory]
    [InlineData(VoucherStatus.PendingApproval)]
    [InlineData(VoucherStatus.Approved)]
    [InlineData(VoucherStatus.Rejected)]
    public async Task UpdateAsync_NonDraftVoucher_ThrowsConflictAndPreservesData(VoucherStatus targetStatus)
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var voucher = CreateVoucherWithStatus(warehouseA.Id, staffA.Id, product1.Id, targetStatus, "Original note");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync(
                voucher.Id,
                new UpdateVoucherRequest("Tampered", [new VoucherItemRequest(product2.Id, 50)])));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(targetStatus, voucher.Status);
        Assert.Equal("Original note", voucher.Note);
        var item = Assert.Single(uow.VoucherItems);
        Assert.Equal(product1.Id, item.ProductId);
    }

    [Theory]
    [InlineData(VoucherStatus.PendingApproval)]
    [InlineData(VoucherStatus.Approved)]
    [InlineData(VoucherStatus.Rejected)]
    public async Task DeleteAsync_NonDraftVoucher_ThrowsConflictAndPreservesData(VoucherStatus targetStatus)
    {
        // Arrange
        var (uow, warehouseA, _, product1, _, staffA, _) = SeedTestData();
        var voucher = CreateVoucherWithStatus(warehouseA.Id, staffA.Id, product1.Id, targetStatus, "Locked");
        uow.Vouchers.Add(voucher);
        uow.VoucherItems.AddRange(voucher.Items);

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(voucher.Id));

        Assert.Equal(409, ex.StatusCode);
        Assert.Single(uow.Vouchers);
        Assert.Single(uow.VoucherItems);
    }

    [Fact]
    public async Task VouchersController_CrudDraftLifecycle_ReturnsExpectedStatusCodes()
    {
        // Arrange
        var (uow, warehouseA, _, product1, product2, staffA, _) = SeedTestData();
        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var controller = new VouchersController(service);

        // Act 1: POST Create -> 201 CreatedAtAction
        var createResult = await controller.Create(
            new CreateVoucherRequest(warehouseA.Id, VoucherType.Import, "Draft 1", [new VoucherItemRequest(product1.Id, 5)]),
            CancellationToken.None);

        var createdAt = Assert.IsType<CreatedAtActionResult>(createResult.Result);
        Assert.Equal(StatusCodes.Status201Created, createdAt.StatusCode);
        Assert.Equal(nameof(VouchersController.GetById), createdAt.ActionName);
        var createdVoucher = Assert.IsType<VoucherResponse>(createdAt.Value);

        // Act 2: GET ById -> 200 OK
        var getByIdResult = await controller.GetById(createdVoucher.Id, CancellationToken.None);
        var getByIdOk = Assert.IsType<OkObjectResult>(getByIdResult.Result);
        Assert.Equal(StatusCodes.Status200OK, getByIdOk.StatusCode);

        // Act 3: GET List -> 200 OK
        var listResult = await controller.GetVouchers(new VoucherQuery(), CancellationToken.None);
        var listOk = Assert.IsType<OkObjectResult>(listResult.Result);
        var page = Assert.IsType<PagedResult<VoucherResponse>>(listOk.Value);
        Assert.Equal(1, page.TotalCount);

        // Act 4: PUT Update -> 200 OK
        var updateResult = await controller.Update(
            createdVoucher.Id,
            new UpdateVoucherRequest("Draft 1 Updated", [new VoucherItemRequest(product2.Id, 8)]),
            CancellationToken.None);
        var updateOk = Assert.IsType<OkObjectResult>(updateResult.Result);
        var updatedVoucher = Assert.IsType<VoucherResponse>(updateOk.Value);
        Assert.Equal("Draft 1 Updated", updatedVoucher.Note);

        // Act 5: DELETE -> 204 NoContent
        var deleteResult = await controller.Delete(createdVoucher.Id, CancellationToken.None);
        Assert.IsType<NoContentResult>(deleteResult);
        Assert.Empty(uow.Vouchers);
    }

    [Fact]
    public async Task VouchersController_IdorForbidden_MappedTo403ProblemDetails()
    {
        // Arrange
        var (uow, _, warehouseB, product1, _, staffA, staffB) = SeedTestData();
        var voucherInB = StockVoucher.Create("PN-B-IDOR", warehouseB.Id, VoucherType.Import, staffB.Id);
        uow.Vouchers.Add(voucherInB);
        uow.VoucherItems.Add(StockVoucherItem.Create(voucherInB.Id, product1.Id, 2));

        var service = CreateVoucherService(uow, staffA.Id, UserRole.Staff);
        var controller = new VouchersController(service);
        var exceptionHandler = CreateExceptionHandler();

        // Act
        var forbiddenEx = await Assert.ThrowsAsync<ForbiddenException>(() =>
            controller.Delete(voucherInB.Id, CancellationToken.None));
        var problem = await ExecuteExceptionHandlerAsync(
            exceptionHandler,
            "DELETE",
            $"/api/vouchers/{voucherInB.Id}",
            forbiddenEx);

        // Assert
        Assert.Equal(403, problem.Status);
        Assert.Equal("Forbidden", problem.Title);
        Assert.Single(uow.Vouchers);
    }

    private static StockVoucher CreateApprovedVoucher(Guid warehouseId, Guid createdBy, Guid productId, string note)
        => CreateVoucherWithStatus(warehouseId, createdBy, productId, VoucherStatus.Approved, note);

    private static StockVoucher CreateVoucherWithStatus(
        Guid warehouseId,
        Guid createdBy,
        Guid productId,
        VoucherStatus status,
        string note)
    {
        var voucher = StockVoucher.Create($"PN-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}", warehouseId, VoucherType.Import, createdBy, note);
        voucher.AddItem(productId, 5);
        if (status == VoucherStatus.Draft)
        {
            return voucher;
        }

        voucher.SubmitForApproval();
        if (status == VoucherStatus.Approved)
        {
            voucher.Approve(Guid.NewGuid(), DateTime.UtcNow);
        }
        else if (status == VoucherStatus.Rejected)
        {
            voucher.Reject(Guid.NewGuid(), "Không hợp lệ", DateTime.UtcNow);
        }

        return voucher;
    }

    private static VoucherService CreateVoucherService(InMemoryVoucherUnitOfWork uow, Guid userId, UserRole role)
    {
        var currentUser = new FakeCurrentUserService(userId, role);
        var accessService = new WarehouseAccessService(currentUser, uow);
        return new VoucherService(uow, currentUser, accessService, NullLogger<VoucherService>.Instance);
    }

    private static (
        InMemoryVoucherUnitOfWork Uow,
        Warehouse WarehouseA,
        Warehouse WarehouseB,
        Product Product1,
        Product Product2,
        User StaffA,
        User StaffB) SeedTestData()
    {
        var uow = new InMemoryVoucherUnitOfWork();
        var warehouseA = Warehouse.Create("WH-A", "Kho A", "Hà Nội");
        var warehouseB = Warehouse.Create("WH-B", "Kho B", "TP.HCM");
        var product1 = Product.Create("SKU-01", "Sản phẩm 1", "Cái", 100_000m);
        var product2 = Product.Create("SKU-02", "Sản phẩm 2", "Hộp", 200_000m);
        var staffA = User.Create("staff_a", "hash", "Staff A", "staffa@stockhub.local", UserRole.Staff);
        var staffB = User.Create("staff_b", "hash", "Staff B", "staffb@stockhub.local", UserRole.Staff);

        uow.Warehouses.AddRange([warehouseA, warehouseB]);
        uow.Products.AddRange([product1, product2]);
        uow.Users.AddRange([staffA, staffB]);
        uow.UserWarehouses.Add(UserWarehouse.Create(staffA.Id, warehouseA.Id));
        uow.UserWarehouses.Add(UserWarehouse.Create(staffB.Id, warehouseB.Id));

        return (uow, warehouseA, warehouseB, product1, product2, staffA, staffB);
    }

    private static GlobalExceptionHandler CreateExceptionHandler()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddLogging();
        services.AddProblemDetails();
        var provider = services.BuildServiceProvider();
        return new GlobalExceptionHandler(
            provider.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance,
            new FakeHostEnvironment { EnvironmentName = Environments.Production });
    }

    private static async Task<ProblemDetails> ExecuteExceptionHandlerAsync(
        GlobalExceptionHandler handler,
        string method,
        string path,
        Exception exception)
    {
        var httpContext = new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() }
        };
        httpContext.Request.Method = method;
        httpContext.Request.Path = path;

        await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
        httpContext.Response.Body.Position = 0;

        var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
            httpContext.Response.Body,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(problem);
        return problem!;
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "StockHub.API";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public FakeCurrentUserService(Guid? userId, UserRole? role)
        {
            UserId = userId;
            Role = role;
        }

        public Guid? UserId { get; }
        public UserRole? Role { get; }
        public bool IsAuthenticated => UserId.HasValue;
        public Guid GetRequiredUserId() => UserId ?? throw new UnauthorizedException();
        public UserRole GetRequiredRole() => Role ?? throw new UnauthorizedException();
    }

    private sealed class InMemoryVoucherUnitOfWork : IUnitOfWork
    {
        public List<StockVoucher> Vouchers { get; } = [];
        public List<StockVoucherItem> VoucherItems { get; } = [];
        public List<Warehouse> Warehouses { get; } = [];
        public List<Product> Products { get; } = [];
        public List<User> Users { get; } = [];
        public List<UserWarehouse> UserWarehouses { get; } = [];

        public IGenericRepository<T> Repository<T>() where T : class
        {
            if (typeof(T) == typeof(StockVoucher)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucher>(Vouchers, x => x.Id);
            if (typeof(T) == typeof(StockVoucherItem)) return (IGenericRepository<T>)(object)new InMemoryRepo<StockVoucherItem>(VoucherItems, x => x.Id);
            if (typeof(T) == typeof(Warehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<Warehouse>(Warehouses, x => x.Id);
            if (typeof(T) == typeof(Product)) return (IGenericRepository<T>)(object)new InMemoryRepo<Product>(Products, x => x.Id);
            if (typeof(T) == typeof(User)) return (IGenericRepository<T>)(object)new InMemoryRepo<User>(Users, x => x.Id);
            if (typeof(T) == typeof(UserWarehouse)) return (IGenericRepository<T>)(object)new InMemoryRepo<UserWarehouse>(UserWarehouses, x => x.WarehouseId);
            throw new NotSupportedException(typeof(T).Name);
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class InMemoryRepo<T> : IGenericRepository<T> where T : class
    {
        private readonly List<T> _items;
        private readonly Func<T, Guid> _idSelector;

        public InMemoryRepo(List<T> items, Func<T, Guid> idSelector)
        {
            _items = items;
            _idSelector = idSelector;
        }

        public IQueryable<T> Query(bool asNoTracking = true) => _items.AsQueryable();

        public Task<T?> GetByIdAsync(object id, CancellationToken cancellationToken = default)
            => Task.FromResult(id is Guid guid ? _items.FirstOrDefault(x => _idSelector(x) == guid) : null);

        public Task<T?> GetByIdAsync(CancellationToken cancellationToken, params object[] keyValues)
            => Task.FromResult<T?>(null);

        public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>> predicate, bool asNoTracking = true, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().FirstOrDefault(predicate));

        public Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate = null, bool asNoTracking = true, CancellationToken cancellationToken = default)
        {
            var query = _items.AsQueryable();
            if (predicate is not null) query = query.Where(predicate);
            return Task.FromResult<IReadOnlyList<T>>(query.ToList());
        }

        public Task<bool> AnyAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.AsQueryable().Any(predicate));

        public Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null, CancellationToken cancellationToken = default)
            => Task.FromResult(predicate is null ? _items.Count : _items.AsQueryable().Count(predicate));

        public Task<PagedResult<T>> GetPagedAsync(
            PaginationQuery query,
            Expression<Func<T, bool>>? predicate = null,
            Func<IQueryable<T>, IOrderedQueryable<T>>? orderBy = null,
            CancellationToken cancellationToken = default)
        {
            var source = _items.AsQueryable();
            if (predicate is not null) source = source.Where(predicate);
            var total = source.Count();
            if (total == 0) return Task.FromResult(PagedResult<T>.Empty(query.PageNumber, query.PageSize));
            if (orderBy is not null) source = orderBy(source);
            var pageItems = source.Skip(query.Skip).Take(query.PageSize).ToList();
            return Task.FromResult(PagedResult<T>.Create(pageItems, total, query.PageNumber, query.PageSize));
        }

        public Task AddAsync(T entity, CancellationToken cancellationToken = default)
        {
            _items.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
        {
            _items.AddRange(entities);
            return Task.CompletedTask;
        }

        public void Update(T entity) { }

        public void Remove(T entity) => _items.Remove(entity);

        public void RemoveRange(IEnumerable<T> entities)
        {
            foreach (var entity in entities.ToList())
            {
                _items.Remove(entity);
            }
        }
    }
}
