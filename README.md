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
dotnet user-secrets set "ConnectionStrings:JuniorHub" "<SQL Server connection string>" --project src/JuniorHub.Api
dotnet run --project src/JuniorHub.Api
```

## Database

SQL Server through EF Core. The schema follows JH-DCS; the data rules DR-01 to DR-10 are unique
and filtered unique indexes. Nothing cascades on delete.

```bash
# After changing an entity or a configuration:
dotnet ef migrations add <Name> --project src/JuniorHub.Infrastructure --startup-project src/JuniorHub.Api --output-dir Persistence/Migrations

# Apply to a database:
dotnet ef database update --project src/JuniorHub.Infrastructure --startup-project src/JuniorHub.Api --connection "<connection string>"
```

`dotnet test` fails if the model changed without a migration.

## Demo data

```bash
dotnet user-secrets set "Seed:StudentPassword" "<demo password>" --project src/JuniorHub.Api
dotnet run --project src/JuniorHub.Api -- seed
```

`seed` brings the schema up to date and loads the demo data into an empty database; running it
again changes nothing. `dotnet run --project src/JuniorHub.Api -- reset` deletes everything and loads
it again; run it before every rehearsal.

The database is shared with the first prototype API: every table of this API is in the `jh` schema,
and nothing here reads, changes or deletes the prototype's `dbo` tables.

The content is JSON in `src/JuniorHub.Infrastructure/Seeding/Content/` (school and students, tracks
with videos and quizzes, lessons and school links, mentors, squads, practice jobs), so Product can edit
it without touching code. `dotnet test` checks it against JH-DCS §9 and the database model.

- Every seeded student logs in as `firstname.lastname@juniorhub.demo` with the seed password.
  The demo student is `mohammed.yasser@juniorhub.demo` and starts with no track and no mentor.
- Video, poster and photo URLs (`/media/...`) are placeholders until the videos are recorded and
  storage is decided (OQ-01).
