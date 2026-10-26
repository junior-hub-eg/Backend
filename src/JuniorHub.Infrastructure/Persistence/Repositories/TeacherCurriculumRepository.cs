using System.Text;
using JuniorHub.Application.Teachers;
using JuniorHub.Domain.Teaching;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Persistence.Repositories;

internal sealed class TeacherCurriculumRepository(JuniorHubDbContext db) : ITeacherCurriculumRepository
{
    public async Task<IReadOnlyList<CurriculumUnitDto>> GetCurriculumAsync(string? subject, int? grade, CancellationToken cancellationToken)
    {
        var unitQuery = db.CurriculumUnits.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(subject))
        {
            var names = CurriculumSubjects.Names(subject);
            unitQuery = unitQuery.Where(u => names.Contains(u.Subject.ToLower()));
        }
        if (grade.HasValue)
            unitQuery = unitQuery.Where(u => u.Grade == grade.Value);

        var units = await unitQuery.OrderBy(u => u.OrderIndex).ToListAsync(cancellationToken);
        var unitIds = units.Select(u => u.Id).ToList();

        var lessons = await db.CurriculumLessons.AsNoTracking()
            .Where(l => unitIds.Contains(l.UnitId))
            .OrderBy(l => l.OrderIndex)
            .ToListAsync(cancellationToken);

        var lessonIds = lessons.Select(l => l.Id).ToList();
        var problems = await db.CurriculumProblems.AsNoTracking()
            .Where(p => lessonIds.Contains(p.LessonId))
            .OrderBy(p => p.OrderIndex)
            .ToListAsync(cancellationToken);

        return units.Select(u =>
        {
            var uLessons = lessons.Where(l => l.UnitId == u.Id).Select(l =>
            {
                var lProblems = problems.Where(p => p.LessonId == l.Id).Select(p =>
                    new CurriculumProblemDto(
                        p.Id, p.LessonId, p.TitleAr, p.TitleEn, p.StatementAr, p.StatementEn, p.Difficulty, p.Topic,
                        p.StepsJson, p.Answer, p.AcceptedFormatsJson, p.HintsJson, p.SimulationType, p.SimulationParamsJson, p.OrderIndex)
                ).ToList();

                return new CurriculumLessonDto(l.Id, l.UnitId, l.TitleAr, l.TitleEn, l.SummaryAr, l.SummaryEn, l.OrderIndex, l.Status, lProblems, l.VideoUrl, l.ShortVideoUrl);
            }).ToList();

            return new CurriculumUnitDto(u.Id, u.Subject, u.Grade, u.TitleAr, u.TitleEn, u.DescriptionAr, u.DescriptionEn, u.OrderIndex, u.Status, uLessons);
        }).ToList();
    }

    public Task<CurriculumUnit?> GetUnitTrackedAsync(Guid unitId, CancellationToken cancellationToken) =>
        db.CurriculumUnits.SingleOrDefaultAsync(u => u.Id == unitId, cancellationToken);

    public void AddUnit(CurriculumUnit unit) => db.CurriculumUnits.Add(unit);

    public Task<CurriculumLesson?> GetLessonTrackedAsync(Guid lessonId, CancellationToken cancellationToken) =>
        db.CurriculumLessons.SingleOrDefaultAsync(l => l.Id == lessonId, cancellationToken);

    public void AddLesson(CurriculumLesson lesson) => db.CurriculumLessons.Add(lesson);

    public Task<CurriculumProblem?> GetProblemTrackedAsync(Guid problemId, CancellationToken cancellationToken) =>
        db.CurriculumProblems.SingleOrDefaultAsync(p => p.Id == problemId, cancellationToken);

    public void AddProblem(CurriculumProblem problem) => db.CurriculumProblems.Add(problem);

    public void AddAttempt(StudentProblemAttempt attempt) => db.StudentProblemAttempts.Add(attempt);

    public async Task<IReadOnlyList<StudentProblemAttempt>> GetProblemAttemptsAsync(Guid problemId, CancellationToken cancellationToken) =>
        await db.StudentProblemAttempts.AsNoTracking()
            .Where(a => a.ProblemId == problemId)
            .OrderByDescending(a => a.AttemptedUtc)
            .ToListAsync(cancellationToken);

    public async Task<GradebookDto> GetClassGradebookAsync(Guid classId, Guid? unitId, string? tab, CancellationToken cancellationToken)
    {
        var schoolClass = await db.SchoolClasses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);
        var className = schoolClass?.Name ?? "Class";

        var members = await db.ClassMemberships.AsNoTracking()
            .Where(m => m.ClassId == classId)
            .ToListAsync(cancellationToken);

        var memberStudentIds = members.Select(m => m.StudentId).ToList();
        var memberStudents = await db.Students.AsNoTracking()
            .Include(s => s.User)
            .Where(s => memberStudentIds.Contains(s.Id))
            .ToListAsync(cancellationToken);

        var assignments = await db.Assignments.AsNoTracking()
            .Where(a => a.ClassId == classId)
            .OrderBy(a => a.DueUtc)
            .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = await db.AssignmentSubmissions.AsNoTracking()
            .Where(s => assignmentIds.Contains(s.AssignmentId))
            .ToListAsync(cancellationToken);

        var columns = assignments.Select(a => new GradebookColumnDto(a.Id, a.Title, a.MaxPoints)).ToList();
        if (columns.Count == 0)
        {
            // Default demo columns if no assignments yet
            columns =
            [
                new GradebookColumnDto(Guid.NewGuid(), "Assignment 1", 100),
                new GradebookColumnDto(Guid.NewGuid(), "Assignment 2", 100),
                new GradebookColumnDto(Guid.NewGuid(), "Quiz 1", 100),
            ];
        }

        var rows = new List<GradebookRowDto>();
        foreach (var m in members)
        {
            var studentScores = new List<decimal?>();
            foreach (var col in columns)
            {
                var sub = submissions.FirstOrDefault(s => s.AssignmentId == col.Id && s.StudentId == m.StudentId);
                studentScores.Add(sub?.Score);
            }

            var studentName = memberStudents.FirstOrDefault(s => s.Id == m.StudentId)?.User?.FullName ?? "Student";
            var validScores = studentScores.Where(s => s.HasValue).Select(s => s!.Value).ToList();
            var avg = validScores.Count > 0 ? (decimal?)Math.Round(validScores.Average(), 1) : null;
            rows.Add(new GradebookRowDto(m.StudentId, studentName, studentScores, avg));
        }

        var colAverages = columns.Select((col, idx) =>
        {
            var valid = rows.Select(r => r.Scores[idx]).Where(s => s.HasValue).Select(s => s!.Value).ToList();
            return valid.Count > 0 ? (decimal?)Math.Round(valid.Average(), 1) : null;
        }).ToList();

        return new GradebookDto(classId, className, columns, rows, colAverages);
    }

    public async Task<byte[]> ExportClassGradebookCsvAsync(Guid classId, Guid? unitId, string? tab, CancellationToken cancellationToken)
    {
        var gradebook = await GetClassGradebookAsync(classId, unitId, tab, cancellationToken);
        var sb = new StringBuilder();

        // Header: Student, Col1, Col2, ..., Average
        sb.Append("Student");
        foreach (var col in gradebook.Columns)
        {
            sb.Append($",\"{col.Title.Replace("\"", "\"\"")}\"");
        }
        sb.AppendLine(",Average");

        // Rows
        foreach (var row in gradebook.Rows)
        {
            sb.Append($"\"{row.StudentName.Replace("\"", "\"\"")}\"");
            foreach (var score in row.Scores)
            {
                sb.Append($",{(score.HasValue ? score.Value.ToString() : "-")}");
            }
            sb.AppendLine($",{(row.Average.HasValue ? row.Average.Value.ToString() : "-")}");
        }

        // Averages row
        sb.Append("Average");
        foreach (var avg in gradebook.ColumnAverages)
        {
            sb.Append($",{(avg.HasValue ? avg.Value.ToString() : "-")}");
        }
        sb.AppendLine(",");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    public async Task EnsureSeedCurriculumAsync(CancellationToken cancellationToken)
    {
        if (await db.CurriculumUnits.AnyAsync(cancellationToken)) return;

        var now = DateTime.UtcNow;

        // Seed Unit 1: Algebra & Quadratic Functions (Grade 10, Mathematics)
        var unit1 = new CurriculumUnit(
            null,
            "mathematics",
            10,
            "الجبر والدوال التربيعية",
            "Algebra & Quadratic Functions",
            "فهم الدوال التربيعية وطرق حل المعادلات بالتحليل والقانون العام",
            "Understanding quadratic functions, factoring methods, and quadratic formula",
            1,
            "Published",
            now);
        db.CurriculumUnits.Add(unit1);

        var lesson1 = new CurriculumLesson(
            unit1.Id,
            "حل المعادلات التربيعية بالتحليل",
            "Solving Quadratic Equations by Factoring",
            "طرق تحليل المقدار الثلاثي البسيط وغير البسيط واستخراج الجذور",
            "Factoring trinomials and extracting roots using zero product property",
            1,
            "Published",
            now);
        db.CurriculumLessons.Add(lesson1);

        var prob1 = new CurriculumProblem(
            lesson1.Id,
            "حل المعادلة التربيعية x² - 5x + 6 = 0",
            "Solve Quadratic Equation x^2 - 5x + 6 = 0",
            "أوجد قيم x التي تحقق المعادلة التربيعية الآتية:\nx² - 5x + 6 = 0",
            "Find values of x that satisfy the quadratic equation:\nx^2 - 5x + 6 = 0",
            "Beginner",
            "Algebra",
            "[{\"order\":1,\"textAr\":\"ابحث عن عددين حاصل ضربهما 6 ومجموعهما -5\",\"textEn\":\"Find two numbers with product 6 and sum -5\"},{\"order\":2,\"textAr\":\"حلل المعادلة: (x - 2)(x - 3) = 0\",\"textEn\":\"Factor: (x - 2)(x - 3) = 0\"},{\"order\":3,\"textAr\":\"إذن الجذور هي x = 2 أو x = 3\",\"textEn\":\"Therefore roots are x = 2 or x = 3\"}]",
            "2, 3",
            "[\"2, 3\",\"2,3\",\"3, 2\",\"3,2\",\"x=2, x=3\",\"x=3, x=2\",\"{2, 3}\",\"{3, 2}\"]",
            "[\"تذكر أن -2 × -3 = 6 وأن (-2) + (-3) = -5\",\"استخدم خاصية الضرب الصفري: إذا كان a × b = 0 فإن a = 0 أو b = 0\"]",
            "GraphingCalculator",
            "{\"equation\":\"x^2 - 5x + 6\",\"roots\":[2,3],\"vertex\":{\"x\":2.5,\"y\":-0.25}}",
            1,
            now);
        db.CurriculumProblems.Add(prob1);

        var prob2 = new CurriculumProblem(
            lesson1.Id,
            "حل المعادلة التربيعية x² + 4x - 12 = 0",
            "Solve Quadratic Equation x^2 + 4x - 12 = 0",
            "أوجد قيم x للمعادلة التربيعية:\nx² + 4x - 12 = 0",
            "Find values of x for the quadratic equation:\nx^2 + 4x - 12 = 0",
            "Intermediate",
            "Algebra",
            "[{\"order\":1,\"textAr\":\"ابحث عن عددين حاصل ضربهما -12 ومجموعهما +4\",\"textEn\":\"Find two numbers with product -12 and sum +4\"},{\"order\":2,\"textAr\":\"التحليل: (x + 6)(x - 2) = 0\",\"textEn\":\"Factoring: (x + 6)(x - 2) = 0\"},{\"order\":3,\"textAr\":\"الجذور هي x = -6 أو x = 2\",\"textEn\":\"Roots: x = -6 or x = 2\"}]",
            "-6, 2",
            "[\"-6, 2\",\"-6,2\",\"2, -6\",\"2,-6\",\"x=-6, x=2\",\"x=2, x=-6\"]",
            "[\"العددان هما 6 و -2\",\"تأكد من إشارة كل جذر بعد مساواته بالصفر\"]",
            "GraphingCalculator",
            "{\"equation\":\"x^2 + 4x - 12\",\"roots\":[-6,2],\"vertex\":{\"x\":-2,\"y\":-16}}",
            2,
            now);
        db.CurriculumProblems.Add(prob2);

        var lesson2 = new CurriculumLesson(
            unit1.Id,
            "القانون العام والمميز",
            "Quadratic Formula & Discriminant",
            "استخدام القانون العام لحل أي معادلة تربيعية وحساب نوع الجذور عبر المميز",
            "Using quadratic formula and discriminant to determine number and type of roots",
            2,
            "Published",
            now);
        db.CurriculumLessons.Add(lesson2);

        var prob3 = new CurriculumProblem(
            lesson2.Id,
            "حساب مميز المعادلة 2x² + 3x - 5 = 0",
            "Calculate Discriminant for 2x^2 + 3x - 5 = 0",
            "احسب قيمة المميز Δ = b² - 4ac للمعادلة:\n2x² + 3x - 5 = 0",
            "Calculate value of discriminant Δ = b^2 - 4ac for:\n2x^2 + 3x - 5 = 0",
            "Intermediate",
            "Algebra",
            "[{\"order\":1,\"textAr\":\"حدد المعاملات: a = 2, b = 3, c = -5\",\"textEn\":\"Identify coefficients: a = 2, b = 3, c = -5\"},{\"order\":2,\"textAr\":\"احسب b² = 3² = 9\",\"textEn\":\"Calculate b^2 = 3^2 = 9\"},{\"order\":3,\"textAr\":\"احسب 4ac = 4 × 2 × (-5) = -40\",\"textEn\":\"Calculate 4ac = 4 * 2 * (-5) = -40\"},{\"order\":4,\"textAr\":\"المميز = 9 - (-40) = 49\",\"textEn\":\"Discriminant = 9 - (-40) = 49\"}]",
            "49",
            "[\"49\",\"Δ=49\",\"delta=49\"]",
            "[\"تذكر: القانون هو b² - 4ac\",\"انتبه لإشارة السالب عند ضرب 4 × 2 × (-5)\"]",
            null,
            null,
            1,
            now);
        db.CurriculumProblems.Add(prob3);

        // Seed Unit 2: Geometry & Trigonometry
        var unit2 = new CurriculumUnit(
            null,
            "mathematics",
            10,
            "الهندسة وحساب المثلثات",
            "Geometry & Trigonometry",
            "نظرية فيثاغورس، النسب المثلثية، وتطبيقاتها في المثلثات القائمة",
            "Pythagorean theorem, trigonometric ratios, and applications in right triangles",
            2,
            "Published",
            now);
        db.CurriculumUnits.Add(unit2);

        var lesson3 = new CurriculumLesson(
            unit2.Id,
            "نظرية فيثاغورس وتطبيقاتها",
            "Pythagorean Theorem",
            "حساب أطوال أضلاع المثلث القائم الزاوية",
            "Calculating side lengths in right triangles",
            1,
            "Published",
            now);
        db.CurriculumLessons.Add(lesson3);

        var prob4 = new CurriculumProblem(
            lesson3.Id,
            "إيجاد طول الوتر في مثلث أطوال ضلعيه 6 و 8",
            "Find Hypotenuse of Right Triangle with Legs 6 and 8",
            "في مثلث قائم الزاوية، إذا كان طولا ضلعي القائمة 6 سم و 8 سم، فما هو طول الوتر؟",
            "In a right triangle with legs of length 6 cm and 8 cm, what is the length of the hypotenuse?",
            "Beginner",
            "Geometry",
            "[{\"order\":1,\"textAr\":\"طبق نظرية فيثاغورس: c² = a² + b²\",\"textEn\":\"Apply Pythagorean theorem: c^2 = a^2 + b^2\"},{\"order\":2,\"textAr\":\"c² = 6² + 8² = 36 + 64 = 100\",\"textEn\":\"c^2 = 36 + 64 = 100\"},{\"order\":3,\"textAr\":\"c = √100 = 10 سم\",\"textEn\":\"c = sqrt(100) = 10 cm\"}]",
            "10",
            "[\"10\",\"10 cm\",\"10سم\",\"c=10\"]",
            "[\"ربع الضلعين أولاً ثم اجمع الناتجين\",\"الوتر هو الجذر التربيعي لمجموع المربعين\"]",
            "TriangleGeometry",
            "{\"a\":6,\"b\":8,\"c\":10,\"angle\":90}",
            1,
            now);
        db.CurriculumProblems.Add(prob4);

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<StudentCurriculumTreeDto> GetStudentCurriculumTreeAsync(Guid? studentId, string? subject, int? grade, CancellationToken cancellationToken)
    {
        var unitQuery = db.CurriculumUnits.AsNoTracking().Where(u => u.Status == "Published");
        if (!string.IsNullOrWhiteSpace(subject))
        {
            var names = CurriculumSubjects.Names(subject);
            unitQuery = unitQuery.Where(u => names.Contains(u.Subject.ToLower()));
        }
        if (grade.HasValue)
            unitQuery = unitQuery.Where(u => u.Grade == grade.Value);

        var units = await unitQuery.OrderBy(u => u.OrderIndex).ToListAsync(cancellationToken);
        var unitIds = units.Select(u => u.Id).ToList();

        var lessons = await db.CurriculumLessons.AsNoTracking()
            .Where(l => unitIds.Contains(l.UnitId) && l.Status == "Published")
            .OrderBy(l => l.OrderIndex)
            .ToListAsync(cancellationToken);

        var lessonIds = lessons.Select(l => l.Id).ToList();
        var problems = await db.CurriculumProblems.AsNoTracking()
            .Where(p => lessonIds.Contains(p.LessonId))
            .OrderBy(p => p.OrderIndex)
            .ToListAsync(cancellationToken);

        var problemIds = problems.Select(p => p.Id).ToList();

        var attemptsMap = new Dictionary<Guid, List<StudentProblemAttempt>>();
        if (studentId.HasValue && problemIds.Count > 0)
        {
            var attempts = await db.StudentProblemAttempts.AsNoTracking()
                .Where(a => a.StudentId == studentId.Value && problemIds.Contains(a.ProblemId))
                .ToListAsync(cancellationToken);

            foreach (var a in attempts)
            {
                if (!attemptsMap.TryGetValue(a.ProblemId, out var list))
                {
                    list = [];
                    attemptsMap[a.ProblemId] = list;
                }
                list.Add(a);
            }
        }

        var totalCompletedProblems = 0;

        var unitDtos = units.Select(u =>
        {
            var uLessons = lessons.Where(l => l.UnitId == u.Id).Select(l =>
            {
                var lProblems = problems.Where(p => p.LessonId == l.Id).Select(p =>
                {
                    var pAttempts = attemptsMap.GetValueOrDefault(p.Id, []);
                    var bestScore = pAttempts.Count > 0 ? (int?)pAttempts.Max(a => a.Score) : null;
                    var isCompleted = bestScore >= 80;
                    if (isCompleted) Interlocked.Increment(ref totalCompletedProblems);

                    return new StudentCurriculumProblemDto(
                        p.Id, p.LessonId, p.TitleAr, p.TitleEn, p.Difficulty, p.Topic, p.OrderIndex,
                        isCompleted, bestScore, pAttempts.Count);
                }).ToList();

                var completedInLesson = lProblems.Count(p => p.IsCompleted);
                return new StudentCurriculumLessonDto(
                    l.Id, l.UnitId, l.TitleAr, l.TitleEn, l.SummaryAr, l.SummaryEn, l.OrderIndex,
                    l.Status, lProblems.Count, completedInLesson, lProblems);
            }).ToList();

            var completedLessons = uLessons.Count(l => l.TotalProblems > 0 && l.CompletedProblems == l.TotalProblems);
            return new StudentCurriculumUnitDto(
                u.Id, u.Subject, u.Grade, u.TitleAr, u.TitleEn, u.DescriptionAr, u.DescriptionEn,
                u.OrderIndex, u.Status, uLessons.Count, completedLessons, uLessons);
        }).ToList();

        return new StudentCurriculumTreeDto(
            subject ?? "mathematics",
            grade,
            unitDtos.Count,
            totalCompletedProblems,
            unitDtos);
    }

    public async Task<CurriculumProblemDetailDto?> GetProblemDetailAsync(Guid problemId, Guid? studentId, CancellationToken cancellationToken)
    {
        var p = await db.CurriculumProblems.AsNoTracking().FirstOrDefaultAsync(x => x.Id == problemId, cancellationToken);
        if (p is null) return null;

        var attempts = new List<ProblemAttemptHistoryDto>();
        bool isCompleted = false;
        int? bestScore = null;

        if (studentId.HasValue)
        {
            var dbAttempts = await db.StudentProblemAttempts.AsNoTracking()
                .Where(a => a.ProblemId == problemId && a.StudentId == studentId.Value)
                .OrderByDescending(a => a.AttemptedUtc)
                .ToListAsync(cancellationToken);

            attempts = dbAttempts.Select(a => new ProblemAttemptHistoryDto(
                a.Id, a.Score, a.TimeSeconds, a.ErrorStep, a.StepsJson, a.AttemptedUtc)).ToList();

            if (dbAttempts.Count > 0)
            {
                bestScore = dbAttempts.Max(a => a.Score);
                isCompleted = bestScore >= 80;
            }
        }

        return new CurriculumProblemDetailDto(
            p.Id, p.LessonId, p.TitleAr, p.TitleEn, p.StatementAr, p.StatementEn, p.Difficulty, p.Topic,
            p.StepsJson, p.Answer, p.AcceptedFormatsJson, p.HintsJson, p.SimulationType, p.SimulationParamsJson,
            p.OrderIndex, isCompleted, bestScore, attempts);
    }

    public async Task<StudentClassCurriculumDto> GetStudentClassCurriculumAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var student = await db.Students.AsNoTracking()
            .Include(s => s.School)
            .FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null)
            return new StudentClassCurriculumDto(null, null, null, null, [], [], []);

        var membership = await db.ClassMemberships.AsNoTracking()
            .FirstOrDefaultAsync(m => m.StudentId == studentId && m.Status == Domain.Enums.ClassMembershipStatus.Active, cancellationToken);

        Domain.Teaching.SchoolClass? schoolClass = null;
        if (membership is not null)
        {
            schoolClass = await db.SchoolClasses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == membership.ClassId, cancellationToken);
        }
        else if (student.Grade.HasValue && !string.IsNullOrWhiteSpace(student.ClassName))
        {
            schoolClass = await db.SchoolClasses.AsNoTracking()
                .FirstOrDefaultAsync(c => c.SchoolId == student.SchoolId && c.Grade == student.Grade.Value && c.Name == student.ClassName, cancellationToken);
        }

        var classId = schoolClass?.Id;
        var className = schoolClass?.Name ?? student.ClassName;
        var grade = schoolClass?.Grade ?? student.Grade;
        var schoolName = student.School?.Name;

        var teachers = await db.Teachers.AsNoTracking()
            .Include(t => t.User)
            .Where(t => t.SchoolId == student.SchoolId)
            .ToListAsync(cancellationToken);

        var teacherDtos = teachers
            .Where(t => grade == null || t.GradeList().Contains(grade.Value))
            .Select(t => new ClassTeacherSummaryDto(
                t.Id,
                t.User.FullName,
                t.SubjectList().Select(s => s.ToString()).ToList()))
            .ToList();

        var teacherIds = teachers.Select(t => t.Id).ToList();
        var unitsQuery = db.CurriculumUnits.AsNoTracking()
            .Where(u => u.Status == "Published");

        if (grade.HasValue)
            unitsQuery = unitsQuery.Where(u => u.Grade == grade.Value || (u.TeacherId != null && teacherIds.Contains(u.TeacherId.Value)));

        var units = await unitsQuery.OrderBy(u => u.OrderIndex).ToListAsync(cancellationToken);
        var unitIds = units.Select(u => u.Id).ToList();

        var lessons = await db.CurriculumLessons.AsNoTracking()
            .Where(l => unitIds.Contains(l.UnitId) && l.Status == "Published")
            .OrderBy(l => l.OrderIndex)
            .ToListAsync(cancellationToken);

        var publishedUnits = units.Select(u => new CurriculumUnitDto(
            u.Id, u.Subject, u.Grade, u.TitleAr, u.TitleEn, u.DescriptionAr, u.DescriptionEn, u.OrderIndex, u.Status,
            lessons.Where(l => l.UnitId == u.Id).Select(l => new CurriculumLessonDto(
                l.Id, l.UnitId, l.TitleAr, l.TitleEn, l.SummaryAr, l.SummaryEn, l.OrderIndex, l.Status, [], l.VideoUrl, l.ShortVideoUrl)).ToList()
        )).ToList();

        var assignmentDtos = new List<StudentAssignmentDto>();
        if (classId.HasValue)
        {
            var assignments = await db.Assignments.AsNoTracking()
                .Where(a => a.ClassId == classId.Value)
                .OrderBy(a => a.DueUtc)
                .ToListAsync(cancellationToken);

            var assignmentIds = assignments.Select(a => a.Id).ToList();
            var submissions = await db.AssignmentSubmissions.AsNoTracking()
                .Where(s => assignmentIds.Contains(s.AssignmentId) && s.StudentId == studentId)
                .ToListAsync(cancellationToken);

            var now = DateTime.UtcNow;
            foreach (var a in assignments)
            {
                var sub = submissions.FirstOrDefault(s => s.AssignmentId == a.Id);
                var status = sub switch
                {
                    { IsGraded: true } => AssignmentStatus.Graded,
                    { } when sub.SubmittedUtc > a.DueUtc => AssignmentStatus.Late,
                    { } => AssignmentStatus.Submitted,
                    null when now > a.DueUtc => AssignmentStatus.Missing,
                    _ => AssignmentStatus.NotStarted
                };

                assignmentDtos.Add(new StudentAssignmentDto(
                    a.Id,
                    a.ClassId,
                    className ?? "",
                    a.Subject,
                    a.Title,
                    a.Instructions,
                    a.OpenUtc,
                    a.DueUtc,
                    a.MaxPoints,
                    status,
                    sub?.Answer,
                    sub?.SubmittedUtc,
                    sub?.Score,
                    sub?.Feedback));
            }
        }

        return new StudentClassCurriculumDto(
            classId,
            className,
            grade,
            schoolName,
            teacherDtos,
            publishedUnits,
            assignmentDtos);
    }
}

/// <summary>
/// Units are stored with the subject as typed ("mathematics" in the shared seed, "Math" from the teacher pages); these
/// are the names that mean the same school subject.
/// </summary>
internal static class CurriculumSubjects
{
    private static readonly string[][] Same =
    [
        ["math", "mathematics", "maths"],
        ["language", "arabic", "arabic language"],
        ["science"],
        ["physics"],
    ];

    public static List<string> Names(string subject)
    {
        var s = subject.Trim().ToLowerInvariant();
        return (Same.FirstOrDefault(g => g.Contains(s)) ?? [s]).ToList();
    }
}
