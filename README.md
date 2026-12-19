# StockHub — Hệ thống Quản lý Kho hàng (ĐT07)

Dự án môn **Phát triển phần mềm hướng đối tượng (IN4211)** — Nhóm 4 thành viên.

## Kiến trúc
Clean Architecture 4 lớp: `StockHub.Domain` <- `StockHub.Application` <- `StockHub.Infrastructure` <- `StockHub.API` (kèm `StockHub.Tests`).

## Chạy dự án
1. Bật PostgreSQL:
   ```powershell
   docker compose up -d
   ```
2. Cấu hình User Secrets (bắt buộc để không commit secret lên Git):
   ```powershell
   dotnet user-secrets init --project src/StockHub.API
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=stockhub;Username=postgres;Password=your_strong_password" --project src/StockHub.API
   dotnet user-secrets set "Jwt:SecretKey" "StockHub-Dev-SecretKey-AtLeast-32-Chars!" --project src/StockHub.API
   ```
3. Migrate & Seed dữ liệu mẫu (tài khoản mẫu: `manager`, `staff_hn`, `staff_hcm`, `accountant` — mật khẩu `StockHub@123`):
   ```powershell
   dotnet ef database update --project src/StockHub.Infrastructure --startup-project src/StockHub.API
   dotnet run --project src/StockHub.API -- --seed
   ```
4. Build & test:
   ```powershell
   dotnet build
   dotnet test
   ```
5. Chạy API:
   ```powershell
   dotnet run --project src/StockHub.API
   ```

## Quy ước Git (Nhóm 4 người)
- Nhánh chính `main` chỉ nhận code qua Pull Request (ít nhất 1 review).
- Đặt tên nhánh: `feature/<ten-chuc-nang>`, `fix/<ten-loi>`.
- Commit theo Conventional Commits: `feat(domain): ...`, `fix(api): ...`, `test(domain): ...`.
- Trước khi tạo PR: `git fetch origin`, `git rebase origin/main`, chạy `dotnet build` và `dotnet test` xanh.
