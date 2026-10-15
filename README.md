# Junior Hub API

ASP.NET Core 9 API for the Junior Hub student demo. Swagger is available at `/swagger`.

Routes are implemented as MVC controllers under `Controllers/`, grouped by Auth, Learning, Mentorship, Internship, Recruitment, and Dashboard.

## Run locally

Set `ConnectionStrings__DefaultConnection`, `Jwt__Key` (at least 32 UTF-8 bytes), and demo credentials using user secrets or environment variables, then run:

```powershell
dotnet run
```

The startup seeder creates demo content for eight learning tracks, lessons, a mentor, a squad and sprint tasks, and sample job simulations. It also creates only missing feature tables on an existing SQL Server database; it does not delete or reset existing records. Signup, activation, email OTP, password reset, actual AI interviews, audio storage, and real job hiring/payments remain out of this demo API's scope.

## Demo login

```text
Email:    student@juniorhub.demo
Password: JuniorHub2026!
```

`POST /api/auth/login` returns a JWT. Send it on the protected endpoints as `Authorization: Bearer <accessToken>`.

## API routes

### Auth

- `POST /api/auth/login`
- `GET /api/auth/me`

### Discovery and learning

- `POST /api/discovery/recommendations` — accepts `{ "interests": ["Frontend"] }`; returns rule-based demo suggestions, not an AI assessment.
- `GET /api/tracks`, `GET /api/tracks/{id}`
- `PUT /api/tracks/{id}/select`
- `POST /api/tracks/{id}/lessons/{lessonId}/watch` — awards 5 XP once per lesson.
- `POST /api/tracks/{id}/quiz` — requires a watched lesson; demo quiz has three fixed answers `[2,1,3]`; passing gives 10 XP once.

### Mentorship

- `GET /api/mentors`, `GET /api/mentors/current`
- `PUT /api/mentors/current` — body `{ "mentorId": "<guid>" }`; retains prior mentor assignments as history.

### Intern squad

- `GET /api/squads/current`, `GET /api/tasks`, `GET /api/leaderboard`
- `PUT /api/tasks/{id}/status` — body `{ "status": "ToDo|InProgress|Review|Done" }`; reaching Done awards 20 XP once.

### Recruitment simulation

- `GET /api/jobs`
- `POST /api/jobs/{id}/applications`
- `GET /api/jobs/{id}/interview` — returns five demo questions.
- `POST /api/applications/{id}/interview` — submit five choice indexes, each 1–4; score >= 60 passes and awards 30 XP once.
- `GET /api/applications`
- `GET /api/certificates` — returns passed simulation certificates.

### Dashboard

- `GET /api/dashboard` — student XP, selected track, current mentor, squad tasks, and application count.
- `GET /api/progress` — activity history and XP ledger.

## Deploy

For MonsterASP, set `ConnectionStrings__DefaultConnection` to its **Local access** connection string, `Jwt__Key` to a unique secret, and `AllowedOrigins__0` to the frontend's HTTPS origin in the site's environment settings. Publish the project using the MonsterASP Visual Studio publish profile. The database setup adds the feature tables in-place and does not drop existing data. Swagger is enabled for this demo at `/swagger`.
