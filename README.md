# StockHub — Hệ thống Quản lý Kho hàng (ĐT07)

Dự án môn **Phát triển phần mềm hướng đối tượng (IN4211)** — Nhóm 4 thành viên.

## Kiến trúc
Clean Architecture 4 lớp: `StockHub.Domain` <- `StockHub.Application` <- `StockHub.Infrastructure` <- `StockHub.API` (kèm `StockHub.Tests`).

## Chạy dự án
1. Bật PostgreSQL:
   ```powershell
   docker compose up -d
   ```
2. Build & test:
   ```powershell
   dotnet build
   dotnet test
   ```
3. Chạy API:
   ```powershell
   dotnet run --project src/StockHub.API
   ```

## Quy ước Git (Nhóm 4 người)
- Nhánh chính `main` chỉ nhận code qua Pull Request (ít nhất 1 review).
- Đặt tên nhánh: `feature/<ten-chuc-nang>`, `fix/<ten-loi>`.
- Commit theo Conventional Commits: `feat(domain): ...`, `fix(api): ...`, `test(domain): ...`.
- Trước khi tạo PR: `git fetch origin`, `git rebase origin/main`, chạy `dotnet build` và `dotnet test` xanh.
