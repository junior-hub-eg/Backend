# Discovery AI service — contract

For the AI engineer. This is JH-SRS §6 (v0.1) with two changes agreed on 16 Oct 2026:

1. **The result gives the student's level in each of the 3 recommended tracks.**
2. **The interview has three paths**, chosen by the student before it starts (see *Interview paths*).

Everything else in §6 is unchanged.

## Who calls whom

The backend (.NET) calls the AI service. The AI service never calls the backend and never touches the
database. It is stateless: everything it needs arrives in each request, and it stores nothing.

```
Student ──► Backend (.NET) ──► Discovery AI service
               │                (POST /v1/discovery/turns, POST /v1/discovery/results)
               ▼
            Database   (only the backend reads and writes it)
```

- The student is known only by `student_ref` (a GUID). No name, email, phone or school is ever sent (BR-15).
- Audio is processed in memory and discarded; never written to disk or logs (BR-05).
- Every call carries `Authorization: Bearer <JWT>` signed by the backend with RS256, audience `discovery-ai`,
  valid 5 minutes. The service holds only the public key and rejects any other token with 401.

## Tracks

Every request carries the 8 tracks with a `profile` that describes what people in the track do and enjoy:

`MOBILE`, `FRONTEND`, `BACKEND`, `UIUX`, `AI`, `TESTING`, `DATA`, `GAMING`

## Interview paths

Both endpoints receive `path` and `chosen_track_code`:

| `path` | Who | What the interview does | Result |
|---|---|---|---|
| `KnowsTrack` | Knows the track they want; `chosen_track_code` is set | Short check of their **experience in that track**: what they tried, made, finished alone or with a tutorial | `chosen_track_code` **must be rank 1**, with its level; ranks 2–3 are other good fits |
| `Unsure` | Has some ideas | The normal interview (below) | Top 3 with a level each |
| `Exploring` | Has no idea | A friendly one-line intro to the kinds of work (apps, screens, design, finding bugs, data, teaching computers, games), then **scenario mini-challenges**, one per kind of work, that show how the student thinks — no coding knowledge needed | Top 3 from what they enjoyed and how they reasoned; **every level is `Beginner`** (the backend enforces it) |

Examples of mini-challenges for `Exploring`: a small logic puzzle (backend), "this Sign in button does nothing —
what do you check first?" (testing, frontend), "which of these two screens is easier, and why?" (UI/UX),
"what do you notice in 6, 8, 7, 9, 10?" (data), "how would you teach a computer to tell a cat from a dog?" (AI),
"invent one rule that makes this game more fun" (gaming). Keep them short and playful; never grade them aloud.

`chosen_track_code` is `null` on the other paths. A result that breaks a path rule is rejected and replaced by the
prepared result.

## POST /v1/discovery/turns

Unchanged from JH-SRS §6.4, plus `path` and `chosen_track_code`. Called once per question; on the first call `answer`
is `null` and the service returns question 1.

**Change to the interview rules (§6.2):** besides interests, school subjects, looks vs. works, problem solving,
teamwork and favourite apps or games, the interview must ask about **prior experience** — whether the student
has already coded, designed, built a game, worked with data, and what they made — so the result can judge a level.
Questions stay friendly, short and free of jargon; the student is 11 to 18.

## POST /v1/discovery/results

Request: unchanged from JH-SRS §6.5, plus `path` and `chosen_track_code`.

Response — `level` and `level_reason` are new on each recommendation:

```json
{
  "interview_id": "8f1c…",
  "recommendations": [
    { "rank": 1, "track_code": "FRONTEND", "match_percent": 86,
      "reason": "You enjoy seeing your work on screen right away.",
      "level": "Beginner", "level_reason": "You are new to code, so you will start from the first steps." },
    { "rank": 2, "track_code": "UIUX", "match_percent": 74, "reason": "…",
      "level": "Intermediate", "level_reason": "You have already designed screens for your friends." },
    { "rank": 3, "track_code": "DATA", "match_percent": 61, "reason": "…",
      "level": "Beginner", "level_reason": "…" }
  ],
  "summary": "…",
  "meta": { "prompt_version": "discovery_result@v2", "model_id": "…", "latency_ms": 7800 }
}
```

| Field | Rule |
|---|---|
| `recommendations` | Exactly 3, distinct `track_code`s from the request, ranks 1–3 |
| `match_percent` | 0 to 100, in descending order |
| `reason` | One line, at most 300 characters |
| `level` | `Beginner`, `Intermediate` or `Advanced` — the student's level **in that track** |
| `level_reason` | One line, at most 300 characters, written to the student |
| `summary` | 2 to 4 sentences, written to the student |

How to judge the level, per track:

- **Beginner** — has not done this before, or only watched or played.
- **Intermediate** — has tried it: followed tutorials, made something small (a web page, a Scratch game, a design).
- **Advanced** — has built and finished real things on their own, and can explain how.

When unsure, choose the lower level. On the `Exploring` path every level is `Beginner`. The backend rejects a result
that breaks any rule above and shows the prepared fallback instead (FR-DISC-09).

## What the backend does with the level

The level is stored with each recommendation. A student may learn several tracks at the same time, each at its own
level. When the student chooses a track, they start at the first lesson of their level: in Frontend Module 1, Beginner starts at *Variables*, Intermediate at *Conditions*, Advanced at
*Functions with two inputs*. Earlier lessons stay open. A track chosen without an interview starts at Beginner.

The fallback result gives Frontend at Beginner, so the scripted demo still opens the *Functions* lesson.

## Errors, limits, mock

Unchanged from JH-SRS §6.6: error body `{ "error": { "code", "message", "request_id" } }`; codes
`UNAUTHENTICATED`, `INVALID_REQUEST`, `AUDIO_UNSUPPORTED`, `AUDIO_TOO_LARGE`, `PROVIDER_UNAVAILABLE`, `TIMEOUT`;
turn under 10 s, result under 20 s. Please provide a mock server with fixed responses — including `level` and
`level_reason` — so the backend can integrate before the real models are ready.
