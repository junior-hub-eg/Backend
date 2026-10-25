# Admin workflow APIs added 25 Oct 2026

All routes are prefixed with `/api/v1`. Send the existing bearer access token. These routes are documented by the API's Swagger generator.

## Announcements

- `GET /announcements` — list announcements visible now.
- `GET /announcements?includeDrafts=true` — admins only can include drafts/unpublished items.
- `POST /announcements` — Admin only. Body: `{ "title": "...", "body": "...", "publishFromUtc": null, "publishUntilUtc": null }`.
- `PUT /announcements/{id}` — Admin only. Body also includes `isPublished`.
- `DELETE /announcements/{id}` — Admin only; unpublishes the announcement (soft delete).

## Student squad change requests

- `POST /student/squad-change-requests` — Student only. Body: `{ "targetSquadId": "GUID", "reason": "..." }`.
- `GET /student/squad-change-requests/mine` — Student only; own requests and their status.
- `GET /admin/squad-change-requests?status=Pending` — Admin only; use `status=all` for all statuses.
- `POST /admin/squad-change-requests/{id}/review` — Admin only. Body: `{ "approve": true, "note": "..." }`. Approval moves the active membership to the requested squad while preserving the student's squad role.

A student must already be in an active squad and can have only one pending request at a time.

## Mentor track requests

- `POST /mentor/track-requests` — Mentor only. Body: `{ "trackId": "GUID", "reason": "..." }`.
- `GET /mentor/track-requests/mine` — Mentor only.
- `GET /mentor/tracks` — Mentor only; returns the legacy primary track plus additional approved tracks.
- `GET /admin/mentor-track-requests?status=Pending` — Admin only; use `status=all` for all statuses.
- `POST /admin/mentor-track-requests/{id}/review` — Admin only. Body: `{ "approve": true, "note": "..." }`.

The existing `Mentor.TrackId` remains the legacy primary track. Additional approved tracks are stored in `MentorTrackAssignments`.

## Project user cases

- `GET /admin/user-cases?squadId={guid}&status=Active` — Admin only; filters are optional, `status=all` returns all statuses.
- `GET /admin/user-cases/{id}` — Admin only.
- `POST /admin/user-cases` — Admin only. Body: `{ "squadId": null, "title": "...", "description": "...", "actor": "...", "preconditions": "...", "steps": "...", "expectedResult": "...", "status": "Draft" }`.
- `PUT /admin/user-cases/{id}` — Admin only; same body shape.
- `DELETE /admin/user-cases/{id}` — Admin only; archives the user case rather than physically deleting it.

## Database update

Apply the appended idempotent SQL block in `migrations_update.sql` to the target SQL Server database before deploying the new API build. It creates `Announcements`, `SquadChangeRequests`, `MentorTrackRequests`, `MentorTrackAssignments`, and `ProjectUserCases` under schema `jh` when they do not already exist.
