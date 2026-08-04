#LearnAble.BE

Backend API for **LearnAble – AI-Powered Accessible Learning & Examination System**.

## Architecture

The project is organized according to the **3-layer architecture** model:

```
LearnAble.BE/
├── src/
│ ├── LearnAble.API/ # API Layer: Controllers, Program.cs, appsettings
│ ├── LearnAble.Services/ # Service Layer: Business logic, DTOs, Validators (FluentValidation)
│ └── LearnAble.Repositories/ # Repository Layer: DbContext, Entities, Repositories (EF Core)
└── tests/ 
└── LearnAble.Tests/ # Unit tests (xUnit + Moq + EF Core InMemory)
```

Dependency principle: `API Layer → Service Layer → Repository Layer. The layer below is not aware of the layer above.

## Environment Requirements

- .NET 8 SDK

- SQL Server (LocalDB for dev, or another SQL Server instance)

## Running the Project

```bash
# Restore packages
dotnet restore

# Build the entire solution
dotnet build

# Run API (from the root directory)
dotnet run --project src/LearnAble.API

# Run tests
dotnet test
```

The default API runs at `http://localhost:5080`, Swagger UI at `http://localhost:5080/swagger`.

## Configure connection string

Do not commit the actual connection string/secret to `appsettings.json`. Use `dotnet user-secrets` for local development:

```bash
cd src/LearnAble.API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "your-connection-string"
```

On a production environment (EC2), the connection string and JWT secret are set via **environment variables**.

## Branch strategy

- `main`: released code, always deployable
- `develop`: integrates completed features
- `feature/<feature-name>`: feature development branch, created from `develop`, merged back into `develop` via Pull Request

## CI/CD

- **CI**: GitHub Actions automatically builds and tests every Pull Request into `develop`/`main`
- **CD**: Automatically deploys to EC2 when merged into `main`