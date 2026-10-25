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

## API

All under `/api/v1`. Errors are ProblemDetails with a `code`. Every endpoint needs a student access
token (`Authorization: Bearer ...`) unless it is under `/auth`.

| Endpoint | Purpose |
|---|---|
| `POST /auth/login`, `/auth/refresh`, `/auth/logout` | Sign in (8-hour token; "Remember me" sets a 7-day refresh cookie), refresh, sign out |
| `POST /auth/activation/check`, `/auth/activation/complete` | School activation: code or link, then choose a password |
| `POST /auth/register`, `/auth/register/confirm`, `/auth/codes/resend` | Self sign-up with an email code |
| `POST /auth/password/forgot`, `/auth/password/verify-code`, `/auth/password/reset` | Forgot password with an email code |
| `GET /me`, `PUT /me/avatar`, `GET /hub` | Profile; choose a cartoon avatar from the catalogue; services hub |
| `POST /discovery/interviews`, `GET /discovery/interviews/current`, `POST /discovery/interviews/{id}/answers`, `/finish`, `/abandon` | Track Discovery: the AI interview, top 3 tracks with a level each |
| `GET /tracks`, `GET /tracks/{code}`, `PUT /tracks/{code}/videos/{videoId}/progress`, `POST /tracks/{code}/quiz-attempts`, `PUT /student/track` | Tracks: the 8 tracks with rank and match %, videos (90% completes, 5 XP once), the track quiz (locked until a video is done, 10 XP on the first pass), start learning a track and put it in focus |
| `GET /student/track/lessons`, `GET /lessons/{id}`, `PUT /lessons/{id}/steps/{step}`, `POST /lessons/{id}/quiz-attempts`, `GET /student/achievements` | Learning: lessons of the track in focus, a lesson with Try it and the school link for the student's grade, steps, the lesson quiz (all correct: Done, 40 XP and the badge once), XP, streak and badges |
| `GET /mentors?track=&all=`, `GET /mentors/{id}`, `GET /student/mentor`, `PUT /student/mentor` | Mentorship: mentors of the track in focus (or another track, or all), a profile with current students, the current mentor and history, choose or change mentor |
| `GET /interns/squad`, `/interns/sprint`, `/interns/tasks`, `/interns/leaderboard`; `PATCH /interns/tasks/{id}` | Interns: squad and members, active sprint progress, task board, move an own task one step (Done awards 20 XP once), the school's top 5 squads plus the student's own |

Live updates (FR-INT-05): SignalR at `/hubs/live`, with the access token as `?access_token=`. A student joins their squad and
school and hears `TaskUpdated` (`taskId`, `status`, `assigneeStudentId`, `sprint`) when a squad task moves, and
`LeaderboardUpdated` (`squadId`, `progressPercent`) when a squad of the school gains or loses a Done task; reload
`GET /interns/leaderboard` then.

Email codes are cryptographically random six-digit values. In production they are sent through the
configured SMTP relay; the API refuses to start if `OneTimeCodes:DemoCode` is set. The `/auth`
endpoints allow 30 requests per minute per IP (`RateLimiting:AuthPerMinute`).

Temporary sign-up backup code: while emails do not reach students, set `OneTimeCodes__SignupBackupCode=123456` on the
server and that code also confirms a sign-up, next to the emailed one. It never works for password reset. Remove it once
email delivery works.

Seeded students waiting for activation (codes valid 30 days after a reset): Salma Fathy `K7M4QZ`,
Adam Nasser `R2T8WX`, Jana Samy `P5H3NB`.

Team logins in the seed: set `Seed__Accounts__0__Email`, `Seed__Accounts__0__FullName` and `Seed__Accounts__0__Password`
(then `__1__`, ...) on the server or with user-secrets, never in appsettings. Each account is loaded with the seed (or a reset)
like the demo student: Grade 9 in the demo school, in Code Hunters with three tasks of its own, and no track yet.

Showcase data (live server, 26 Oct 2026): with `Showcase:Enabled` (on in appsettings.Production.json) the API adds, after
start-up and only where missing, the demo school with its 60 students, squads and history, the demo mentors' and teacher's
workspaces, and a full workspace (demo students of their track, sessions, feedback, messages, squads to monitor) for each
real mentor in `Showcase:MentorEmails`. Nothing is deleted or overwritten. The demo students sign in with
`Seed:StudentPassword` when it is set on the server; otherwise nobody can sign in as them.

Admin login (admin pages, 23 Oct 2026): the main admin (the owner) is `Seed:Admin:Email` in appsettings.json
(junorhub@gmail.com). Its password is never committed: set `Seed__Admin__Password` on the server, or
`dotnet user-secrets set "Seed:Admin:Password" "<password>" --project src/JuniorHub.Api`. At start-up, in every environment,
the API adds this admin if no account has that email. Nobody can sign up as an admin: only the owner adds admins, from the
admin pages (`POST /api/v1/admin/admins`). Admins sign in on `POST /api/v1/auth/admin/login` and use `api/v1/admin/*`;
students and mentors are refused there, and the main `POST /api/v1/auth/login` does not sign an admin in.

Local secrets: `dotnet user-secrets set "Jwt:SigningKey" "<at least 32 characters>" --project src/JuniorHub.Api`.

## Production deployment

`src/JuniorHub.Api/appsettings.Production.json` is deliberately secret-free. Set these values in
the hosting provider's protected environment-variable/secret store before starting the app:

```text
ConnectionStrings__JuniorHub=<SQL Server connection string with Encrypt=True;TrustServerCertificate=False>
Jwt__SigningKey=<new random key of at least 32 bytes>
Email__Smtp__Host=<SMTP relay host>
Email__Smtp__From=<verified sender address>
Email__Smtp__UserName=<SMTP username, if required>
Email__Smtp__Password=<SMTP password, if required>
Email__Smtp__TimeoutSeconds=30
DiscoveryAi__BaseUrl=https://<AI service>
DiscoveryAi__SigningKeyPem=<RSA private PEM>
```

After the database migrations have been applied, the Production configuration loads the public catalog
once when the `jh.Tracks` table is empty: tracks, videos and quizzes, lessons, mentors, and practice jobs.
This catalog seed does not create demo users, passwords, school records, or student activity, and it never
resets or overwrites a database that already has tracks. The broader school-and-student demo seed remains
available only through the explicit demo workflow.

Production refuses to start with demo mode, mock AI, a logging-only email sender, wildcard hosts,
non-TLS SMTP, or non-HTTPS browser origins. Run database migrations as a deployment step, then call `/health`.
Do not put connection strings, JWT keys, or SMTP credentials in `appsettings*.json`.

## Discovery AI service

The contract for the AI engineer is `docs/discovery-ai-contract.md`. Until the service is ready the API uses an
in-process mock with the same contract (`DiscoveryAi:Mode` = `Mock`, the default). To switch to the real service:

```bash
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out discovery-ai-private.pem
openssl rsa -in discovery-ai-private.pem -pubout -out discovery-ai-public.pem
```

Send `discovery-ai-public.pem` to the AI engineer. On the server set `DiscoveryAi__Mode=Http`,
`DiscoveryAi__BaseUrl=<service URL>` and `DiscoveryAi__SigningKeyPem=<contents of discovery-ai-private.pem>`.
Never commit the private key. If the service fails or is slow (20 s per turn, 30 s for the result), the interview
falls back to the fixed questions and the prepared result (`Discovery` section).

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
