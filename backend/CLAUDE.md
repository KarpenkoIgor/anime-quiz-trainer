# Backend (.NET 10)

Solution: `backend/AnimeQuizTrainer.sln`, projects in `backend/src/`:
`Domain` ← `Application` ← `Infrastructure` ← `API`.

## Shared build settings
- Building needs the .NET 10 SDK.
- `Directory.Build.props` — net10.0, Nullable, **TreatWarningsAsErrors**. A warning breaks the build.
- `Directory.Packages.props` — NuGet package versions are defined **only here** (central package management); `.csproj` files use `PackageReference` without `Version`.
- `.editorconfig` in the repo root — C# style (file-scoped namespaces, `_camelCase` private fields, `I` prefix for interfaces).

## Layers and rules
- Controllers are thin: accept DTO → call service → return result. No business logic and no `DbContext` access.
- Services (use cases) live in `Application` and depend only on interfaces (`I*Repository`, `IUnitOfWork`, `ITokenService`, …).
- `Infrastructure` implements the interfaces; `AppDbContext` must not leak above the repositories.
- DTOs are `record`s; never expose entities.
- Errors are domain exceptions (target: `NotFound`, `Conflict`, `Validation`, `Forbidden`) mapped to `ProblemDetails` in one place; do not throw `InvalidOperationException` for business errors.
- Async methods use the `Async` suffix and take a `CancellationToken`.
- Configuration is typed Options validated at startup, not `config["…"]!`.
- Authorization: changing the catalog (Anime/Song/Artist/Tag/Franchise/AnimeEntry) is admin-only.

## EF Core migrations
Requires `dotnet-ef` 10.x (`dotnet tool update --global dotnet-ef --version "10.*"`).

```bash
dotnet ef migrations add <Name> --project backend/src/AnimeQuizTrainer.Infrastructure --startup-project backend/src/AnimeQuizTrainer.API --output-dir Data/Migrations
```
Never edit applied migrations — create a new one. Do not hand-edit generated `*.Designer.cs` and `AppDbContextModelSnapshot.cs`.

## Tests
`backend/tests/`: `*.Domain.Tests`, `*.Application.Tests` (xUnit, AwesomeAssertions, NSubstitute), `*.Api.IntegrationTests` (WebApplicationFactory + Testcontainers PostgreSQL). Test names: `Method_Scenario_ExpectedResult`. AwesomeAssertions is the free fork of FluentAssertions (FluentAssertions v8+ is paid), so use it instead.

- **Docker:** `*.Api.IntegrationTests` start a PostgreSQL container, so Docker must be running. Domain and Application tests do not need it.
- **Skip vs fail:** integration tests use `[DockerFact]`/`[DockerTheory]`. Without Docker they are reported as *Skipped* with a reason. With env `REQUIRE_DOCKER=1` (or `true`) missing Docker is a *failure* with a clear message; the CI workflow (`.github/workflows/ci.yml`, added by the process PR) sets it so tests can never be skipped silently; until that workflow is merged, set it yourself. Set it locally to be sure the integration tests really ran.
- **`Category=KnownSecurityHole`:** tests with this trait in `CatalogEndpointsTests` pin the current pre-part-4 hole (any authenticated, non-admin user can create/update/delete catalog data). They assert today's 201/200/204, which is NOT approved behavior. Do not use the trait to skip them (`--filter "Category!=KnownSecurityHole"` is not the way); they are meant to flip to 403 in part 4 of `docs/specs/backend-refactor.md`.

## Running
`dotnet run --project backend/src/AnimeQuizTrainer.API` → Swagger at `http://localhost:5264/swagger`.
Outside Development the app refuses to start with a weak/default `Jwt:SecretKey` (set env `Jwt__SecretKey`, ≥ 32 chars).
