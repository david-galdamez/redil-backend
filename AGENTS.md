# comu-redil-api

REST API for Redil App: manages the rediles (courses) of a Catholic community, their teachers, students, classes and attendance. Its client is `comu-redil-web-app`, a separate repository.

**Students never sign in.** They are identified by phone number; they enroll with the redil code (`RDL-…`) and check in with a temporary token (`AST-…`, 2 hours). Those endpoints are anonymous on purpose. Only `Admin` and `Maestro` (teacher) use JWT.

## Stack

.NET 8, EF Core 8 with Npgsql (PostgreSQL), FluentValidation, JWT Bearer, ClosedXML (Excel), QuestPDF (PDF). The project lives in `redil-backend/`. Tests live in `redil-backend.Tests/` (xUnit).

## Commands

```bash
dotnet build comu-redil-api.sln
dotnet test comu-redil-api.sln
dotnet run --project redil-backend --launch-profile http   # http://localhost:5270/swagger
dotnet ef migrations add NameInPascalCase --project redil-backend
dotnet ef database update --project redil-backend
docker build -f redil-backend/Dockerfile .                 # the context is the repo root
```

Required settings: `ConnectionStrings:Default`, `Jwt:Secret`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpirationInMinutes`. `Admin:ApiKey` is optional and only needed to register admins; never reuse `Jwt:Secret` for it. In development, the connection string and the secrets go in `dotnet user-secrets`, never in `appsettings*.json`, which are versioned.

Migrations are **not** applied on startup: run them in each environment.

## Architecture

`Controller → Service → Repository → RedilDbContext`

- **Controllers**: validate input, check permissions and turn the result into HTTP.
- **Services**: business rules. They return `ServiceResult<T>` (`Ok` / `Fail(message)`); expected errors are not thrown.
- **Repository**: the only place for EF queries, except `CurrentUserService`. Lists are projected to DTOs with `Select`. `Add` and `Update` do not save: the service calls `Save()`.
- **Dtos**: `record`s grouped by domain. **Mappers**: extension methods (`ToXDto`, `ToXModel`), no AutoMapper.
- **Validators**: one FluentValidation class per DTO, called explicitly with `ValidateAsync` in the controller.

Register every new service, repository or validator in `Program.cs`. Interfaces are generic (`IClassService<ServiceResult<ClassDto>, RegisterClassDto>`) and the registration must match the injected type exactly.

## Conventions

- Every JSON response uses `ApiResponse<T>` (`Success`, `Message`, `Data`, `Errors`). Files are returned with `File(...)`.
- Validation errors go in `Errors` as `{ Field, Message }`, where `Field` is the DTO property name.
- Paginated lists: `PaginatedResponse<T>`, 10 per page, `page` starting at 1, optional `search`.
- User-facing messages in Spanish. Code, comments, documentation, branches, commits and pull requests in English.
- The entity is named `Redile` to avoid clashing with the `Redil` namespace.
- Lowercase table names with `[Table]`; indexes and default values in `OnModelCreating`.
- Commit prefixes: `feat:`, `fix:`, `docs:`, `refactor:`, `chore:`.

## Permissions

- `[Authorize(Roles = nameof(UserRole.Admin))]` for admin-only actions. `[Authorize]` alone does **not** limit a teacher to their redil.
- If an endpoint receives a redil or class id, check that it belongs to the user: `CurrentUserService.CanAccessRedil` for rediles, `CanAccessClass` in `ClassController` for classes.
- Get the redil with `CurrentUserService.GetUserRedilId(User.GetUserId())`, not from the `redil_id` claim or the request body: the claim may be stale and the body can be forged.
- Return 403 for missing permission and 401 only for a missing or invalid session. The web signs the user out on a 401.
- Anonymous endpoints must not expose other students' data.
- Login allows 5 failed attempts per email and IP every 15 minutes, then returns 429 (`LoginAttemptLimiter`). The IP comes from `X-Real-IP`, set by Railway.
- `POST api/auth/register_admin` is protected by `[ApiKey]`: the `api-key` header must match `Admin:ApiKey`. If that setting is missing, the endpoint rejects every request.

## Tests

- They run the real API over HTTP (`ApiFixture`), so routes, permissions, validation and queries are covered together.
- Locally the database is in memory. It does not enforce unique indexes or check that queries translate to SQL. CI (`.github/workflows/ci.yml`) sets `TEST_POSTGRES` and runs the same tests on PostgreSQL with the real migrations.
- They never use the connection string in `user-secrets`.
- Each test class has its own database, shared by its tests: create your own data with `ApiFixture` and do not count on empty tables.
- Every fix or new rule needs a test that fails without it.

## Dates

Everything is stored in UTC (`timestamp with time zone`). Use `DateTime.UtcNow`, never `DateTime.Now`. Date ranges and calendar days are interpreted in `America/El_Salvador` (see `FetchStatsRows`).

## Enrollment rules

- A student is active in one redil only: the last one they enrolled in. `RegisterStudent` deactivates every other enrollment.
- Re-enrolling keeps the original `JoinedAt`.
- Phone numbers are trimmed before saving, because lookups are trimmed too.

## Attendance rules

- `ClassDetail` rows are created in `PassAssist`, when attendance starts, not when the class is created.
- A class gets a single token. `PassAssist` returns it while it is valid and fails once it has expired: expired attendance is never reopened.
- Only students enrolled when attendance starts can check in. This is an agreed rule, not a bug.
- Statistics count every `ClassDetail`, whatever the student's `JoinedAt`: someone may enroll after the class time but before attendance starts.
- A student already marked present cannot check in again through the link. The teacher can correct attendance manually, even after the link expires.

## Branches

Every feature, fix, documentation change or refactor gets its own branch, created from an up-to-date `develop`. Never commit directly to `develop`.

- Name: `feat/…`, `fix/…`, `docs/…` or `refactor/…`, with a short kebab-case description (`fix/invalid-link`).
- One topic per branch, merged into `develop` through a pull request.
- If the change also touches the web, use the same branch name in both repositories.

## Before finishing a change

Build with no new warnings. If the model changed, include the migration and review the SQL it generates. If a DTO or a route changed, say that the web must be updated.
