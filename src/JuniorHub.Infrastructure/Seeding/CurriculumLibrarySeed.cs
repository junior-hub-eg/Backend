using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using JuniorHub.Domain.Teaching;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// A starter curriculum for every subject and grade (26 Oct 2026), so a teacher's "My Lessons &amp; Teaching Plan" and
/// the students' practice are never empty: two units of two lessons, each with two practice activities, written for the
/// grade's band (Grades 1-3, 4-6, ...). Only a subject and grade with no unit at all gets it, so a teacher's own plan is
/// never touched; the ids are fixed, so it runs again safely.
/// </summary>
internal sealed class CurriculumLibrarySeed(JuniorHubDbContext db, TimeProvider clock)
{
    private sealed record P(
        string En, string Ar, string StatementEn, string StatementAr, string Difficulty, string Topic, string Answer,
        string[] Accepted, (string En, string Ar)[] Steps, string[] Hints);

    private sealed record L(string En, string Ar, string SummaryEn, string SummaryAr, P[] Problems);

    private sealed record U(string En, string Ar, string DescriptionEn, string DescriptionAr, L[] Lessons);

    private sealed record Band(string Subject, int From, int To, U[] Units);

    /// <summary>Arabic stays readable in the stored JSON, like the rest of the curriculum.</summary>
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    /// <summary>
    /// The video of each shared lesson, by its English title (YouTube ids, checked as embeddable on 26 Oct 2026): the
    /// library's lessons and the first Grade 10 plan.
    /// </summary>
    private static readonly Dictionary<string, string> Videos = new()
    {
        ["Adding two numbers"] = "icyEBL9bzAc", ["Taking away"] = "ugmE47qWofc", ["Equal groups"] = "Z0fasaFZ25k", ["Shapes and sides"] = "eVeEOJuuKLc",
        ["Adding fractions"] = "-VGq31rGZlc", ["Decimals"] = "gD-h0HGurg8", ["Area of rectangles"] = "rSVMrPu0__U", ["Percentages"] = "6t3BXCzCyCA",
        ["One-step and two-step equations"] = "_y_Q3_B2Vh8", ["Word problems"] = "N_Kj3B2MGxs", ["Angles in a triangle"] = "_yRDwYYjgOY",
        ["The Pythagorean theorem"] = "pbf4lcJhIfI",
        ["Quadratic equations"] = "Z5MnP9da4EM", ["Exponents and logarithms"] = "9hc8Qs5OaLA", ["Derivatives"] = "9Yz-RCdS2Tg",
        ["Maximum and minimum"] = "UUpFCxylqPc",
        ["What plants need"] = "u46A0WKp2nk", ["Animal groups"] = "GfCRaUXlfiw", ["States of matter"] = "JQ4WduVp9k4", ["Light and sound"] = "uD3XdlWPHXE",
        ["The cell"] = "Pxujitlv8wc", ["Body systems"] = "9fxm85Fy4sQ", ["Atoms and elements"] = "e9GuJUaX0UM", ["Acids and bases"] = "t5eUOXm-wiE",
        ["Speed"] = "86xuTrYOdV8", ["Gravity and friction"] = "dsQ--UUVk5Y", ["Circuits"] = "1Cq4v1ZXeRs", ["Magnets"] = "oHMSgKKi3jc",
        ["Newton's second law"] = "hqdX7NroEHY", ["Energy"] = "ovoiJYsFmNk", ["Ohm's law"] = "HsLLq6Rm5tU", ["Electric power"] = "2eUjTpsF6-U",
        ["Sun and moon letters"] = "ymfpS6W0Lx4", ["Singular and plural"] = "Vr4SS-8zd8A", ["The nominal sentence"] = "sc4OP-q0lwM",
        ["The verbal sentence"] = "eJdkJU42JrQ",
        ["Kana and its sisters"] = "aXe1iRaVUYY", ["Inna and its sisters"] = "6exrOOT9chw", ["The simile"] = "Uk3cVd66fnE", ["Main idea"] = "XFeLqZgA1TI",
        ["Solving Quadratic Equations by Factoring"] = "Z5MnP9da4EM", ["Quadratic Formula & Discriminant"] = "i7idZfS8t8w",
        ["Pythagorean Theorem"] = "pbf4lcJhIfI",
        ["One-step equations"] = "l3XzepN03KQ", ["Two-step equations"] = "_y_Q3_B2Vh8", ["Subject and predicate: review"] = "sc4OP-q0lwM",
    };

    /// <summary>The units the teacher workspace seed adds to a teacher's own plan (TeacherWorkspaceSeed): their lessons get videos too.</summary>
    private static readonly string[] WorkspaceUnits = ["Linear equations", "Kana, Inna and their sisters"];

    /// <summary>A short vertical video (a YouTube Short) of each shared lesson, by its English title, checked like the videos.</summary>
    private static readonly Dictionary<string, string> Shorts = new()
    {
        ["Adding two numbers"] = "z9u7z0uuG14",
        ["Taking away"] = "Q2FklaHDv_M",
        ["Equal groups"] = "G7VGEjnF2Xc",
        ["Shapes and sides"] = "cGuwI8xKNoE",
        ["Adding fractions"] = "8WzpX-pamj0",
        ["Decimals"] = "n0EDtZyTaiA",
        ["Area of rectangles"] = "h7v2xInTpkA",
        ["Percentages"] = "kcjZo9IWQ3c",
        ["One-step and two-step equations"] = "PSa5r64vxPo",
        ["Word problems"] = "HbrmCmWsGCs",
        ["Angles in a triangle"] = "IrHG3-OLiBo",
        ["The Pythagorean theorem"] = "OEcseG0-B-w",
        ["Quadratic equations"] = "VU2rEcBBEbU",
        ["Exponents and logarithms"] = "DMwwM7wlRTw",
        ["Derivatives"] = "yi07_562lf8",
        ["Maximum and minimum"] = "m97Bk8-TfTE",
        ["What plants need"] = "GZOGfleqtEc",
        ["Animal groups"] = "ctUI5Wq7XJM",
        ["States of matter"] = "Mlv1IDfg4Rw",
        ["Light and sound"] = "FU6YQZbyS-Y",
        ["The cell"] = "6LiCRK12aNk",
        ["Body systems"] = "lZVMKFIMm_s",
        ["Atoms and elements"] = "70-NcblMIm8",
        ["Acids and bases"] = "N77hpLpkxkw",
        ["Speed"] = "T36QYW2s9Zg",
        ["Gravity and friction"] = "Xp_CxNJ3kdk",
        ["Circuits"] = "HdQ4y5FQvro",
        ["Magnets"] = "_B912lxTmHk",
        ["Newton's second law"] = "VayPVYAmeqo",
        ["Energy"] = "ziWWYi9-_t8",
        ["Ohm's law"] = "phPO-qfOhUI",
        ["Electric power"] = "ER7vlEYuTxs",
        ["Sun and moon letters"] = "w1_9hprWBdw",
        ["Singular and plural"] = "ARL3kaMlwnI",
        ["The nominal sentence"] = "VN1XLxde8WM",
        ["The verbal sentence"] = "KKTNwbsfEH8",
        ["Kana and its sisters"] = "3FlV-TJbFmw",
        ["Inna and its sisters"] = "--RaHqUDWcM",
        ["The simile"] = "AJPiApma4uU",
        ["Main idea"] = "SFLGAoAFuyE",
        ["Solving Quadratic Equations by Factoring"] = "VU2rEcBBEbU",
        ["Quadratic Formula & Discriminant"] = "Il_td53bexY",
        ["Pythagorean Theorem"] = "OEcseG0-B-w",
        ["One-step equations"] = "C8FEiMAd1i4",
        ["Two-step equations"] = "PSa5r64vxPo",
        ["Subject and predicate: review"] = "ku1aWZTqUuA",
    };

    private static string? ShortOf(string titleEn) =>
        Shorts.TryGetValue(titleEn.Trim(), out var id) ? $"https://www.youtube.com/shorts/{id}" : null;

    private static string? VideoOf(string titleEn) =>
        Videos.TryGetValue(titleEn.Trim(), out var id) ? $"https://www.youtube.com/watch?v={id}" : null;

    public async Task FillAsync(CancellationToken cancellationToken)
    {
        await AddVideosAsync(cancellationToken);

        var existing = (await db.CurriculumUnits.AsNoTracking().Select(u => new { u.Subject, u.Grade }).ToListAsync(cancellationToken))
            .Select(u => (Subject: Canonical(u.Subject), u.Grade))
            .ToHashSet();
        var now = clock.GetUtcNow().UtcDateTime;
        var added = false;

        foreach (var band in Bands)
            for (var grade = band.From; grade <= band.To; grade++)
            {
                if (existing.Contains((band.Subject, grade))) continue;
                Add(band, grade, now);
                added = true;
            }

        if (added) await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Shared and workspace-seeded lessons added before the videos get theirs; a lesson with a video keeps it, and a
    /// teacher's own lessons are never touched.
    /// </summary>
    private async Task AddVideosAsync(CancellationToken cancellationToken)
    {
        var titles = Videos.Keys.Union(Shorts.Keys).ToList();
        var lessons = await db.CurriculumLessons
            .Where(l => (l.VideoUrl == null || l.ShortVideoUrl == null) && titles.Contains(l.TitleEn)
                && db.CurriculumUnits.Any(u => u.Id == l.UnitId && (u.TeacherId == null || WorkspaceUnits.Contains(u.TitleEn))))
            .ToListAsync(cancellationToken);
        foreach (var lesson in lessons)
        {
            if (lesson.VideoUrl is null) lesson.SetVideo(VideoOf(lesson.TitleEn));
            if (lesson.ShortVideoUrl is null) lesson.SetShortVideo(ShortOf(lesson.TitleEn));
        }
        if (lessons.Count > 0) await db.SaveChangesAsync(cancellationToken);
    }

    private void Add(Band band, int grade, DateTime now)
    {
        var key = $"library-{band.Subject}-{grade}";
        for (var u = 0; u < band.Units.Length; u++)
        {
            var unit = band.Units[u];
            var unitRow = new CurriculumUnit(null, band.Subject, grade, unit.Ar, unit.En, unit.DescriptionAr, unit.DescriptionEn, u + 1, "Published", now)
            {
                Id = SeedIds.For("curriculum-unit", $"{key}-{u}"),
            };
            db.CurriculumUnits.Add(unitRow);

            for (var l = 0; l < unit.Lessons.Length; l++)
            {
                var lesson = unit.Lessons[l];
                var lessonRow = new CurriculumLesson(unitRow.Id, lesson.Ar, lesson.En, lesson.SummaryAr, lesson.SummaryEn, l + 1, "Published", now)
                {
                    Id = SeedIds.For("curriculum-lesson", $"{key}-{u}-{l}"),
                };
                lessonRow.SetVideo(VideoOf(lesson.En));
                lessonRow.SetShortVideo(ShortOf(lesson.En));
                db.CurriculumLessons.Add(lessonRow);

                for (var p = 0; p < lesson.Problems.Length; p++)
                {
                    var problem = lesson.Problems[p];
                    var steps = problem.Steps.Select((s, i) => new { order = i + 1, textAr = s.Ar, textEn = s.En });
                    db.CurriculumProblems.Add(new CurriculumProblem(
                        lessonRow.Id, problem.Ar, problem.En, problem.StatementAr, problem.StatementEn, problem.Difficulty, problem.Topic,
                        JsonSerializer.Serialize(steps, Json), problem.Answer, JsonSerializer.Serialize(problem.Accepted.Prepend(problem.Answer).Distinct(), Json),
                        JsonSerializer.Serialize(problem.Hints, Json), null, null, p + 1, now)
                    {
                        Id = SeedIds.For("curriculum-problem", $"{key}-{u}-{l}-{p}"),
                    });
                }
            }
        }
    }

    /// <summary>The subject names the teacher screens use ("Math" and "mathematics" are the same subject).</summary>
    private static string Canonical(string subject) => subject.Trim().ToLowerInvariant() switch
    {
        "math" or "mathematics" or "maths" => "math",
        "language" or "arabic" or "arabic language" => "language",
        var s => s,
    };

    private static readonly Band[] Bands =
    [
        new("math", 1, 3,
        [
            new("Adding and Subtracting", "الجمع والطرح", "Adding and taking away numbers up to 1000.", "جمع الأعداد وطرحها حتى ١٠٠٠.",
            [
                new("Adding two numbers", "جمع عددين", "Add tens and ones, then regroup when a column passes 9.", "اجمع الآحاد ثم العشرات، واحمل عندما يزيد العمود عن ٩.",
                [
                    new("Add 47 + 25", "اجمع ٤٧ + ٢٥", "Sara has 47 stickers and gets 25 more. How many stickers does she have?", "مع سارة ٤٧ ملصقًا وأخذت ٢٥ ملصقًا آخر. كم ملصقًا معها الآن؟",
                        "Beginner", "Addition", "72", ["٧٢"], [("Ones: 7 + 5 = 12, write 2 carry 1.", "الآحاد: ٧ + ٥ = ١٢، نكتب ٢ ونحمل ١."), ("Tens: 4 + 2 + 1 = 7.", "العشرات: ٤ + ٢ + ١ = ٧."), ("The answer is 72.", "الناتج ٧٢.")],
                        ["ابدأ بجمع الآحاد."]),
                    new("Add 138 + 256", "اجمع ١٣٨ + ٢٥٦", "Find the sum: 138 + 256.", "أوجد ناتج الجمع: ١٣٨ + ٢٥٦.",
                        "Intermediate", "Addition", "394", ["٣٩٤"], [("Ones: 8 + 6 = 14, write 4 carry 1.", "الآحاد: ٨ + ٦ = ١٤، نكتب ٤ ونحمل ١."), ("Tens: 3 + 5 + 1 = 9.", "العشرات: ٣ + ٥ + ١ = ٩."), ("Hundreds: 1 + 2 = 3, so 394.", "المئات: ١ + ٢ = ٣، إذن ٣٩٤.")],
                        ["رتّب الأعداد في أعمدة: آحاد وعشرات ومئات."]),
                ]),
                new("Taking away", "الطرح", "Subtract and borrow from the next column when needed.", "اطرح واستلف من العمود التالي عند الحاجة.",
                [
                    new("Subtract 63 − 28", "اطرح ٦٣ − ٢٨", "A class has 63 pencils and uses 28. How many are left?", "في الفصل ٦٣ قلمًا واستُخدم منها ٢٨. كم قلمًا بقي؟",
                        "Beginner", "Subtraction", "35", ["٣٥"], [("3 is less than 8, so borrow: 13 − 8 = 5.", "٣ أصغر من ٨، نستلف: ١٣ − ٨ = ٥."), ("Tens: 5 − 2 = 3.", "العشرات: ٥ − ٢ = ٣."), ("35 pencils are left.", "بقي ٣٥ قلمًا.")],
                        ["استلف عشرة من خانة العشرات."]),
                    new("Missing number", "العدد الناقص", "What number makes this true: ___ + 45 = 100?", "ما العدد الذي يجعل الجملة صحيحة: ___ + ٤٥ = ١٠٠؟",
                        "Intermediate", "Subtraction", "55", ["٥٥"], [("The missing number is 100 − 45.", "العدد الناقص = ١٠٠ − ٤٥."), ("100 − 45 = 55.", "١٠٠ − ٤٥ = ٥٥.")],
                        ["الطرح عكس الجمع."]),
                ]),
            ]),
            new("Multiplication and Shapes", "الضرب والأشكال", "Times tables and simple shapes around us.", "جدول الضرب والأشكال البسيطة من حولنا.",
            [
                new("Equal groups", "المجموعات المتساوية", "Multiplication is adding equal groups.", "الضرب هو جمع مجموعات متساوية.",
                [
                    new("Boxes of apples", "صناديق التفاح", "There are 4 boxes with 6 apples in each. How many apples are there?", "هناك ٤ صناديق في كل منها ٦ تفاحات. كم تفاحة في المجموع؟",
                        "Beginner", "Multiplication", "24", ["٢٤"], [("4 groups of 6: 4 × 6.", "٤ مجموعات من ٦: ٤ × ٦."), ("4 × 6 = 24 apples.", "٤ × ٦ = ٢٤ تفاحة.")],
                        ["اجمع ٦ أربع مرات."]),
                    new("Share the sweets", "توزيع الحلوى", "Share 20 sweets equally between 5 children. How many does each get?", "وزّع ٢٠ قطعة حلوى بالتساوي على ٥ أطفال. كم قطعة لكل طفل؟",
                        "Intermediate", "Division", "4", ["٤"], [("20 ÷ 5 means 20 shared into 5 groups.", "٢٠ ÷ ٥ يعني توزيع ٢٠ على ٥ مجموعات."), ("5 × 4 = 20, so each child gets 4.", "٥ × ٤ = ٢٠، إذن لكل طفل ٤.")],
                        ["فكّر: ٥ × ؟ = ٢٠"]),
                ]),
                new("Shapes and sides", "الأشكال وأضلاعها", "Count the sides and corners of flat shapes.", "عدّ أضلاع الأشكال المسطحة ورؤوسها.",
                [
                    new("Sides of a hexagon", "أضلاع السداسي", "How many sides does a hexagon have?", "كم ضلعًا للشكل السداسي؟",
                        "Beginner", "Geometry", "6", ["٦", "six", "ستة"], [("Hexa means six.", "سداسي يعني ستة."), ("A hexagon has 6 sides.", "للسداسي ٦ أضلاع.")],
                        ["عدّ أضلاع خلية النحل."]),
                    new("Perimeter of a square", "محيط المربع", "A square has sides of 5 cm. What is its perimeter?", "مربع طول ضلعه ٥ سم. ما محيطه؟",
                        "Intermediate", "Geometry", "20", ["20 cm", "٢٠", "٢٠ سم"], [("A square has 4 equal sides.", "للمربع ٤ أضلاع متساوية."), ("5 + 5 + 5 + 5 = 20 cm.", "٥ + ٥ + ٥ + ٥ = ٢٠ سم.")],
                        ["المحيط هو مجموع أطوال الأضلاع."]),
                ]),
            ]),
        ]),
        new("math", 4, 6,
        [
            new("Fractions and Decimals", "الكسور والأعداد العشرية", "Parts of a whole, written as fractions and decimals.", "أجزاء الكل مكتوبة ككسور وأعداد عشرية.",
            [
                new("Adding fractions", "جمع الكسور", "Use the same denominator, then add the numerators.", "وحّد المقامات ثم اجمع البسوط.",
                [
                    new("Add 1/4 + 2/4", "اجمع ١/٤ + ٢/٤", "Find 1/4 + 2/4.", "أوجد ١/٤ + ٢/٤.",
                        "Beginner", "Fractions", "3/4", ["٣/٤", "0.75"], [("The denominators are the same: 4.", "المقامان متساويان: ٤."), ("Add the numerators: 1 + 2 = 3, so 3/4.", "نجمع البسطين: ١ + ٢ = ٣، إذن ٣/٤.")],
                        ["لا تجمع المقامات."]),
                    new("Add 1/2 + 1/3", "اجمع ١/٢ + ١/٣", "Find 1/2 + 1/3.", "أوجد ١/٢ + ١/٣.",
                        "Intermediate", "Fractions", "5/6", ["٥/٦"], [("The common denominator is 6.", "المقام المشترك ٦."), ("1/2 = 3/6 and 1/3 = 2/6.", "١/٢ = ٣/٦ و١/٣ = ٢/٦."), ("3/6 + 2/6 = 5/6.", "٣/٦ + ٢/٦ = ٥/٦.")],
                        ["ابحث عن أصغر عدد يقبل القسمة على ٢ و٣."]),
                ]),
                new("Decimals", "الأعداد العشرية", "Tenths and hundredths, and how to add them.", "الأعشار والأجزاء من مئة وكيف نجمعها.",
                [
                    new("Add 2.5 + 1.75", "اجمع ٢٫٥ + ١٫٧٥", "Find 2.5 + 1.75.", "أوجد ٢٫٥ + ١٫٧٥.",
                        "Beginner", "Decimals", "4.25", ["٤٫٢٥", "4,25"], [("Line up the decimal points: 2.50 + 1.75.", "رتّب الفواصل: ٢٫٥٠ + ١٫٧٥."), ("2.50 + 1.75 = 4.25.", "٢٫٥٠ + ١٫٧٥ = ٤٫٢٥.")],
                        ["أضف صفرًا: ٢٫٥ = ٢٫٥٠"]),
                    new("Fraction to decimal", "من كسر إلى عدد عشري", "Write 3/5 as a decimal.", "اكتب ٣/٥ في صورة عدد عشري.",
                        "Intermediate", "Decimals", "0.6", ["٠٫٦", ".6"], [("3/5 = 6/10.", "٣/٥ = ٦/١٠."), ("6/10 = 0.6.", "٦/١٠ = ٠٫٦.")],
                        ["اضرب البسط والمقام في ٢."]),
                ]),
            ]),
            new("Area and Percentages", "المساحة والنسبة المئوية", "Measuring flat shapes and parts out of 100.", "قياس الأشكال المسطحة والأجزاء من ١٠٠.",
            [
                new("Area of rectangles", "مساحة المستطيل", "Area = length × width.", "المساحة = الطول × العرض.",
                [
                    new("A garden's area", "مساحة حديقة", "A garden is 8 m long and 5 m wide. What is its area?", "حديقة طولها ٨ م وعرضها ٥ م. ما مساحتها؟",
                        "Beginner", "Area", "40", ["40 m²", "٤٠", "٤٠ م²"], [("Area = length × width.", "المساحة = الطول × العرض."), ("8 × 5 = 40 m².", "٨ × ٥ = ٤٠ م².")],
                        ["المساحة تقاس بالمتر المربع."]),
                    new("Find the width", "أوجد العرض", "A rectangle has area 36 cm² and length 9 cm. What is its width?", "مستطيل مساحته ٣٦ سم² وطوله ٩ سم. ما عرضه؟",
                        "Intermediate", "Area", "4", ["4 cm", "٤", "٤ سم"], [("Width = area ÷ length.", "العرض = المساحة ÷ الطول."), ("36 ÷ 9 = 4 cm.", "٣٦ ÷ ٩ = ٤ سم.")],
                        ["استخدم القسمة."]),
                ]),
                new("Percentages", "النسبة المئوية", "A percentage is a part out of 100.", "النسبة المئوية جزء من ١٠٠.",
                [
                    new("25% of 80", "٢٥٪ من ٨٠", "What is 25% of 80?", "كم يساوي ٢٥٪ من ٨٠؟",
                        "Beginner", "Percentages", "20", ["٢٠"], [("25% = 1/4.", "٢٥٪ = ١/٤."), ("80 ÷ 4 = 20.", "٨٠ ÷ ٤ = ٢٠.")],
                        ["٢٥٪ تعني الربع."]),
                    new("A discount", "خصم", "A bag costs 200 pounds with a 15% discount. What is the new price?", "حقيبة سعرها ٢٠٠ جنيه وعليها خصم ١٥٪. ما السعر الجديد؟",
                        "Intermediate", "Percentages", "170", ["170 pounds", "١٧٠"], [("15% of 200 = 30.", "١٥٪ من ٢٠٠ = ٣٠."), ("200 − 30 = 170 pounds.", "٢٠٠ − ٣٠ = ١٧٠ جنيهًا.")],
                        ["احسب قيمة الخصم أولًا."]),
                ]),
            ]),
        ]),
        new("math", 7, 9,
        [
            new("Linear Equations", "المعادلات الخطية", "Solving equations and using them for real problems.", "حل المعادلات واستخدامها في مسائل حياتية.",
            [
                new("One-step and two-step equations", "معادلات من خطوة وخطوتين", "Do the same to both sides to find x.", "نفعل الشيء نفسه في الطرفين لنجد س.",
                [
                    new("Solve 3x + 5 = 20", "حل ٣س + ٥ = ٢٠", "Solve for x: 3x + 5 = 20.", "أوجد قيمة س: ٣س + ٥ = ٢٠.",
                        "Beginner", "Equations", "5", ["x=5", "x = 5", "س=٥", "٥"], [("Subtract 5: 3x = 15.", "اطرح ٥: ٣س = ١٥."), ("Divide by 3: x = 5.", "اقسم على ٣: س = ٥.")],
                        ["ابدأ بالتخلص من العدد ٥."]),
                    new("Solve 2(x − 3) = 10", "حل ٢(س − ٣) = ١٠", "Solve for x: 2(x − 3) = 10.", "أوجد قيمة س: ٢(س − ٣) = ١٠.",
                        "Intermediate", "Equations", "8", ["x=8", "x = 8", "س=٨", "٨"], [("Divide by 2: x − 3 = 5.", "اقسم على ٢: س − ٣ = ٥."), ("Add 3: x = 8.", "أضف ٣: س = ٨.")],
                        ["يمكنك فك القوس أولًا أو القسمة على ٢."]),
                ]),
                new("Word problems", "مسائل لفظية", "Turn a story into an equation, then solve it.", "حوّل القصة إلى معادلة ثم حلّها.",
                [
                    new("Ages", "الأعمار", "Ali is 4 years older than Omar. Together they are 30. How old is Omar?", "علي أكبر من عمر بـ ٤ سنوات، ومجموع عمريهما ٣٠. كم عمر عمر؟",
                        "Intermediate", "Equations", "13", ["١٣"], [("Let Omar be x: x + (x + 4) = 30.", "ليكن عمر عمر س: س + (س + ٤) = ٣٠."), ("2x + 4 = 30, so 2x = 26.", "٢س + ٤ = ٣٠، إذن ٢س = ٢٦."), ("x = 13.", "س = ١٣.")],
                        ["سمِّ العمر المجهول س."]),
                    new("Phone plan", "باقة الهاتف", "A plan costs 50 pounds plus 2 pounds per GB. The bill is 74 pounds. How many GB were used?", "باقة سعرها ٥٠ جنيهًا و٢ جنيه لكل جيجا. الفاتورة ٧٤ جنيهًا. كم جيجا استُخدم؟",
                        "Advanced", "Equations", "12", ["12 GB", "١٢"], [("50 + 2x = 74.", "٥٠ + ٢س = ٧٤."), ("2x = 24, so x = 12 GB.", "٢س = ٢٤، إذن س = ١٢ جيجا.")],
                        ["اكتب المعادلة: الثابت + السعر × الكمية."]),
                ]),
            ]),
            new("Geometry", "الهندسة", "Angles, triangles and the Pythagorean theorem.", "الزوايا والمثلثات ونظرية فيثاغورس.",
            [
                new("Angles in a triangle", "زوايا المثلث", "The angles of a triangle add up to 180°.", "مجموع زوايا المثلث ١٨٠°.",
                [
                    new("The missing angle", "الزاوية الناقصة", "A triangle has angles of 50° and 70°. What is the third angle?", "مثلث فيه زاويتان ٥٠° و٧٠°. ما قياس الزاوية الثالثة؟",
                        "Beginner", "Angles", "60", ["60°", "٦٠", "٦٠°"], [("50 + 70 = 120.", "٥٠ + ٧٠ = ١٢٠."), ("180 − 120 = 60°.", "١٨٠ − ١٢٠ = ٦٠°.")],
                        ["مجموع الزوايا ١٨٠°."]),
                    new("An isosceles triangle", "مثلث متساوي الساقين", "In an isosceles triangle the top angle is 40°. What is each base angle?", "في مثلث متساوي الساقين زاوية الرأس ٤٠°. ما قياس كل من زاويتي القاعدة؟",
                        "Intermediate", "Angles", "70", ["70°", "٧٠", "٧٠°"], [("The base angles are equal: 180 − 40 = 140.", "زاويتا القاعدة متساويتان: ١٨٠ − ٤٠ = ١٤٠."), ("140 ÷ 2 = 70°.", "١٤٠ ÷ ٢ = ٧٠°.")],
                        ["زاويتا القاعدة متساويتان."]),
                ]),
                new("The Pythagorean theorem", "نظرية فيثاغورس", "In a right triangle, c² = a² + b².", "في المثلث القائم: ج² = أ² + ب².",
                [
                    new("Find the hypotenuse", "أوجد الوتر", "The legs of a right triangle are 3 cm and 4 cm. How long is the hypotenuse?", "ضلعا القائمة في مثلث قائم ٣ سم و٤ سم. ما طول الوتر؟",
                        "Beginner", "Pythagoras", "5", ["5 cm", "٥", "٥ سم"], [("c² = 3² + 4² = 9 + 16 = 25.", "ج² = ٣² + ٤² = ٩ + ١٦ = ٢٥."), ("c = √25 = 5 cm.", "ج = √٢٥ = ٥ سم.")],
                        ["ربّع الضلعين ثم اجمع."]),
                    new("A ladder", "سلّم", "A 13 m ladder leans on a wall with its foot 5 m from the wall. How high does it reach?", "سلّم طوله ١٣ م يستند إلى حائط وقاعدته على بعد ٥ م منه. إلى أي ارتفاع يصل؟",
                        "Advanced", "Pythagoras", "12", ["12 m", "١٢", "١٢ م"], [("13² = 5² + h².", "١٣² = ٥² + ع²."), ("h² = 169 − 25 = 144, so h = 12 m.", "ع² = ١٦٩ − ٢٥ = ١٤٤، إذن ع = ١٢ م.")],
                        ["السلّم هو الوتر."]),
                ]),
            ]),
        ]),
        new("math", 10, 12,
        [
            new("Functions and Equations", "الدوال والمعادلات", "Quadratics, exponents and the graphs of functions.", "المعادلات التربيعية والأسس ورسم الدوال.",
            [
                new("Quadratic equations", "المعادلات التربيعية", "Factoring and the quadratic formula.", "التحليل والقانون العام.",
                [
                    new("Solve x² − 7x + 12 = 0", "حل س² − ٧س + ١٢ = ٠", "Solve x² − 7x + 12 = 0.", "حل المعادلة س² − ٧س + ١٢ = ٠.",
                        "Intermediate", "Quadratics", "3, 4", ["3,4", "4, 3", "4,3", "x=3, x=4"], [("Find two numbers with product 12 and sum −7: −3 and −4.", "عددان حاصل ضربهما ١٢ ومجموعهما −٧: −٣ و−٤."), ("(x − 3)(x − 4) = 0.", "(س − ٣)(س − ٤) = ٠."), ("x = 3 or x = 4.", "س = ٣ أو س = ٤.")],
                        ["حلّل إلى قوسين."]),
                    new("The discriminant", "المميز", "How many real roots does x² + 2x + 5 = 0 have?", "كم جذرًا حقيقيًا للمعادلة س² + ٢س + ٥ = ٠؟",
                        "Advanced", "Quadratics", "0", ["none", "no real roots", "لا يوجد", "٠"], [("Δ = b² − 4ac = 4 − 20 = −16.", "المميز = ب² − ٤أج = ٤ − ٢٠ = −١٦."), ("Δ < 0, so there are no real roots.", "المميز سالب، إذن لا توجد جذور حقيقية.")],
                        ["احسب ب² − ٤أج."]),
                ]),
                new("Exponents and logarithms", "الأسس واللوغاريتمات", "Rules of exponents and solving with logarithms.", "قواعد الأسس والحل باللوغاريتمات.",
                [
                    new("Simplify 2³ × 2⁴", "بسّط ٢³ × ٢⁴", "Simplify 2³ × 2⁴.", "بسّط ٢³ × ٢⁴.",
                        "Beginner", "Exponents", "128", ["2^7", "2⁷", "١٢٨"], [("Same base: add the exponents, 3 + 4 = 7.", "الأساس نفسه: نجمع الأسس ٣ + ٤ = ٧."), ("2⁷ = 128.", "٢⁷ = ١٢٨.")],
                        ["عند الضرب نجمع الأسس."]),
                    new("Solve 3ˣ = 81", "حل ٣^س = ٨١", "Solve 3ˣ = 81.", "حل المعادلة ٣^س = ٨١.",
                        "Intermediate", "Logarithms", "4", ["x=4", "س=٤", "٤"], [("81 = 3⁴.", "٨١ = ٣⁴."), ("So x = 4.", "إذن س = ٤.")],
                        ["اكتب ٨١ كقوة للعدد ٣."]),
                ]),
            ]),
            new("Calculus Basics", "مبادئ التفاضل", "Rates of change, derivatives and their uses.", "معدل التغير والمشتقات واستخداماتها.",
            [
                new("Derivatives", "المشتقات", "The power rule: (xⁿ)′ = n·xⁿ⁻¹.", "قاعدة القوة: مشتقة سⁿ = ن·سⁿ⁻¹.",
                [
                    new("Differentiate 3x² + 2x", "اشتق ٣س² + ٢س", "Find the derivative of f(x) = 3x² + 2x.", "أوجد مشتقة الدالة د(س) = ٣س² + ٢س.",
                        "Intermediate", "Derivatives", "6x + 2", ["6x+2", "٦س + ٢"], [("(3x²)′ = 6x.", "مشتقة ٣س² = ٦س."), ("(2x)′ = 2, so f′(x) = 6x + 2.", "مشتقة ٢س = ٢، إذن د′(س) = ٦س + ٢.")],
                        ["اشتق كل حد وحده."]),
                    new("Slope at a point", "الميل عند نقطة", "What is the slope of y = x² at x = 3?", "ما ميل المنحنى ص = س² عند س = ٣؟",
                        "Intermediate", "Derivatives", "6", ["٦"], [("y′ = 2x.", "ص′ = ٢س."), ("At x = 3: 2 × 3 = 6.", "عند س = ٣: ٢ × ٣ = ٦.")],
                        ["الميل هو قيمة المشتقة."]),
                ]),
                new("Maximum and minimum", "القيم العظمى والصغرى", "Where the derivative is 0, the function turns.", "حيث تكون المشتقة صفرًا تغيّر الدالة اتجاهها.",
                [
                    new("The lowest point", "أدنى نقطة", "At which x is f(x) = x² − 6x + 10 smallest?", "عند أي قيمة لـ س تكون د(س) = س² − ٦س + ١٠ أصغر ما يمكن؟",
                        "Advanced", "Optimisation", "3", ["x=3", "س=٣", "٣"], [("f′(x) = 2x − 6.", "د′(س) = ٢س − ٦."), ("2x − 6 = 0, so x = 3.", "٢س − ٦ = ٠، إذن س = ٣.")],
                        ["ساوِ المشتقة بالصفر."]),
                    new("Biggest area", "أكبر مساحة", "A rectangle has a perimeter of 20 m. What is the largest area it can have?", "مستطيل محيطه ٢٠ م. ما أكبر مساحة ممكنة له؟",
                        "Advanced", "Optimisation", "25", ["25 m²", "٢٥", "٢٥ م²"], [("Sides x and 10 − x: A = x(10 − x).", "الضلعان س و١٠ − س: م = س(١٠ − س)."), ("A′ = 10 − 2x = 0, so x = 5.", "م′ = ١٠ − ٢س = ٠، إذن س = ٥."), ("A = 5 × 5 = 25 m².", "م = ٥ × ٥ = ٢٥ م².")],
                        ["عبّر عن المساحة بدلالة ضلع واحد."]),
                ]),
            ]),
        ]),
        new("science", 1, 6,
        [
            new("Living Things", "الكائنات الحية", "Plants, animals and what they need to live.", "النباتات والحيوانات وما تحتاجه لتعيش.",
            [
                new("What plants need", "ما يحتاجه النبات", "Light, water, air and soil help a plant grow.", "الضوء والماء والهواء والتربة تساعد النبات على النمو.",
                [
                    new("Plant food", "غذاء النبات", "What do green plants use to make their own food from sunlight?", "ماذا تستخدم النباتات الخضراء لتصنع غذاءها من ضوء الشمس؟",
                        "Beginner", "Plants", "Leaves", ["leaves", "the leaves", "الأوراق", "أوراق"], [("Leaves have chlorophyll that captures light.", "تحتوي الأوراق على الكلوروفيل الذي يمتص الضوء."), ("This is called photosynthesis.", "تسمى هذه العملية البناء الضوئي.")],
                        ["فكّر في الجزء الأخضر من النبات."]),
                    new("Roots", "الجذور", "Which part of a plant takes in water from the soil?", "أي جزء من النبات يمتص الماء من التربة؟",
                        "Beginner", "Plants", "Roots", ["roots", "the roots", "الجذور", "جذور"], [("Roots grow into the soil.", "تنمو الجذور داخل التربة."), ("They take in water and minerals.", "تمتص الماء والأملاح.")],
                        ["إنه الجزء المدفون تحت الأرض."]),
                ]),
                new("Animal groups", "مجموعات الحيوانات", "Mammals, birds, fish, reptiles and insects.", "الثدييات والطيور والأسماك والزواحف والحشرات.",
                [
                    new("Which is a mammal?", "أيها من الثدييات؟", "Which of these is a mammal: shark, whale, or eagle?", "أي هذه من الثدييات: القرش أم الحوت أم النسر؟",
                        "Intermediate", "Animals", "Whale", ["whale", "the whale", "الحوت", "حوت"], [("Mammals feed their babies milk.", "الثدييات ترضع صغارها."), ("A whale feeds its calf milk, so it is a mammal.", "الحوت يرضع صغيره، إذن هو من الثدييات.")],
                        ["الثدييات ترضع صغارها."]),
                    new("Insect legs", "أرجل الحشرة", "How many legs does an insect have?", "كم رجلًا للحشرة؟",
                        "Beginner", "Animals", "6", ["six", "٦", "ستة", "ست"], [("Insects have 3 body parts.", "جسم الحشرة ٣ أجزاء."), ("They have 6 legs.", "لها ٦ أرجل.")],
                        ["العنكبوت ليس حشرة، فله ٨ أرجل."]),
                ]),
            ]),
            new("Matter and Energy", "المادة والطاقة", "Solids, liquids and gases, and how energy changes them.", "المواد الصلبة والسائلة والغازية وكيف تغيّرها الطاقة.",
            [
                new("States of matter", "حالات المادة", "Heating and cooling change the state of matter.", "التسخين والتبريد يغيّران حالة المادة.",
                [
                    new("Ice to water", "من ثلج إلى ماء", "What do we call ice changing into water?", "ماذا نسمي تحوّل الثلج إلى ماء؟",
                        "Beginner", "States of matter", "Melting", ["melting", "الانصهار", "انصهار", "ذوبان"], [("Heat makes ice warm up.", "الحرارة تدفئ الثلج."), ("The solid becomes a liquid: melting.", "يتحول الصلب إلى سائل: الانصهار.")],
                        ["يحدث عند تسخين الثلج."]),
                    new("Boiling point", "درجة الغليان", "At what temperature does water boil at sea level, in °C?", "عند أي درجة حرارة يغلي الماء عند سطح البحر بالدرجة المئوية؟",
                        "Intermediate", "States of matter", "100", ["100°C", "100 °C", "١٠٠"], [("Water turns into steam when it boils.", "يتحول الماء إلى بخار عند الغليان."), ("This happens at 100 °C.", "يحدث ذلك عند ١٠٠° مئوية.")],
                        ["أعلى من درجة حرارة الجسم بكثير."]),
                ]),
                new("Light and sound", "الضوء والصوت", "How light and sound travel.", "كيف ينتقل الضوء والصوت.",
                [
                    new("A shadow", "الظل", "What forms when an object blocks light?", "ماذا يتكوّن عندما يحجب جسم الضوء؟",
                        "Beginner", "Light", "Shadow", ["a shadow", "shadow", "ظل", "الظل"], [("Light travels in straight lines.", "ينتقل الضوء في خطوط مستقيمة."), ("Where it is blocked, a shadow forms.", "حيث يُحجب يتكوّن الظل.")],
                        ["قف أمام الشمس وانظر إلى الأرض."]),
                    new("Sound travels", "انتقال الصوت", "Does sound travel faster in air or in water?", "هل ينتقل الصوت أسرع في الهواء أم في الماء؟",
                        "Intermediate", "Sound", "Water", ["water", "in water", "الماء", "في الماء"], [("Sound is a vibration passed between particles.", "الصوت اهتزاز ينتقل بين الجزيئات."), ("Particles are closer in water, so sound is faster.", "الجزيئات أقرب في الماء، فينتقل الصوت أسرع.")],
                        ["فكّر في تقارب الجزيئات."]),
                ]),
            ]),
        ]),
        new("science", 7, 12,
        [
            new("Cells and the Human Body", "الخلية وجسم الإنسان", "The cell, its parts, and the body's systems.", "الخلية وأجزاؤها وأجهزة الجسم.",
            [
                new("The cell", "الخلية", "Every living thing is made of cells.", "كل كائن حي مكوّن من خلايا.",
                [
                    new("Control centre", "مركز التحكم", "Which part of the cell holds the DNA and controls it?", "أي جزء من الخلية يحتوي على الحمض النووي ويتحكم فيها؟",
                        "Beginner", "Cells", "Nucleus", ["nucleus", "the nucleus", "النواة", "نواة"], [("The nucleus stores the genetic material.", "تخزن النواة المادة الوراثية."), ("It controls the cell's activities.", "وتتحكم في أنشطة الخلية.")],
                        ["تقع عادة في وسط الخلية."]),
                    new("Energy of the cell", "طاقة الخلية", "Which organelle releases energy from food?", "أي عضية تطلق الطاقة من الغذاء؟",
                        "Intermediate", "Cells", "Mitochondria", ["mitochondria", "mitochondrion", "الميتوكوندريا", "ميتوكوندريا"], [("Respiration releases energy from glucose.", "التنفس الخلوي يطلق الطاقة من الجلوكوز."), ("It happens in the mitochondria.", "ويحدث في الميتوكوندريا.")],
                        ["تُسمى مصنع الطاقة في الخلية."]),
                ]),
                new("Body systems", "أجهزة الجسم", "Organs work together in systems.", "تعمل الأعضاء معًا في أجهزة.",
                [
                    new("Pumping blood", "ضخ الدم", "Which organ pumps blood around the body?", "أي عضو يضخ الدم في الجسم؟",
                        "Beginner", "Human body", "Heart", ["heart", "the heart", "القلب", "قلب"], [("Blood carries oxygen to the body.", "يحمل الدم الأكسجين إلى الجسم."), ("The heart pumps it through the vessels.", "ويضخه القلب عبر الأوعية.")],
                        ["إنه عضلة تنبض."]),
                    new("Gas exchange", "تبادل الغازات", "Where does oxygen pass into the blood?", "أين ينتقل الأكسجين إلى الدم؟",
                        "Intermediate", "Human body", "Lungs", ["lungs", "the lungs", "alveoli", "الرئتين", "الرئتان", "الحويصلات الهوائية"], [("Air reaches tiny sacs in the lungs.", "يصل الهواء إلى حويصلات صغيرة في الرئتين."), ("Oxygen passes from them into the blood.", "ينتقل منها الأكسجين إلى الدم.")],
                        ["فكّر في جهاز التنفس."]),
                ]),
            ]),
            new("Chemistry Basics", "مبادئ الكيمياء", "Atoms, elements and chemical reactions.", "الذرات والعناصر والتفاعلات الكيميائية.",
            [
                new("Atoms and elements", "الذرات والعناصر", "Protons, neutrons and electrons.", "البروتونات والنيوترونات والإلكترونات.",
                [
                    new("Oxygen's protons", "بروتونات الأكسجين", "Oxygen has atomic number 8. How many protons does it have?", "العدد الذري للأكسجين ٨. كم بروتونًا فيه؟",
                        "Beginner", "Atoms", "8", ["٨", "eight"], [("The atomic number is the number of protons.", "العدد الذري هو عدد البروتونات."), ("So oxygen has 8 protons.", "إذن للأكسجين ٨ بروتونات.")],
                        ["العدد الذري = عدد البروتونات."]),
                    new("Water's formula", "صيغة الماء", "What is the chemical formula of water?", "ما الصيغة الكيميائية للماء؟",
                        "Beginner", "Compounds", "H2O", ["h2o", "H₂O"], [("Water has 2 hydrogen atoms and 1 oxygen atom.", "يتكون الماء من ذرتي هيدروجين وذرة أكسجين."), ("So the formula is H₂O.", "إذن الصيغة H₂O.")],
                        ["عنصران: هيدروجين وأكسجين."]),
                ]),
                new("Acids and bases", "الأحماض والقواعد", "The pH scale from 0 to 14.", "مقياس الأس الهيدروجيني من ٠ إلى ١٤.",
                [
                    new("Neutral pH", "الرقم المتعادل", "What pH value is neutral?", "ما قيمة الأس الهيدروجيني المتعادلة؟",
                        "Beginner", "Acids and bases", "7", ["pH 7", "٧"], [("Below 7 is acidic and above 7 is basic.", "أقل من ٧ حمضي وأكبر من ٧ قاعدي."), ("Pure water is neutral at 7.", "الماء النقي متعادل عند ٧.")],
                        ["إنها منتصف المقياس."]),
                    new("Lemon juice", "عصير الليمون", "Is lemon juice an acid or a base?", "هل عصير الليمون حمض أم قاعدة؟",
                        "Intermediate", "Acids and bases", "Acid", ["acid", "an acid", "acidic", "حمض", "حمضي"], [("Lemon juice tastes sour.", "طعم عصير الليمون لاذع."), ("Its pH is about 2, so it is an acid.", "أسه الهيدروجيني نحو ٢، إذن هو حمض.")],
                        ["الأحماض طعمها لاذع."]),
                ]),
            ]),
        ]),
        new("physics", 1, 9,
        [
            new("Forces and Motion", "القوى والحركة", "Pushes, pulls, speed and gravity.", "الدفع والسحب والسرعة والجاذبية.",
            [
                new("Speed", "السرعة", "Speed = distance ÷ time.", "السرعة = المسافة ÷ الزمن.",
                [
                    new("A bike ride", "رحلة بالدراجة", "A bike travels 30 km in 2 hours. What is its speed?", "قطعت دراجة ٣٠ كم في ساعتين. ما سرعتها؟",
                        "Beginner", "Speed", "15", ["15 km/h", "١٥", "١٥ كم/س"], [("Speed = distance ÷ time.", "السرعة = المسافة ÷ الزمن."), ("30 ÷ 2 = 15 km/h.", "٣٠ ÷ ٢ = ١٥ كم/س.")],
                        ["اقسم المسافة على الزمن."]),
                    new("How far?", "كم المسافة؟", "A car moves at 60 km/h for 3 hours. How far does it go?", "سيارة تسير بسرعة ٦٠ كم/س لمدة ٣ ساعات. ما المسافة التي تقطعها؟",
                        "Intermediate", "Speed", "180", ["180 km", "١٨٠", "١٨٠ كم"], [("Distance = speed × time.", "المسافة = السرعة × الزمن."), ("60 × 3 = 180 km.", "٦٠ × ٣ = ١٨٠ كم.")],
                        ["اضرب السرعة في الزمن."]),
                ]),
                new("Gravity and friction", "الجاذبية والاحتكاك", "Forces that pull things down and slow them.", "قوى تشد الأجسام إلى الأسفل وتبطئها.",
                [
                    new("Falling apple", "تفاحة تسقط", "Which force makes an apple fall to the ground?", "أي قوة تجعل التفاحة تسقط على الأرض؟",
                        "Beginner", "Forces", "Gravity", ["gravity", "الجاذبية", "جاذبية"], [("The Earth pulls objects towards it.", "تجذب الأرض الأجسام نحوها."), ("This pull is gravity.", "هذا الجذب هو الجاذبية.")],
                        ["اكتشفها نيوتن."]),
                    new("Slowing down", "التباطؤ", "Which force slows a ball rolling on grass?", "أي قوة تبطئ كرة تتدحرج على العشب؟",
                        "Intermediate", "Forces", "Friction", ["friction", "الاحتكاك", "احتكاك"], [("The ball rubs against the grass.", "تحتك الكرة بالعشب."), ("Friction acts against the motion.", "يعمل الاحتكاك عكس اتجاه الحركة.")],
                        ["يحدث عند تلامس سطحين."]),
                ]),
            ]),
            new("Electricity and Magnets", "الكهرباء والمغناطيس", "Circuits, conductors and magnetic poles.", "الدوائر الكهربائية والموصلات وأقطاب المغناطيس.",
            [
                new("Circuits", "الدوائر الكهربائية", "Current flows only in a closed circuit.", "يمر التيار في الدائرة المغلقة فقط.",
                [
                    new("A conductor", "موصل", "Which is a good conductor of electricity: copper, wood, or plastic?", "أيها موصل جيد للكهرباء: النحاس أم الخشب أم البلاستيك؟",
                        "Beginner", "Electricity", "Copper", ["copper", "النحاس", "نحاس"], [("Metals let electric charges move easily.", "تسمح الفلزات بحركة الشحنات بسهولة."), ("Copper is a metal, so it conducts.", "النحاس فلز، إذن هو موصل.")],
                        ["الأسلاك الكهربائية مصنوعة منه."]),
                    new("Open switch", "مفتاح مفتوح", "Does a bulb light when the switch in its circuit is open?", "هل يضيء المصباح عندما يكون المفتاح في دائرته مفتوحًا؟",
                        "Beginner", "Electricity", "No", ["no", "لا"], [("An open switch breaks the circuit.", "المفتاح المفتوح يقطع الدائرة."), ("No current flows, so the bulb is off.", "لا يمر تيار، فلا يضيء المصباح.")],
                        ["التيار يحتاج طريقًا مغلقًا."]),
                ]),
                new("Magnets", "المغناطيس", "North and south poles attract and repel.", "القطبان الشمالي والجنوبي يتجاذبان ويتنافران.",
                [
                    new("Like poles", "الأقطاب المتشابهة", "What happens when two north poles come close?", "ماذا يحدث عند تقريب قطبين شماليين؟",
                        "Beginner", "Magnets", "They repel", ["repel", "they push apart", "تتنافر", "يتنافران", "تنافر"], [("Like poles repel.", "الأقطاب المتشابهة تتنافر."), ("Unlike poles attract.", "الأقطاب المختلفة تتجاذب.")],
                        ["المتشابه يتنافر."]),
                    new("Magnetic or not", "مغناطيسي أم لا", "Will a magnet pick up an iron nail or a gold ring?", "هل يجذب المغناطيس مسمارًا من الحديد أم خاتمًا من الذهب؟",
                        "Intermediate", "Magnets", "Iron nail", ["iron", "the iron nail", "nail", "الحديد", "المسمار", "مسمار الحديد"], [("Iron is a magnetic metal.", "الحديد فلز مغناطيسي."), ("Gold is not magnetic.", "الذهب ليس مغناطيسيًا.")],
                        ["ليست كل الفلزات مغناطيسية."]),
                ]),
            ]),
        ]),
        new("physics", 10, 12,
        [
            new("Mechanics", "الميكانيكا", "Newton's laws, work and energy.", "قوانين نيوتن والشغل والطاقة.",
            [
                new("Newton's second law", "قانون نيوتن الثاني", "F = m × a.", "ق = ك × ت.",
                [
                    new("Force on a cart", "القوة على عربة", "A 10 kg cart accelerates at 2 m/s². What is the force?", "عربة كتلتها ١٠ كجم تتسارع بمعدل ٢ م/ث². ما القوة المؤثرة؟",
                        "Beginner", "Forces", "20", ["20 N", "٢٠", "٢٠ نيوتن"], [("F = m × a.", "ق = ك × ت."), ("10 × 2 = 20 N.", "١٠ × ٢ = ٢٠ نيوتن.")],
                        ["القوة بالنيوتن."]),
                    new("Find the acceleration", "أوجد العجلة", "A 50 N force acts on a 25 kg box. What is the acceleration?", "قوة ٥٠ نيوتن تؤثر على صندوق كتلته ٢٥ كجم. ما العجلة؟",
                        "Intermediate", "Forces", "2", ["2 m/s²", "2 m/s^2", "٢"], [("a = F ÷ m.", "ت = ق ÷ ك."), ("50 ÷ 25 = 2 m/s².", "٥٠ ÷ ٢٥ = ٢ م/ث².")],
                        ["اقسم القوة على الكتلة."]),
                ]),
                new("Energy", "الطاقة", "Kinetic and potential energy.", "طاقة الحركة وطاقة الوضع.",
                [
                    new("Kinetic energy", "طاقة الحركة", "A 2 kg ball moves at 3 m/s. What is its kinetic energy?", "كرة كتلتها ٢ كجم تتحرك بسرعة ٣ م/ث. ما طاقة حركتها؟",
                        "Intermediate", "Energy", "9", ["9 J", "٩", "٩ جول"], [("KE = ½ m v².", "ط ح = ½ ك ع²."), ("½ × 2 × 3² = 9 J.", "½ × ٢ × ٣² = ٩ جول.")],
                        ["لا تنسَ تربيع السرعة."]),
                    new("Potential energy", "طاقة الوضع", "A 5 kg box is 4 m high (g = 10 m/s²). What is its potential energy?", "صندوق كتلته ٥ كجم على ارتفاع ٤ م (ج = ١٠ م/ث²). ما طاقة وضعه؟",
                        "Intermediate", "Energy", "200", ["200 J", "٢٠٠", "٢٠٠ جول"], [("PE = m g h.", "ط و = ك ج ع."), ("5 × 10 × 4 = 200 J.", "٥ × ١٠ × ٤ = ٢٠٠ جول.")],
                        ["اضرب الكتلة في الجاذبية في الارتفاع."]),
                ]),
            ]),
            new("Electricity", "الكهرباء", "Ohm's law and electric power.", "قانون أوم والقدرة الكهربائية.",
            [
                new("Ohm's law", "قانون أوم", "V = I × R.", "ج = ت × م.",
                [
                    new("Find the voltage", "أوجد الجهد", "A current of 2 A flows through a 6 Ω resistor. What is the voltage?", "يمر تيار ٢ أمبير في مقاومة ٦ أوم. ما فرق الجهد؟",
                        "Beginner", "Circuits", "12", ["12 V", "١٢", "١٢ فولت"], [("V = I × R.", "ج = ت × م."), ("2 × 6 = 12 V.", "٢ × ٦ = ١٢ فولت.")],
                        ["اضرب التيار في المقاومة."]),
                    new("Resistors in series", "مقاومات على التوالي", "Resistors of 4 Ω and 8 Ω are in series on a 24 V battery. What is the current?", "مقاومتان ٤ أوم و٨ أوم على التوالي مع بطارية ٢٤ فولت. ما شدة التيار؟",
                        "Advanced", "Circuits", "2", ["2 A", "٢", "٢ أمبير"], [("Total resistance: 4 + 8 = 12 Ω.", "المقاومة الكلية: ٤ + ٨ = ١٢ أوم."), ("I = V ÷ R = 24 ÷ 12 = 2 A.", "ت = ج ÷ م = ٢٤ ÷ ١٢ = ٢ أمبير.")],
                        ["على التوالي نجمع المقاومات."]),
                ]),
                new("Electric power", "القدرة الكهربائية", "P = V × I.", "القدرة = ج × ت.",
                [
                    new("A kettle's power", "قدرة غلاية", "A kettle on 220 V draws 5 A. What is its power?", "غلاية تعمل على ٢٢٠ فولت وتسحب ٥ أمبير. ما قدرتها؟",
                        "Beginner", "Power", "1100", ["1100 W", "1.1 kW", "١١٠٠", "١١٠٠ وات"], [("P = V × I.", "القدرة = ج × ت."), ("220 × 5 = 1100 W.", "٢٢٠ × ٥ = ١١٠٠ وات.")],
                        ["القدرة بالوات."]),
                    new("Energy used", "الطاقة المستهلكة", "A 100 W lamp is on for 5 hours. How many kWh does it use?", "مصباح قدرته ١٠٠ وات يعمل ٥ ساعات. كم كيلووات ساعة يستهلك؟",
                        "Intermediate", "Power", "0.5", ["0.5 kWh", "٠٫٥", "1/2"], [("Energy = power × time = 100 × 5 = 500 Wh.", "الطاقة = القدرة × الزمن = ١٠٠ × ٥ = ٥٠٠ وات ساعة."), ("500 Wh = 0.5 kWh.", "٥٠٠ وات ساعة = ٠٫٥ كيلووات ساعة.")],
                        ["١ كيلووات = ١٠٠٠ وات."]),
                ]),
            ]),
        ]),
        new("language", 1, 6,
        [
            new("Letters and Words", "الحروف والكلمات", "Reading and writing letters, words and short sentences.", "قراءة الحروف والكلمات والجمل القصيرة وكتابتها.",
            [
                new("Sun and moon letters", "الحروف الشمسية والقمرية", "Hearing and writing the lam of \"al\".", "نطق لام «ال» وكتابتها.",
                [
                    new("الشمس", "الشمس", "Is the lam pronounced in the word \"الشمس\" (the sun)?", "هل تُنطق اللام في كلمة «الشمس»؟",
                        "Beginner", "Spelling", "No", ["no", "لا", "لا تنطق"], [("The letter ش is a sun letter.", "حرف الشين حرف شمسي."), ("With sun letters the lam is written but not pronounced.", "مع الحروف الشمسية تُكتب اللام ولا تُنطق.")],
                        ["انطق الكلمة بصوت عالٍ."]),
                    new("القمر", "القمر", "Is \"ق\" in \"القمر\" (the moon) a sun letter or a moon letter?", "هل حرف القاف في «القمر» حرف شمسي أم قمري؟",
                        "Beginner", "Spelling", "Moon letter", ["moon", "moon letter", "قمري", "حرف قمري"], [("We hear the lam: al-qamar.", "نسمع اللام: الْقمر."), ("So ق is a moon letter.", "إذن القاف حرف قمري.")],
                        ["هل تسمع اللام؟"]),
                ]),
                new("Singular and plural", "المفرد والجمع", "One, two, and more than two.", "الواحد والاثنان وأكثر من اثنين.",
                [
                    new("Plural of كتاب", "جمع كتاب", "What is the plural of \"كتاب\" (book)?", "ما جمع كلمة «كتاب»؟",
                        "Beginner", "Vocabulary", "كتب", ["كُتُب"], [("كتاب is one book.", "كتاب للمفرد."), ("Many books are كتب.", "الجمع: كُتُب.")],
                        ["جمع تكسير."]),
                    new("Dual of معلم", "مثنى معلم", "What is the dual of \"معلم\" (teacher) in the nominative?", "ما مثنى كلمة «معلم» في حالة الرفع؟",
                        "Intermediate", "Grammar", "معلمان", ["مُعَلِّمان"], [("The dual adds ان in the nominative.", "المثنى يُرفع بالألف والنون."), ("معلم + ان = معلمان.", "معلم + ان = معلمان.")],
                        ["أضف ألفًا ونونًا."]),
                ]),
            ]),
            new("Sentences", "الجملة", "The nominal and verbal sentence.", "الجملة الاسمية والجملة الفعلية.",
            [
                new("The nominal sentence", "الجملة الاسمية", "A subject (mubtada) and a predicate (khabar).", "تتكون من مبتدأ وخبر.",
                [
                    new("Find the mubtada", "حدد المبتدأ", "In \"الجوُّ جميلٌ\", which word is the mubtada?", "في جملة «الجوُّ جميلٌ» ما المبتدأ؟",
                        "Beginner", "Grammar", "الجو", ["الجوُّ"], [("The sentence starts with a noun.", "تبدأ الجملة باسم."), ("The first noun, الجو, is the mubtada.", "الاسم الأول «الجو» هو المبتدأ.")],
                        ["المبتدأ في أول الجملة."]),
                    new("Find the khabar", "حدد الخبر", "In \"الطالبُ مجتهدٌ\", which word is the khabar?", "في جملة «الطالبُ مجتهدٌ» ما الخبر؟",
                        "Beginner", "Grammar", "مجتهد", ["مجتهدٌ"], [("الطالب is the mubtada.", "«الطالب» مبتدأ."), ("مجتهد completes the meaning: the khabar.", "«مجتهد» يتمم المعنى: الخبر.")],
                        ["الخبر يخبرنا عن المبتدأ."]),
                ]),
                new("The verbal sentence", "الجملة الفعلية", "A verb and its doer (fa'il).", "تتكون من فعل وفاعل.",
                [
                    new("Find the verb", "حدد الفعل", "In \"كتب الولدُ الدرسَ\", what is the verb?", "في جملة «كتب الولدُ الدرسَ» ما الفعل؟",
                        "Beginner", "Grammar", "كتب", ["كَتَبَ"], [("The sentence starts with an action.", "تبدأ الجملة بحدث."), ("كتب is the verb.", "«كتب» هو الفعل.")],
                        ["الفعل يدل على حدث وزمن."]),
                    new("Find the fa'il", "حدد الفاعل", "In \"لعبت البنتُ\", who is the fa'il?", "في جملة «لعبت البنتُ» من الفاعل؟",
                        "Intermediate", "Grammar", "البنت", ["البنتُ"], [("لعبت is the verb.", "«لعبت» فعل."), ("البنت did the action: the fa'il, marfu'.", "«البنت» قامت بالفعل: فاعل مرفوع.")],
                        ["الفاعل هو من قام بالفعل."]),
                ]),
            ]),
        ]),
        new("language", 7, 12,
        [
            new("Grammar: Kana and Inna", "النحو: كان وإنّ", "The sisters of kana and inna and their effect.", "كان وأخواتها وإنّ وأخواتها وأثرها في الجملة.",
            [
                new("Kana and its sisters", "كان وأخواتها", "They make the mubtada marfu' and the khabar mansub.", "ترفع المبتدأ وتنصب الخبر.",
                [
                    new("Kana's khabar", "خبر كان", "In \"كان الجوُّ ___\", choose: جميلٌ or جميلًا?", "في جملة «كان الجوُّ ___» اختر: جميلٌ أم جميلًا؟",
                        "Beginner", "Grammar", "جميلًا", ["جميلا"], [("Kana makes its khabar mansub.", "كان تنصب الخبر."), ("So the answer is جميلًا.", "إذن الإجابة «جميلًا».")],
                        ["خبر كان منصوب."]),
                    new("Ism of asbaha", "اسم أصبح", "In \"أصبح الطالبُ مجتهدًا\", what is the ism of أصبح?", "في جملة «أصبح الطالبُ مجتهدًا» ما اسم أصبح؟",
                        "Intermediate", "Grammar", "الطالب", ["الطالبُ"], [("أصبح is one of kana's sisters.", "أصبح من أخوات كان."), ("Its ism is the marfu' noun الطالب.", "اسمها المرفوع «الطالب».")],
                        ["اسم كان وأخواتها مرفوع."]),
                ]),
                new("Inna and its sisters", "إنّ وأخواتها", "They make the mubtada mansub and the khabar marfu'.", "تنصب المبتدأ وترفع الخبر.",
                [
                    new("Inna's ism", "اسم إنّ", "In \"إنّ ___ مفيدٌ\" choose: العلمُ or العلمَ?", "في جملة «إنّ ___ مفيدٌ» اختر: العلمُ أم العلمَ؟",
                        "Beginner", "Grammar", "العلمَ", ["العلم"], [("Inna makes its ism mansub.", "إنّ تنصب اسمها."), ("So the answer is العلمَ.", "إذن الإجابة «العلمَ».")],
                        ["اسم إنّ منصوب."]),
                    new("Khabar of laalla", "خبر لعلّ", "In \"لعلّ الامتحانَ سهلٌ\", what is the khabar of لعلّ?", "في جملة «لعلّ الامتحانَ سهلٌ» ما خبر لعلّ؟",
                        "Intermediate", "Grammar", "سهل", ["سهلٌ"], [("لعلّ is one of inna's sisters.", "لعلّ من أخوات إنّ."), ("Its khabar is the marfu' word سهل.", "خبرها المرفوع «سهل».")],
                        ["خبر إنّ وأخواتها مرفوع."]),
                ]),
            ]),
            new("Reading and Rhetoric", "القراءة والبلاغة", "Understanding texts and figures of speech.", "فهم النصوص والصور البلاغية.",
            [
                new("The simile", "التشبيه", "Likening one thing to another with a tool like ك or مثل.", "تشبيه شيء بآخر بأداة مثل الكاف أو مثل.",
                [
                    new("The simile tool", "أداة التشبيه", "In \"العلمُ كالنورِ\", what is the tool of the simile?", "في جملة «العلمُ كالنورِ» ما أداة التشبيه؟",
                        "Beginner", "Rhetoric", "الكاف", ["ك", "الكاف"], [("العلم is likened to النور.", "شُبِّه العلم بالنور."), ("The tool joining them is ك.", "الأداة التي ربطتهما هي الكاف.")],
                        ["ابحث عن الحرف قبل «النور»."]),
                    new("What is likened", "المشبه به", "In \"الجنديُّ كالأسدِ في شجاعته\", what is the mushabbah bihi?", "في جملة «الجنديُّ كالأسدِ في شجاعته» ما المشبه به؟",
                        "Intermediate", "Rhetoric", "الأسد", ["الأسدِ"], [("The soldier is the mushabbah.", "الجندي هو المشبه."), ("The lion is the mushabbah bihi.", "الأسد هو المشبه به.")],
                        ["المشبه به هو الأقوى في الصفة."]),
                ]),
                new("Main idea", "الفكرة الرئيسة", "Finding what a paragraph is mostly about.", "استخراج ما تدور حوله الفقرة.",
                [
                    new("A paragraph's idea", "فكرة الفقرة", "\"الماء أساس الحياة؛ يشربه الإنسان ويروي به الزرع وتعيش فيه الأسماك.\" What is the main idea in one word?", "«الماء أساس الحياة؛ يشربه الإنسان ويروي به الزرع وتعيش فيه الأسماك.» ما الفكرة الرئيسة في كلمتين؟",
                        "Intermediate", "Reading", "أهمية الماء", ["الماء", "أهمية الماء للحياة", "importance of water"], [("Every sentence talks about uses of water.", "كل جملة تتحدث عن فوائد الماء."), ("So the idea is the importance of water.", "إذن الفكرة: أهمية الماء.")],
                        ["عمّ تتحدث كل الجمل؟"]),
                    new("Synonym", "المرادف", "What is a synonym of \"السرور\" (joy)?", "ما مرادف كلمة «السرور»؟",
                        "Beginner", "Vocabulary", "الفرح", ["فرح", "البهجة", "السعادة"], [("السرور means happiness.", "السرور يعني السعادة."), ("A synonym is الفرح.", "مرادفها: الفرح.")],
                        ["المرادف كلمة لها المعنى نفسه."]),
                ]),
            ]),
        ]),
    ];
}
