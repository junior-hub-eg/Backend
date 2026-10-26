using JuniorHub.Domain.Enums;

namespace JuniorHub.Infrastructure.Seeding;

/// <summary>
/// More demo schools for the showcase (26 Oct 2026), so the admin lists, reports and the mentors' pages look like a busy
/// platform. Each school gets students made from common Egyptian and Saudi names, students still to activate, running,
/// submitted and completed squads, and the same history as the demo school: <see cref="DemoSeedBuilder"/> builds it from
/// the shared tracks, courses, mentors and jobs. The names are picked in a fixed order, so every run makes the same ids.
/// </summary>
internal static class ExtraSchools
{
    internal sealed record Spec(string Key, string Name, string City, Country Country, int Students);

    public static readonly Spec[] Schools =
    [
        new("cairo-stem", "Cairo STEM Academy", "Cairo", Country.EG, 46),
        new("alex-future", "Alexandria Future School", "Alexandria", Country.EG, 44),
        new("giza-language", "Giza Language School", "Giza", Country.EG, 42),
        new("mansoura-modern", "Mansoura Modern School", "Mansoura", Country.EG, 40),
        new("riyadh-pioneers", "Riyadh Pioneers School", "Riyadh", Country.SA, 40),
    ];

    private const int PendingPerSchool = 4;
    private const int SquadSize = 4;
    private static readonly string[] Classes = ["9A", "9B", "9C", "9D"];
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private static readonly string[] Boys =
    [
        "Ahmed", "Mohamed", "Omar", "Youssef", "Ali", "Hassan", "Mahmoud", "Karim", "Ziad", "Hamza", "Adam", "Yassin", "Marwan",
        "Seif", "Tarek", "Mostafa", "Khaled", "Ibrahim", "Amr", "Anas", "Belal", "Fares", "Hazem", "Malek", "Nader", "Rami",
        "Sherif", "Waleed", "Yahia", "Eyad", "Abdallah", "Ammar", "Taha", "Moaz", "Islam", "Hady",
    ];

    private static readonly string[] Girls =
    [
        "Nour", "Malak", "Mariam", "Jana", "Farida", "Salma", "Habiba", "Laila", "Hana", "Yasmin", "Rana", "Lina", "Sara",
        "Nada", "Aya", "Menna", "Reem", "Dina", "Jomana", "Rawan", "Shahd", "Mai", "Nadine", "Hagar", "Rahma", "Basmala",
        "Judy", "Retaj", "Lujain", "Razan", "Tala", "Sondos", "Ola", "Asmaa", "Heba", "Rodina",
    ];

    private static readonly string[] Surnames =
    [
        "Abdelaziz", "Fathy", "Salem", "Saad", "Nabil", "Farouk", "Shawky", "Ragab", "Hamdy", "Kamal", "Lotfy", "Mansour", "Zaki",
        "Sabry", "Helmy", "Fouad", "Tawfik", "Sherif", "Ashour", "Gaber", "Hegazy", "Badawy", "Khalil", "Naguib", "Ramzy",
        "Wahba", "Darwish", "Fekry", "Ezzat", "Selim", "Okasha", "Hafez", "Rashad", "Abdelhamid", "Zahran", "Morsy", "Shaker",
        "Elsayed", "Barakat", "Qassem", "Alotaibi", "Alqahtani", "Alharbi", "Alzahrani", "Alshehri", "Alghamdi",
    ];

    private static readonly string[] SquadNames =
    [
        "Byte Builders", "Logic Lions", "Code Comets", "Pixel Pandas", "Stack Stars", "Data Dragons", "Bug Busters", "Script Sharks",
        "Cloud Creators", "Neon Coders", "Swift Falcons", "Quantum Squad", "Binary Bees", "Rocket Coders", "Smart Owls", "Tech Titans",
        "Circuit Breakers", "App Architects", "Dev Dolphins", "Code Camels", "Sky Shippers", "Robo Rangers", "Pixel Palms", "Nile Hackers",
    ];

    private static readonly (string Title, string Description)[] Projects =
    [
        ("School Library App", "Students search the school library, reserve books and get a reminder before the return date."),
        ("Lost and Found Board", "A board where students post lost items with a photo and the finder can message them safely."),
        ("Canteen Pre-Order", "Order a meal from the canteen before the break and pick it up without waiting in line."),
        ("Homework Planner", "A planner that lists every subject's homework, the due dates and what is left this week."),
        ("Green School Tracker", "Classes log recycling and saved energy, and a live board shows which class leads this month."),
        ("Bus Route Tracker", "Parents and students see where the school bus is and when it will reach their stop."),
        ("Sports Day Scores", "Teams register for sports day events and the scores update live for the whole school."),
        ("Study Buddy Finder", "Students find a partner to revise a subject together, matched by grade and free time."),
        ("Clinic Visit Log", "The school nurse logs visits and parents get a short note about what happened."),
        ("Club Sign-Up Hub", "Every school club in one place: what they do, when they meet and a button to join."),
        ("Quiz Battle", "A revision game where two classes answer the same questions and race for points."),
        ("Volunteer Hours", "Students record volunteering hours, upload proof and see their certificate when they finish."),
        ("Exam Countdown", "A calendar of exams with a countdown, revision tips and a checklist per subject."),
        ("Science Fair Gallery", "Teams publish their science fair projects with photos, videos and votes from visitors."),
        ("Class Chat Rules Bot", "A friendly bot that answers common questions about the timetable and the school rules."),
        ("Charity Bazaar Shop", "A small online shop for the school charity bazaar, with stock and a list of orders."),
    ];

    /// <summary>The squad role that fits each track the builder gives a student (DemoSeedBuilder.TrackPattern).</summary>
    private static readonly Dictionary<string, SquadRole> RoleOfTrack = new()
    {
        ["FRONTEND"] = SquadRole.Frontend, ["UIUX"] = SquadRole.UIUX, ["DATA"] = SquadRole.Data, ["AI"] = SquadRole.AI,
        ["MOBILE"] = SquadRole.Mobile, ["BACKEND"] = SquadRole.Backend, ["TESTING"] = SquadRole.Testing, ["GAMING"] = SquadRole.Frontend,
    };

    /// <summary>The same order as DemoSeedBuilder.TrackPattern, so a student's squad role matches the track they get.</summary>
    private static readonly string?[] TrackPattern =
    [
        "FRONTEND", "UIUX", "FRONTEND", "DATA", "AI", "FRONTEND", "MOBILE", "BACKEND", "FRONTEND", "UIUX", "DATA", "GAMING",
        "FRONTEND", "TESTING", "AI", "FRONTEND", "UIUX", "DATA", "MOBILE", "FRONTEND", "BACKEND", null, null,
        "BACKEND", "UIUX", "DATA", "TESTING",
    ];

    /// <summary>The seed content of every extra school, in order; the names of the demo school are never reused.</summary>
    public static List<(Spec Spec, SeedContent Content)> All(SeedContent demo)
    {
        var used = demo.School.Students.Select(s => s.FullName)
            .Concat(demo.School.PendingStudents.Select(s => s.FullName))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var picker = new NamePicker(used);
        return Schools.Select((spec, i) => (spec, ContentFor(demo, spec, i, picker))).ToList();
    }

    private static SeedContent ContentFor(SeedContent demo, Spec spec, int schoolIndex, NamePicker names)
    {
        var students = new List<StudentContent>();
        for (var i = 0; i < spec.Students; i++)
        {
            var gender = (i + schoolIndex) % 2 == 0 ? Gender.Male : Gender.Female;
            var (first, last) = names.Next(gender);
            var parentFirst = Boys[(i * 7 + schoolIndex * 3) % Boys.Length];
            var mother = i % 3 == 1;
            students.Add(new StudentContent($"{first} {last}", Classes[i % Classes.Length],
                new ParentContent(mother ? $"{Girls[(i * 5 + schoolIndex) % Girls.Length]} {Surnames[(i * 11 + 3) % Surnames.Length]}" : $"{parentFirst} {last}",
                    mother ? ParentRelation.Mother : ParentRelation.Father),
                gender));
        }

        var pending = new List<PendingStudentContent>();
        for (var i = 0; i < PendingPerSchool; i++)
        {
            var gender = i % 2 == 0 ? Gender.Female : Gender.Male;
            var (first, last) = names.Next(gender);
            var fullName = $"{first} {last}";
            pending.Add(new PendingStudentContent(fullName, Classes[(i + 1) % Classes.Length], ActivationCode(DemoSeedBuilder.EmailFor(fullName)),
                new ParentContent($"{Boys[(i * 13 + schoolIndex) % Boys.Length]} {last}", ParentRelation.Father)));
        }

        var school = demo.School with
        {
            School = new SchoolContent(spec.Key, spec.Name, spec.City, spec.Country),
            DemoStudentEmail = DemoSeedBuilder.EmailFor(students[0].FullName),
            Students = students,
            PendingStudents = pending,
        };
        return demo with { School = school, Squads = SquadsFor(demo.Squads, spec, schoolIndex, students) };
    }

    /// <summary>
    /// Squads of four with a role each from the member's track: the first squad holds the school's demo student, two wait
    /// for review (one after a first round that asked for changes), one is late, and three earlier squads finished a project.
    /// </summary>
    private static SquadsFile SquadsFor(SquadsFile demo, Spec spec, int schoolIndex, List<StudentContent> students)
    {
        // The builder gives the students after the first one their track in TrackPattern order; null means no track.
        var withRole = students.Skip(1).Select((s, i) => (s.FullName, Code: TrackPattern[i % TrackPattern.Length]))
            .Where(s => s.Code is not null).Select(s => (s.FullName, Role: RoleOfTrack[s.Code!])).ToList();
        var pool = new List<(string FullName, SquadRole Role)> { (students[0].FullName, SquadRole.Frontend) };
        pool.AddRange(withRole);

        var squads = new List<SquadContent>();
        for (var n = 0; (n + 1) * SquadSize <= pool.Count && n < 9; n++)
        {
            var members = pool.Skip(n * SquadSize).Take(SquadSize).Select(m => new SquadMemberContent(m.FullName, m.Role)).ToList();
            var (title, description) = Projects[(schoolIndex * 3 + n) % Projects.Length];
            squads.Add(new SquadContent(
                Key: $"{spec.Key}-squad-{n + 1}",
                Name: SquadNames[(schoolIndex * 5 + n) % SquadNames.Length],
                ProjectTitle: title,
                ProjectDescription: description,
                Members: members,
                Tasks: null,
                DoneTasks: 1 + (n * 2 + schoolIndex) % 6,
                Level: (TrackLevel)(n % 3),
                Submitted: n is 1 or 4,
                SubmittedHoursAgo: 20 + n * 4,
                Late: n == 2,
                ChangesRequestedBefore: n == 4));
        }

        var past = squads.Take(3).Select((s, n) =>
        {
            var (title, description) = Projects[(schoolIndex * 3 + n + 8) % Projects.Length];
            return new PastProjectContent($"{spec.Key}-past-{n + 1}", SquadNames[(schoolIndex * 5 + n + 12) % SquadNames.Length],
                title, description, s.Key, EndedDaysAgo: 35 + n * 9, LengthDays: 28);
        }).ToList();

        return demo with { DemoSquadKey = squads[0].Key, Squads = squads, PastProjects = past };
    }

    /// <summary>A six-letter code from the email, in the activation-code alphabet, the same after every run.</summary>
    private static string ActivationCode(string email)
    {
        var bytes = SeedIds.For("activation-code", email).ToByteArray();
        return string.Concat(bytes.Take(6).Select(b => CodeAlphabet[b % CodeAlphabet.Length]));
    }

    /// <summary>First and last names in a fixed order, skipping any full name already used.</summary>
    private sealed class NamePicker(HashSet<string> used)
    {
        private int _boy;
        private int _girl;

        public (string First, string Last) Next(Gender gender)
        {
            while (true)
            {
                var turn = gender == Gender.Male ? _boy++ : _girl++;
                var firsts = gender == Gender.Male ? Boys : Girls;
                if (turn >= firsts.Length * Surnames.Length) throw new InvalidOperationException("No more demo names to give.");
                // Each first name goes through every surname once, starting at a different one.
                var first = firsts[turn % firsts.Length];
                var last = Surnames[(turn / firsts.Length + turn % firsts.Length * 5) % Surnames.Length];
                if (used.Add($"{first} {last}")) return (first, last);
            }
        }
    }
}
