# LearnAble.BE

Backend API cho **LearnAble – AI-Powered Accessible Learning & Examination System**.

## Kiến trúc

Dự án tổ chức theo mô hình **3-layer architecture**:

```
LearnAble.BE/
├── src/
│   ├── LearnAble.API/            # API Layer: Controllers, Program.cs, appsettings
│   ├── LearnAble.Services/       # Service Layer: Business logic, DTOs, Validators (FluentValidation)
│   └── LearnAble.Repositories/   # Repository Layer: DbContext, Entities, Repositories (EF Core)
└── tests/
    └── LearnAble.Tests/          # Unit tests (xUnit + Moq + EF Core InMemory)
```

Nguyên tắc phụ thuộc: `API Layer → Service Layer → Repository Layer`. Layer dưới không được biết đến layer trên.

## Yêu cầu môi trường

- .NET 8 SDK
- SQL Server (LocalDB cho dev, hoặc SQL Server instance khác)

## Chạy dự án

```bash
# Restore packages
dotnet restore

# Build toàn bộ solution
dotnet build

# Chạy API (từ thư mục gốc)
dotnet run --project src/LearnAble.API

# Chạy test
dotnet test
```

API mặc định chạy ở `http://localhost:5080`, Swagger UI tại `http://localhost:5080/swagger`.

## Cấu hình connection string

Không commit connection string / secret thật vào `appsettings.json`. Dùng `dotnet user-secrets` cho local dev:

```bash
cd src/LearnAble.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "your-connection-string"
```

Trên môi trường production (EC2), connection string và JWT secret được set qua **environment variables**.

## Branch strategy

- `main`: code đã release, luôn deploy được
- `develop`: tích hợp các feature đã hoàn thành
- `feature/<ten-feature>`: nhánh phát triển tính năng, tạo từ `develop`, merge lại `develop` qua Pull Request

## CI/CD

- **CI**: GitHub Actions build + test tự động cho mọi Pull Request vào `develop`/`main`
- **CD**: Tự động deploy lên EC2 khi merge vào `main`
