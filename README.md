# Junior Hub API

ASP.NET Core (.NET 9) backend for the Junior Hub demo, built with Clean Architecture.
Specs: JH-BRD, JH-US, JH-DCS and JH-SRS (v0.1).

## Structure

```
src/
  JuniorHub.Domain          Entities and enums from JH-DCS, business rules. No dependencies.
  JuniorHub.Application     Use cases, DTOs, validation, interfaces for outside services. Depends on Domain.
  JuniorHub.Infrastructure  EF Core (SQL Server), Discovery AI client, live updates. Implements Application interfaces.
  JuniorHub.Api             Controllers, auth, SignalR hub. Composition root.
tests/
  JuniorHub.Tests           Architecture tests (dependency rule) and domain rule tests.
legacy/                     The first prototype API, kept for reference until the new API replaces it.
```

Dependencies point inwards only: `Api → Infrastructure → Application → Domain`.
`tests/JuniorHub.Tests/Architecture` fails the build if a project or type breaks this rule,
so run the tests before every push.

The Domain is organised by the JH-DCS modules: `People` (M1), `Tracks` and `Discovery` (M2),
`Learning` (M3), `Mentorship` (M4), `Interns` (M5), `Recruitment` (M6), `Activity` (M7).

## Run

```bash
dotnet build
dotnet test
dotnet run --project src/JuniorHub.Api
```
