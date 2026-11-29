# History

## 0.1.0

- 2026-11-29: aligned to the shared data service architecture (`Fusi.Api.DataServices`):
  - ⚠️ breaking changes:
    - `IconclassStatus` now derives from `DataServiceStatus`. `IconclassState` was replaced by `DataServiceState`, with the same values. `IconclassStatusModel` was replaced by `DataServiceStatusModel`: the status JSON keeps `state`, `message`, `since` and `metadata`, and adds `name` and `isReady`.
    - `IconclassInitializationService` was removed, replaced by the shared background initialization service registered by `AddIconclassServices`.
    - `IconclassServicesOptions` derives from `DataInitializationOptions`. The initialization options keep the same names and defaults, and the options are validated by `Validate`.
    - `icocl import` leaves a ready database untouched, unless the new `-f|--force` option is set. Before, it always recreated the database.
  - new `IconclassSeeder` (in `Iconclass.Import`), shared by the API and the CLI.
  - new `AddIconclassServices(IConfiguration)` overload, binding the `Iconclass` section and `ConnectionStrings:Iconclass`. `AddIconclassServices` is idempotent, and registers the `iconclass` health check.
  - the controller uses `[RequireDataReady<IconclassStatus>]` rather than checking the status in each action. 503 responses add a `Retry-After` header while initializing or seeding.
  - **safety**: `PgSqlIconclassRepository.CreateAsync` with `recreate` never drops an existing database which contains tables not belonging to Iconclass (all the Iconclass tables have prefix `ic_`), e.g. because of a wrong connection string. It throws `InvalidOperationException` instead. Before, an import dropped any database with the configured name.
  - CLI: new `info` command.
  - `Iconclass.Api`: `/health` endpoint; options bound with `AddIconclassServices(config)`.
  - the version is set only in `Directory.Build.props` (`IconclassVersion`).
  - new test projects (xUnit v3): `Iconclass.PgSql.Test` (seeding into PostgreSQL with a synthetic data set, interrupted imports, foreign databases), `Iconclass.Api.Controllers.Test` (registration, configuration binding, HTTP host), `icocl.Test`.

## 0.0.1

- 2026-11-26: initial version.
