using JuniorHub.Application.Teachers;
using JuniorHub.Application.TeachingAi;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Mentorship;
using JuniorHub.Domain.People;
using JuniorHub.Domain.Teaching;
using JuniorHub.Infrastructure.Persistence;
using JuniorHub.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// Two demo teachers with a full workspace at the demo school's Grade 9 classes (review notes of 25 Oct 2026, teacher
/// design of 26 Oct 2026): Nour Adel teaches Math, Science and Physics, Mona Hassan teaches Arabic. Each has assignments
/// in each class (one graded, one open, one coming) with answers and grades, students' questions, a lesson plan, a week of
/// calendar events, class channels, direct messages, reminders sent and settings; Mona's students also practise with the
/// grammar coach, and she has a reviewed passage and a draft. They sign in with the demo students' password. Only what is
/// missing is added, so it runs on a new database and on one loaded before.
/// </summary>
internal sealed class TeacherWorkspaceSeed(JuniorHubDbContext db, TimeProvider clock)
{
    public const string TeacherEmail = "nour.adel@teachers.juniorhub.demo";
    public const string ArabicTeacherEmail = "mona.hassan@teachers.juniorhub.demo";
    private const int Grade = 9;

    private sealed record Profile(
        string Key, string Email, string Name, string Phone, SchoolSubject[] Subjects,
        (SchoolSubject Subject, string Title, string Instructions, int DaysFromNow)[] Assignments,
        string[] Answers, string[] Feedback, string[] Questions, string QuestionAnswer,
        (SchoolSubject Subject, string Title, string Notes)[] Plan,
        (string Title, string Kind, string Location, string? Notes)[] Lessons,
        string[] Broadcasts, string[] ChannelReplies, (string Student, string Teacher, string Reply)[] Threads)
    {
        public bool Arabic => Subjects.Contains(SchoolSubject.Language);
    }

    private static readonly Profile Nour = new(
        "nour-adel", TeacherEmail, "Nour Adel", "01000000009", [SchoolSubject.Math, SchoolSubject.Science, SchoolSubject.Physics],
        [
            (SchoolSubject.Math, "Linear equations worksheet", "Solve the 5 equations and show every step.", -5),
            (SchoolSubject.Science, "The water cycle", "Explain the water cycle in your own words with one example.", 3),
            (SchoolSubject.Physics, "Light and lenses", "Describe how a camera lens forms an image.", 10),
        ],
        [
            "x = 4, x = -2, x = 7, x = 1, x = 0. I moved the numbers to one side first.",
            "Water evaporates from the sea, makes clouds, then falls as rain and flows back to the sea.",
            "I solved the first three; I was not sure about the last two.",
        ],
        ["Well done!", "Good start. Finish the last two next time."],
        ["Can we use a calculator in the next quiz?", "I did not understand step 2 of the second equation. Can you explain it again?"],
        "Yes, a simple calculator is fine.",
        [
            (SchoolSubject.Math, "Linear equations: review", "Group work on the worksheet mistakes."),
            (SchoolSubject.Science, "The water cycle", "Short video, then a drawing activity."),
            (SchoolSubject.Physics, "Light and lenses", "Lab: make a pinhole camera."),
        ],
        [
            ("Algebra: linear equations", TeacherEventKinds.Lesson, "Room 204", "Two-step equations, then the worksheet."),
            ("Science lab: the water cycle", TeacherEventKinds.Lesson, "Science lab", "Bring a notebook for the drawing."),
            ("Physics: how lenses bend light", TeacherEventKinds.Lesson, "Room 208", null),
        ],
        ["The worksheet grades are out. Check your feedback before Thursday's review.", "Lab tomorrow: bring a notebook and a pencil."],
        ["Thank you, Miss!", "Can we work in pairs in the lab?"],
        [
            ("I did not understand step 2 of the second equation.", "Move -3 to the other side first: 2x = 11, then divide by 2.", "Got it, thank you!"),
            ("Is the water cycle assignment due on Thursday?", "Yes, Thursday at 6 pm. One example is enough.", ""),
            ("Can I submit the lenses work early?", "Of course. It opens next week; you'll see it on your page.", ""),
        ]);

    private static readonly Profile Mona = new(
        "mona-hassan", ArabicTeacherEmail, "Mona Hassan", "01000000010", [SchoolSubject.Language],
        [
            (SchoolSubject.Language, "إعراب: كان وأخواتها", "أعرب الجمل الخمس، وحدد اسم كان وخبرها في كل جملة.", -4),
            (SchoolSubject.Language, "قطعة نحو: إنّ وأخواتها", "اقرأ القطعة واستخرج اسم إنّ وخبرها، ثم أعرب الجملة الأولى كاملة.", 2),
            (SchoolSubject.Language, "تعبير: يوم في مدرستي", "اكتب فقرة من ٨ أسطر، واستخدم فيها فعلين ناسخين.", 9),
        ],
        [
            "كان الجوُّ جميلًا: كان فعل ماض ناقص، الجوُّ اسم كان مرفوع، جميلًا خبر كان منصوب.",
            "أصبح الطالبُ مجتهدًا: الطالبُ اسم أصبح مرفوع، مجتهدًا خبر أصبح منصوب.",
            "أعربت الثلاث جمل الأولى، ولم أفهم ليس في الجملة الرابعة.",
        ],
        ["أحسنتِ! إعراب دقيق.", "بداية جيدة، راجعي إعراب ليس وأخواتها."],
        ["هل ليس من أخوات كان؟", "متى نستخدم ظلّ بدل أصبح؟"],
        "نعم، ليس من أخوات كان: ترفع الاسم وتنصب الخبر.",
        [
            (SchoolSubject.Language, "كان وأخواتها", "شرح بالفيديو ثم تدريب الإعراب على المنصة."),
            (SchoolSubject.Language, "إنّ وأخواتها", "قطعة نحو مصوّرة ومراجعة الإعراب في الفصل."),
            (SchoolSubject.Language, "المبتدأ والخبر: مراجعة", "Quick Check على المنصة."),
        ],
        [
            ("نحو: كان وأخواتها", TeacherEventKinds.Lesson, "فصل ٢٠٤", "الشرح ثم تدريب مدرّب النحو."),
            ("قراءة: قطعة إنّ وأخواتها", TeacherEventKinds.Lesson, "المكتبة", null),
            ("نحو: المبتدأ والخبر", TeacherEventKinds.Lesson, "فصل ٢٠٨", "مراجعة قبل الاختبار القصير."),
        ],
        ["نزلت درجات واجب كان وأخواتها. راجعوا الملاحظات قبل حصة الخميس.", "جرّبوا مدرّب النحو في موضوع إنّ وأخواتها قبل حصة الغد."],
        ["شكرًا يا أستاذة!", "هل التدريب على المنصة له درجة؟"],
        [
            ("ليه الكلمة دي اسم كان؟", "لأنها جاءت بعد كان وتدل على اسمها، واسم كان مرفوع.", "فهمت، شكرًا!"),
            ("هل أقدر أصوّر قطعة من الكتاب؟", "أكيد، صوّرها من مدرّب النحو وهتظهر لك معربة.", ""),
            ("نسيت أسلّم واجب كان وأخواتها.", "سلّمه النهارده وهيتسجّل متأخر، وراجع الملاحظات.", ""),
        ]);

    /// <summary>Fills the workspace, then copies its messages into the one chat (27 Oct 2026).</summary>
    public async Task FillAsync(CancellationToken cancellationToken)
    {
        await FillRowsAsync(cancellationToken);
        await ChatHistoryImport.EnsureAsync(db, cancellationToken);
    }

    private async Task FillRowsAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var school = await db.Schools.OrderBy(s => s.CreatedUtc).FirstOrDefaultAsync(cancellationToken);
        if (school is null) return;

        var classes = await EnsureClassesAsync(school.Id, now, cancellationToken);
        if (classes.Count == 0) return;
        var students = await db.Students.AsNoTracking()
            .Where(s => s.SchoolId == school.Id && s.Grade == Grade && s.ClassName != null)
            .OrderBy(s => s.User.FullName)
            .Select(s => new Pupil(s.Id, s.ClassName!, s.User.FullName))
            .ToListAsync(cancellationToken);

        foreach (var profile in new[] { Nour, Mona })
        {
            var teacherId = await EnsureTeacherAsync(profile, school.Id, now, cancellationToken);
            if (teacherId is null) return;
            await FillClassworkAsync(profile, teacherId.Value, classes, students, now, cancellationToken);
            await FillWorkspaceAsync(profile, teacherId.Value, classes, students, now, cancellationToken);
            await FillCurriculumAsync(profile, teacherId.Value, now, cancellationToken);
            await FillPracticeAsync(profile, teacherId.Value, students, now, cancellationToken);
        }

        // Real teachers of the demo school's Grade 9 (signed up and approved) get the same kind of workspace, in their subjects.
        var demoIds = new[] { SeedIds.For("teacher", Nour.Key), SeedIds.For("teacher", Mona.Key) };
        var real = await db.Teachers.AsNoTracking().Include(t => t.User)
            .Where(t => t.SchoolId == school.Id && !demoIds.Contains(t.Id) && t.User.Status == UserStatus.Active)
            .ToListAsync(cancellationToken);
        foreach (var teacher in real.Where(t => t.GradeList().Contains(Grade)))
        {
            var profile = ProfileFor(teacher);
            await FillClassworkAsync(profile, teacher.Id, classes, students, now, cancellationToken);
            await FillWorkspaceAsync(profile, teacher.Id, classes, students, now, cancellationToken);
            await FillCurriculumAsync(profile, teacher.Id, now, cancellationToken);
            await FillPracticeAsync(profile, teacher.Id, students, now, cancellationToken);
        }
        await FillGrammarAsync(school.Id, students, now, cancellationToken);
    }

    /// <summary>A real teacher's profile: the Arabic or the science one, with the assignments and plan of their own subjects.</summary>
    private static Profile ProfileFor(Teacher teacher)
    {
        var subjects = teacher.SubjectList();
        var basis = subjects.Contains(SchoolSubject.Language) ? Mona : Nour;
        var first = subjects[0];
        var key = new string(teacher.User.Email.Split('@')[0].ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        return basis with
        {
            Key = key.Length >= 3 ? key[..Math.Min(30, key.Length)].Trim('-') : $"teacher-{teacher.Id.ToString()[..6]}",
            Subjects = subjects.ToArray(),
            Assignments = basis.Assignments.Select(a => subjects.Contains(a.Subject) ? a : a with { Subject = first }).ToArray(),
            Plan = basis.Plan.Select(x => subjects.Contains(x.Subject) ? x : x with { Subject = first }).ToArray(),
        };
    }

    /// <summary>The students' practice on the teacher's curriculum problems: tries, scores and time, over the last two weeks.</summary>
    private async Task FillPracticeAsync(Profile p, Guid teacherId, List<Pupil> students, DateTime now, CancellationToken ct)
    {
        var problems = await db.CurriculumProblems.AsNoTracking()
            .Where(x => db.CurriculumLessons.Any(l => l.Id == x.LessonId && db.CurriculumUnits.Any(u => u.Id == l.UnitId && u.TeacherId == teacherId)))
            .OrderBy(x => x.CreatedUtc).ThenBy(x => x.OrderIndex).Select(x => x.Id).ToListAsync(ct);
        if (problems.Count == 0 || await db.StudentProblemAttempts.AnyAsync(a => problems.Contains(a.ProblemId), ct)) return;
        for (var i = 0; i < students.Count; i++)
        {
            var level = (i * 5 + (p.Arabic ? 3 : 0)) % 10; // a few struggling, most on track, some ahead
            var reach = Math.Max(1, problems.Count * (level + 2) / 11);
            for (var q = 0; q < reach; q++)
            {
                var day = now.AddDays(-((i + q) % 13) - 1).AddHours(-(i % 5));
                var first = level < 3 ? 40 + level * 10 : 60 + level * 4;
                db.StudentProblemAttempts.Add(new StudentProblemAttempt(students[i].Id, problems[q], "[]", first < 70 ? 2 : null, Math.Min(100, first), 240 + (i * 37 + q * 53) % 480, day));
                if (first < 70 && level > 0)
                    db.StudentProblemAttempts.Add(new StudentProblemAttempt(students[i].Id, problems[q], "[]", null, 75 + level * 2, 180 + (i * 29) % 300, day.AddHours(3)));
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private sealed record Pupil(Guid Id, string ClassName, string Name);

    /// <summary>Assignments with answers and grades, students' questions and the plan (once per teacher).</summary>
    private async Task FillClassworkAsync(Profile p, Guid teacherId, List<SchoolClass> classes, List<Pupil> students, DateTime now, CancellationToken ct)
    {
        var classIds = classes.Select(c => c.Id).ToList();
        if (await db.Assignments.AnyAsync(a => classIds.Contains(a.ClassId) && a.TeacherId == teacherId, ct)) return;
        var today = DateOnly.FromDateTime(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

        foreach (var schoolClass in classes)
        {
            var inClass = students.Where(s => s.ClassName == schoolClass.Name).Select(s => s.Id).ToList();
            foreach (var a in p.Assignments)
            {
                var due = now.Date.AddDays(a.DaysFromNow).AddHours(18);
                var assignment = new Assignment(schoolClass.Id, teacherId, a.Subject, a.Title, a.Instructions, due.AddDays(-7), due, 10, now.AddDays(-8));
                db.Assignments.Add(assignment);
                if (a.DaysFromNow > 7) continue; // not open yet

                // Past due: most answered and graded. Open: about half answered, none graded yet.
                var answering = a.DaysFromNow < 0 ? inClass.Take(Math.Max(1, inClass.Count * 3 / 4)) : inClass.Take(inClass.Count / 2);
                var n = 0;
                foreach (var studentId in answering)
                {
                    var submission = new AssignmentSubmission(assignment.Id, studentId, p.Answers[n % p.Answers.Length], due.AddDays(-1).AddHours(-n));
                    if (a.DaysFromNow < 0)
                        submission.Grade(n % 3 == 2 ? 4 + n % 2 : 8 + n % 3, 10, n % 3 == 2 ? p.Feedback[1] : p.Feedback[0], due.AddDays(1));
                    db.AssignmentSubmissions.Add(submission);
                    n++;
                }
            }

            for (var q = 0; q < p.Questions.Length && q < inClass.Count; q++)
            {
                var asker = inClass[(q + (p.Arabic ? 2 : 0)) % inClass.Count];
                var question = new StudentQuestion(schoolClass.Id, asker, p.Questions[q], now.AddDays(-q - 1));
                if (q == 0) question.AnswerWith(teacherId, p.QuestionAnswer, now.AddDays(-q - 1).AddHours(2));
                db.StudentQuestions.Add(question);
            }

            for (var i = 0; i < p.Plan.Length; i++)
                db.LessonPlanItems.Add(new LessonPlanItem(schoolClass.Id, teacherId, p.Plan[i].Subject, monday.AddDays(7 * (i - 1)), p.Plan[i].Title, p.Plan[i].Notes));
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Calendar events around this week, class channels, direct messages, reminders sent and the settings.</summary>
    private async Task FillWorkspaceAsync(Profile p, Guid teacherId, List<SchoolClass> classes, List<Pupil> students, DateTime now, CancellationToken ct)
    {
        // A teacher's own event or two does not count: only a class broadcast shows this was filled (or that they use the channels).
        if (await db.ClassChannelMessages.AnyAsync(m => m.SenderId == teacherId && m.IsBroadcast, ct)) return;
        var today = DateOnly.FromDateTime(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var shift = p.Arabic ? 2 : 0; // the two teachers' days do not overlap

        // Two weeks of lessons: each class one lesson a day (Mon-Thu), rotating the subjects.
        for (var week = 0; week < 2; week++)
            for (var day = 0; day < 4; day++)
                for (var c = 0; c < classes.Count; c++)
                {
                    var lesson = p.Lessons[(day + c) % p.Lessons.Length];
                    var start = monday.AddDays(7 * week + day).AddHours(7 + shift + c * 1.5);
                    db.TeacherEvents.Add(new TeacherEvent
                    {
                        TeacherId = teacherId, Kind = lesson.Kind, Title = lesson.Title, Location = lesson.Location, Notes = lesson.Notes,
                        ClassId = classes[c].Id, StartUtc = start, EndUtc = start.AddMinutes(45), CreatedUtc = now.AddDays(-7),
                    });
                }

        var needsHelp = students.Skip(p.Arabic ? 3 : 2).FirstOrDefault();
        var first = classes[0];
        Add(TeacherEventKinds.OfficeHour, p.Arabic ? "ساعات مكتبية: أسئلة النحو" : "Office hours: homework help", null, null, 1, 12, 60, p.Arabic ? "مكتب المعلمات" : "Teachers' room");
        foreach (var day in new[] { 3, 8, 10 })
            Add(TeacherEventKinds.OfficeHour, p.Arabic ? "ساعات مكتبية: أسئلة النحو" : "Office hours: homework help", null, null, day, 12, 60, p.Arabic ? "مكتب المعلمات" : "Teachers' room");
        if (needsHelp is not null)
            Add(TeacherEventKinds.OneOnOne, p.Arabic ? $"جلسة فردية: {needsHelp.Name}" : $"1-on-1: {needsHelp.Name}",
                classes.FirstOrDefault(c => c.Name == needsHelp.ClassName)?.Id, needsHelp.Id, 2, 13, 30, p.Arabic ? "Google Meet" : "Room 204");
        Add(TeacherEventKinds.Review, p.Arabic ? "مراجعة إعراب القطع قبل النشر" : "Review: worksheet mistakes", first.Id, null, 4, 11, 60, p.Arabic ? "فصل ٢٠٤" : "Room 204");
        Add(TeacherEventKinds.Meeting, p.Arabic ? "اجتماع قسم اللغة العربية" : "Science department meeting", null, null, 1, 14, 60, "Zoom");
        Add(TeacherEventKinds.Review, p.Arabic ? "Quick Check: المبتدأ والخبر" : "Quiz review: linear equations", first.Id, null, 9, 10, 45, p.Arabic ? "فصل ٢٠٨" : "Room 208");

        void Add(string kind, string title, Guid? classId, Guid? studentId, int dayOffset, int hour, int minutes, string location)
        {
            var start = monday.AddDays(dayOffset).AddHours(hour + shift / 2.0);
            db.TeacherEvents.Add(new TeacherEvent
            {
                TeacherId = teacherId, Kind = kind, Title = title, Location = location, ClassId = classId, StudentId = studentId,
                StartUtc = start, EndUtc = start.AddMinutes(minutes), CreatedUtc = now.AddDays(-5),
            });
        }

        // Class channels: a broadcast and two replies in each class.
        foreach (var c in classes)
        {
            var inClass = students.Where(s => s.ClassName == c.Name).ToList();
            for (var b = 0; b < p.Broadcasts.Length; b++)
            {
                var at = now.AddDays(-3 + b * 2).AddHours(-c.Name.Length);
                if (at > now) at = now.AddHours(-2 - b);
                db.ClassChannelMessages.Add(new ClassChannelMessage { ClassId = c.Id, SenderId = teacherId, SenderRole = "Teacher", Text = p.Broadcasts[b], IsBroadcast = true, CreatedUtc = at });
                if (inClass.Count > b)
                    db.ClassChannelMessages.Add(new ClassChannelMessage
                    {
                        ClassId = c.Id, SenderId = inClass[b + shift < inClass.Count ? b + shift : b].Id, SenderRole = "Student",
                        Text = p.ChannelReplies[b % p.ChannelReplies.Length], CreatedUtc = at.AddMinutes(40),
                    });
            }
        }

        // Direct messages with three students; the newest question waits for a reply.
        for (var t = 0; t < p.Threads.Length && t + shift < students.Count; t++)
        {
            var student = students[t + shift];
            var thread = p.Threads[t];
            var asked = now.AddHours(-(t * 20 + 3));
            var question = new DirectMessage(student.Id, teacherId, "Student", thread.Student, asked);
            db.DirectMessages.Add(question);
            if (t == p.Threads.Length - 1) continue; // unread, waiting
            question.MarkRead(asked.AddMinutes(10));
            var answer = new DirectMessage(teacherId, student.Id, "Teacher", thread.Teacher, asked.AddMinutes(15 + t * 10));
            answer.MarkRead(asked.AddMinutes(40));
            db.DirectMessages.Add(answer);
            if (thread.Reply.Length > 0)
                db.DirectMessages.Add(new DirectMessage(student.Id, teacherId, "Student", thread.Reply, asked.AddMinutes(50)));
        }

        // Reminders sent this week.
        if (needsHelp is not null)
        {
            db.StudentNudges.Add(new StudentNudge { TeacherId = teacherId, StudentId = needsHelp.Id, Kind = "Reminder", Text = p.Arabic ? "تذكير بتسليم الواجب" : "Reminder to submit the worksheet", CreatedUtc = now.AddDays(-2) });
            db.StudentNudges.Add(new StudentNudge { TeacherId = teacherId, StudentId = needsHelp.Id, Kind = "Hint", Text = p.Arabic ? "ابدأ بتحديد الفعل الناسخ" : "Start by moving the numbers to one side", CreatedUtc = now.AddDays(-1) });
        }

        var slug = p.Key;
        for (var n = 2; await db.TeacherSettings.AnyAsync(x => x.BookingSlug == slug && x.Id != teacherId, ct); n++) slug = $"{p.Key}-{n}";
        if (!await db.TeacherSettings.AnyAsync(s => s.Id == teacherId, ct))
            db.TeacherSettings.Add(new TeacherSettings { Id = teacherId, BookingSlug = slug, OfficeLocation = p.Arabic ? "مكتب المعلمات، الدور الثاني" : "Teachers' room, 2nd floor", UpdatedUtc = now });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Units of the teacher's own Grade 9 curriculum (lessons and practice problems), once per teacher.</summary>
    private async Task FillCurriculumAsync(Profile p, Guid teacherId, DateTime now, CancellationToken ct)
    {
        if (await db.CurriculumUnits.AnyAsync(u => u.TeacherId == teacherId, ct)) return;
        (string Ar, string En, string? Summary, (string Ar, string En, string Statement, string Difficulty, string Answer)[] Problems)[] lessons;
        string subject, unitAr, unitEn, descAr, descEn;
        if (p.Arabic)
        {
            (subject, unitAr, unitEn, descAr, descEn) = ("Language", "النواسخ: كان وإنّ وأخواتهما", "Kana, Inna and their sisters",
                "كيف تغيّر النواسخ إعراب الجملة الاسمية", "How the abrogating words change the nominal sentence");
            lessons =
            [
                ("كان وأخواتها", "Kana and its sisters", "ترفع المبتدأ ويسمى اسمها، وتنصب الخبر ويسمى خبرها.",
                [
                    ("إعراب اسم كان", "The subject of kana", "أعرب كلمة (الجوُّ) في: كان الجوُّ جميلًا.", "Beginner", "اسم كان مرفوع"),
                    ("إعراب خبر أصبح", "The predicate of asbaha", "أعرب كلمة (مجتهدًا) في: أصبح الطالبُ مجتهدًا.", "Intermediate", "خبر أصبح منصوب"),
                ]),
                ("إنّ وأخواتها", "Inna and its sisters", "تنصب المبتدأ ويسمى اسمها، وترفع الخبر ويسمى خبرها.",
                [
                    ("إعراب اسم إنّ", "The subject of inna", "أعرب كلمة (العلمَ) في: إنّ العلمَ نورٌ.", "Beginner", "اسم إنّ منصوب"),
                    ("خبر إنّ جملة", "A sentence as the predicate", "ما خبر إنّ في: إنّ النجاحَ يحتاجُ إلى الاجتهاد؟", "Advanced", "جملة يحتاج في محل رفع خبر إنّ"),
                ]),
                ("المبتدأ والخبر: مراجعة", "Subject and predicate: review", "مراجعة قبل الاختبار القصير.",
                [
                    ("حدّد المبتدأ", "Find the subject", "حدّد المبتدأ في: العلمُ نورٌ.", "Beginner", "العلم"),
                ]),
            ];
        }
        else
        {
            (subject, unitAr, unitEn, descAr, descEn) = ("Math", "المعادلات الخطية", "Linear equations",
                "حل المعادلات من خطوة وخطوتين", "Solving one- and two-step equations");
            lessons =
            [
                ("معادلات من خطوة واحدة", "One-step equations", "Isolate x with one operation.",
                [
                    ("حل x + 5 = 12", "Solve x + 5 = 12", "Find x when x + 5 = 12.", "Beginner", "7"),
                    ("حل 3x = 21", "Solve 3x = 21", "Find x when 3x = 21.", "Beginner", "7"),
                ]),
                ("معادلات من خطوتين", "Two-step equations", "Undo addition first, then multiplication.",
                [
                    ("حل 2x - 3 = 11", "Solve 2x - 3 = 11", "Find x when 2x - 3 = 11.", "Intermediate", "7"),
                    ("حل 5x + 4 = 3x + 10", "Solve 5x + 4 = 3x + 10", "Find x when 5x + 4 = 3x + 10.", "Advanced", "3"),
                ]),
            ];
        }

        var unit = new CurriculumUnit(teacherId, subject, Grade, unitAr, unitEn, descAr, descEn, 1, "Published", now.AddDays(-20));
        db.CurriculumUnits.Add(unit);
        for (var l = 0; l < lessons.Length; l++)
        {
            var x = lessons[l];
            var lesson = new CurriculumLesson(unit.Id, x.Ar, x.En, x.Summary, x.Summary, l + 1, "Published", now.AddDays(-20 + l));
            db.CurriculumLessons.Add(lesson);
            for (var q = 0; q < x.Problems.Length; q++)
            {
                var pr = x.Problems[q];
                db.CurriculumProblems.Add(new CurriculumProblem(lesson.Id, pr.Ar, pr.En, pr.Statement, pr.Statement, pr.Difficulty,
                    x.En, "[]", pr.Answer, "[]", "[]", null, null, q + 1, now.AddDays(-20 + l)));
            }
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>The topic list, the students' grammar progress, and Mona's passages (one reviewed and published, one draft).</summary>
    private async Task FillGrammarAsync(Guid schoolId, List<Pupil> students, DateTime now, CancellationToken ct)
    {
        var topics = await GrammarCatalog.LoadEntriesAsync(new TeachingAiRepository(db), now, ct);
        // The demo student's own account starts the coach fresh, so a demo shows every step from "New".
        var demoEmail = User.NormalizeEmail(SeedContent.Load().School.DemoStudentEmail);
        var demo = await db.Users.Where(u => u.Email == demoEmail).Select(u => u.Id).SingleOrDefaultAsync(ct);
        students = students.Where(s => s.Id != demo).ToList();
        var ids = students.Select(s => s.Id).ToList();
        if (!await db.GrammarProgress.AnyAsync(g => ids.Contains(g.StudentId), ct))
        {
            for (var i = 0; i < students.Count; i++)
                for (var t = 0; t < Math.Min(topics.Count, 5); t++)
                {
                    var level = (i * 7 + t * 3) % 10; // a spread of levels: a few struggling, most practising, some mastered
                    if (level == 0 && t > 2) continue;
                    var right = 1 + level;
                    var wrong = Math.Max(0, 6 - level);
                    int? quick = level >= 4 ? Math.Min(5, 1 + level / 2) : null;
                    db.GrammarProgress.Add(new GrammarProgress
                    {
                        StudentId = students[i].Id, TopicKey = topics[t].Key, RightSentences = right, WrongSentences = wrong,
                        Difficulty = Math.Min(5, 1 + right / 2), QuickCheckScore = quick,
                        Status = quick >= GrammarStatus.MasteredFrom ? GrammarStatus.Mastered : GrammarStatus.Practicing,
                        UpdatedUtc = now.AddDays(-(i % 6)).AddHours(-t),
                    });
                }
        }

        var mona = await db.Users.Where(u => u.Email == User.NormalizeEmail(ArabicTeacherEmail)).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(ct);
        if (mona is { } monaId && !await db.GrammarPassages.AnyAsync(g => g.OwnerId == monaId, ct))
        {
            var reviewed = new GrammarPassage
            {
                OwnerId = monaId, ByTeacher = true, SchoolId = schoolId, Grade = Grade, Title = "قطعة: الطالب المجتهد",
                SourceText = "كان الطالبُ مجتهدًا في دروسه. إنّ النجاحَ يحتاجُ إلى الاجتهاد.",
                SentencesJson = TeachingJson.Write(new List<ParsedSentence>
                {
                    new("كان الطالبُ مجتهدًا في دروسه",
                    [
                        new("كان", "فعل ناسخ", "مبني", "مبني على الفتح", "من الأفعال الناسخة", "gray"),
                        new("الطالبُ", "اسم كان", "مرفوع", "الضمة", "جاء بعد كان فهو اسمها", "blue"),
                        new("مجتهدًا", "خبر كان", "منصوب", "الفتحة", "كان تنصب الخبر", "green"),
                        new("في", "حرف جر", "مبني", "مبني على السكون", "", "gray"),
                        new("دروسه", "اسم مجرور", "مجرور", "الكسرة", "بعد حرف الجر", "orange"),
                    ]),
                    new("إنّ النجاحَ يحتاجُ إلى الاجتهاد",
                    [
                        new("إنّ", "حرف ناسخ", "مبني", "مبني على الفتح", "من الحروف الناسخة", "gray"),
                        new("النجاحَ", "اسم إنّ", "منصوب", "الفتحة", "إنّ تنصب الاسم", "green"),
                        new("يحتاجُ", "خبر إنّ", "مرفوع", "الضمة", "الجملة الفعلية في محل رفع خبر إنّ", "blue"),
                        new("إلى", "حرف جر", "مبني", "مبني على السكون", "", "gray"),
                        new("الاجتهاد", "اسم مجرور", "مجرور", "الكسرة", "بعد حرف الجر", "orange"),
                    ]),
                }),
                IsPublished = true, CreatedUtc = now.AddDays(-3), UpdatedUtc = now.AddDays(-2), PublishedUtc = now.AddDays(-2),
            };
            var draft = new GrammarPassage
            {
                OwnerId = monaId, ByTeacher = true, SchoolId = schoolId, Grade = Grade, Title = "قطعة: صباح في المدرسة",
                SourceText = "أصبح الجوُّ جميلًا. ظلّ الطلابُ نشيطين.",
                SentencesJson = TeachingJson.Write(new List<ParsedSentence>
                {
                    new("أصبح الجوُّ جميلًا",
                    [
                        new("أصبح", "فعل ناسخ", "مبني", "مبني على الفتح", "من أخوات كان", "gray"),
                        new("الجوُّ", "اسم كان", "مرفوع", "الضمة", "اسم الفعل الناسخ", "blue"),
                        new("جميلًا", "خبر كان", "منصوب", "الفتحة", "خبر الفعل الناسخ", "green"),
                    ]),
                }),
                CreatedUtc = now.AddHours(-6), UpdatedUtc = now.AddHours(-6),
            };
            db.GrammarPassages.AddRange(reviewed, draft);
            db.GrammarCorrections.AddRange(
                new GrammarCorrection { PassageId = reviewed.Id, TeacherId = monaId, Sentence = "كان الطالبُ مجتهدًا في دروسه", Word = "الطالبُ", AiRole = "فاعل", TeacherRole = "اسم كان", CreatedUtc = now.AddDays(-2) },
                new GrammarCorrection { PassageId = reviewed.Id, TeacherId = monaId, Sentence = "إنّ النجاحَ يحتاجُ إلى الاجتهاد", Word = "يحتاجُ", AiRole = "فعل مضارع", TeacherRole = "خبر إنّ", CreatedUtc = now.AddDays(-2) });
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>A demo teacher, with the demo students' password; null when there is no demo student to copy it from.</summary>
    private async Task<Guid?> EnsureTeacherAsync(Profile p, Guid schoolId, DateTime now, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(p.Email);
        var existing = await db.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).SingleOrDefaultAsync(cancellationToken);
        if (existing is not null) return existing;

        var demoEmail = User.NormalizeEmail(SeedContent.Load().School.DemoStudentEmail);
        var hash = await db.Users.Where(u => u.Email == demoEmail).Select(u => u.PasswordHash).SingleOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(hash)) return null;

        var user = User.Register(SeedIds.For("teacher", p.Key), email, hash, p.Name, p.Phone, now.AddDays(-30), UserRole.Teacher);
        user.ConfirmEmail();
        user.Approve();
        db.Users.Add(user);
        db.Teachers.Add(new Teacher(user.Id, schoolId, p.Subjects, [Grade]));
        await db.SaveChangesAsync(cancellationToken);
        return user.Id;
    }

    /// <summary>The demo school's Grade 9 classes, made from the students' class names when missing.</summary>
    private async Task<List<SchoolClass>> EnsureClassesAsync(Guid schoolId, DateTime now, CancellationToken cancellationToken)
    {
        var names = await db.Students.AsNoTracking()
            .Where(s => s.SchoolId == schoolId && s.Grade == Grade && s.ClassName != null)
            .Select(s => s.ClassName!).Distinct().ToListAsync(cancellationToken);
        var classes = await db.SchoolClasses.Where(c => c.SchoolId == schoolId && c.Grade == Grade).ToListAsync(cancellationToken);
        var codes = (await db.SchoolClasses.Select(c => c.JoinCode).ToListAsync(cancellationToken)).ToHashSet();
        foreach (var name in names.Where(n => classes.All(c => c.Name != n)).Order())
        {
            string code;
            do code = ClassCodes.Random(); while (!codes.Add(code));
            var created = new SchoolClass(schoolId, Grade, name, code, now);
            db.SchoolClasses.Add(created);
            classes.Add(created);
        }
        await db.SaveChangesAsync(cancellationToken);
        return classes.OrderBy(c => c.Name).ToList();
    }
}
