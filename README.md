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

### 1. Configure environment variables

Put the . env  file is at the same level as the docker-compose.yml file.

### 2. Start PostgreSQL via Docker

docker compose up -d

Verify the container is running:

docker ps

You should see `learnable-postgres` with status `Up`.

### 3. Apply database migrations


dotnet ef database update `
  --project src/LearnAble.Repositories `
  --startup-project src/LearnAble.API


This creates the schema (`Users`, `RefreshTokens`, ...) and applies seed data (1 Admin, 3 Lecturers, 10 Students — default password `123`).

### 4. Run the API

```bash
dotnet restore
dotnet build
dotnet run --project src/LearnAble.API
```

API runs at `http://localhost:5080`, Swagger UI at `http://localhost:5080/swagger`.

When running with Docker Compose (including the EC2 test deployment), Swagger is
enabled by default and is available at:

```text
http://<EC2_PUBLIC_IP>:8080/swagger
```

The raw OpenAPI document is available at
`http://<EC2_PUBLIC_IP>:8080/swagger/v1/swagger.json`. Make sure the EC2 security
group allows inbound TCP port `8080` from the IP addresses that need access.

To disable Swagger on a public/production deployment, set this in `.env` before
starting the container:

```dotenv
SWAGGER_ENABLED=false
```

### 5. Run tests

dotnet test

## Branch strategy

- `main`: released code, always deployable
- `develop`: integrates completed features
- `feature/<feature-name>`: feature development branch, created from `develop`, merged back into `develop` via Pull Request

## CI/CD

- **CI**: GitHub Actions automatically builds and tests every Pull Request into `dev`/`main`.
- **CD**: GitHub Actions runs CI, publishes an image to Docker Hub, and deploys
  the exact image digest over SSH when changes reach `main`.

See the [deployment workflow](.github/workflows/cd.yml) for CI/CD configuration.

## Google sign-in

Set `GoogleAuth__Enabled=true` and `GoogleAuth__ClientId` to the Google OAuth Web client ID.
Register the frontend HTTPS origin for that client in Google Cloud. Serve these API requests through
the frontend origin so the browser can send the secure challenge cookie.

1. For sign-in, POST to `/api/v1/auth/google/challenge`. For linking, POST to
   `/api/v1/auth/google/link/challenge` with the current LearnAble bearer token.
2. Pass the returned `data.nonce` to Google Identity Services. Use a fresh challenge for each attempt.
3. Send the Google credential as `idToken` to `POST /api/v1/auth/google`. For linking, also send
   the current LearnAble `password` and bearer token to `POST /api/v1/auth/google/link`.

Accounts must be provisioned in LearnAble before they can be linked. Apply the Google authentication
migration before enabling the feature.

## Coding runtimes

The backend reads `Judge0__Enabled`, `Judge0__BaseUrl`, `Judge0__AuthToken`, and optionally `Judge0__TimeoutSeconds`.
Set the token through the backend secret configuration. The default Python 3 runtime is Python 3.8.1.
An existing `Judge0__PythonLanguageName` continues to override that name for `python3`.

`GET /api/v1/coding/languages` returns language codes verified against the configured Judge0 server.
When editing a Coding question, send `starterCodes` as a map from language code to starter source through
`PUT /api/v1/questions/{id}/coding`, for example `{"python3":"","cpp-gcc-9.2.0":""}` inside the full request.
The map controls which languages students may use on that question. Older questions with only
`starterCode` continue to use Python 3.

For SQLite, allow only `sql-sqlite-3.27.2` on the question. Each test input is SQL that initializes a fresh SQLite
database before the student's SQL script runs. Use schema and seed statements in the input and put the expected
query output in `expectedOutput`. Other runtimes use stdin and stdout.
