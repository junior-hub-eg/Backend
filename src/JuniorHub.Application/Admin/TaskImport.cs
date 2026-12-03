using System.Globalization;
using JuniorHub.Application.Abstractions;
using JuniorHub.Application.Common;
using JuniorHub.Application.Interns;
using JuniorHub.Domain.Enums;
using JuniorHub.Domain.Interns;

namespace JuniorHub.Application.Admin;

/*
 * Decision of 3 Dec 2026: the admin and the squad's mentor add a sprint's tasks from a sheet (Excel or CSV) instead of
 * one by one. The file is read first and shown row by row (who each task is for, its points and deadline, and what is
 * wrong); nothing is saved while any row is wrong. Saving adds every task to the active sprint at once.
 */

/// <summary>A member a sheet may name: by e-mail, full name or a first name no one else in the squad has.</summary>
public sealed record SheetMember(Guid StudentId, string FullName, string Email, SquadRole Role);

public sealed record TaskImportRowDto(
    int Line, string Title, string? Description, Guid? AssigneeStudentId, string? AssigneeName, string? Role, int StoryPoints,
    DateOnly DueDate, IReadOnlyList<string> Errors);

/// <param name="Created">How many tasks were added: 0 for a preview, or when a row is wrong.</param>
public sealed record TaskImportDto(string SprintName, DateOnly SprintEnd, int Created, bool HasErrors, IReadOnlyList<TaskImportRowDto> Rows);

public static class TaskImportErrors
{
    public static readonly Error UnreadableFile =
        new("SHEET_UNREADABLE", "Upload an Excel (.xlsx) or CSV file. Older .xls files: save them as .xlsx first.", ErrorType.Validation);
    public static readonly Error NoTitleColumn =
        new("SHEET_NO_TITLE_COLUMN", "The first row needs a Title column (Title, Description, Assignee, Story points, Deadline).", ErrorType.Validation);
    public static readonly Error Empty = new("SHEET_EMPTY", "The sheet has no tasks under its headers.", ErrorType.Validation);
    public static readonly Error TooManyRows =
        new("SHEET_TOO_MANY_ROWS", $"Up to {TaskSheet.MaxRows} tasks per sheet.", ErrorType.Validation);
}

public sealed class ImportSquadTasksHandler(
    IAdminSquadsRepository squads, IInternsRepository interns, IUnitOfWork unitOfWork, ILiveUpdates live, TimeProvider clock)
{
    private static readonly string[] TitleHeaders = ["title", "task", "taskname", "tasktitle", "العنوان", "التاسك", "المهمة", "اسمالتاسك", "اسمالمهمة"];
    private static readonly string[] DescriptionHeaders = ["description", "details", "desc", "notes", "الوصف", "التفاصيل", "ملاحظات"];
    private static readonly string[] AssigneeHeaders =
        ["assignee", "assignedto", "assigned", "member", "student", "owner", "email", "e-mail", "الطالب", "المسؤول", "العضو", "الطالبة", "مسندإلى"];
    private static readonly string[] PointsHeaders = ["storypoints", "points", "sp", "estimate", "النقاط", "storypoint"];
    private static readonly string[] DeadlineHeaders =
        ["deadline", "duedate", "due", "enddate", "date", "الموعد", "الموعدالنهائي", "الديدلاين", "التاريخ", "آخرميعاد"];

    /// <param name="save">false reads the sheet and shows it; true also adds the tasks when no row is wrong.</param>
    public async Task<Result<TaskImportDto>> HandleAsync(Guid squadId, Stream file, string? fileName, bool save, CancellationToken cancellationToken)
    {
        var squad = await squads.FindSquadAsync(squadId, cancellationToken);
        if (squad is null) return AdminErrors.SquadNotFound;
        if (squad.ProjectStatus == ProjectStatus.Completed) return SquadAdminErrors.SquadCompleted;
        var sprint = await squads.FindActiveSprintAsync(squadId, cancellationToken);
        if (sprint is null) return SquadAdminErrors.NoActiveSprint;

        var sheet = TaskSheet.Read(file, fileName);
        if (sheet is null) return TaskImportErrors.UnreadableFile;
        var headerAt = sheet.FindIndex(r => r.Any(c => !string.IsNullOrWhiteSpace(c)));
        if (headerAt < 0) return TaskImportErrors.Empty;
        var headers = sheet[headerAt].Select(TaskSheet.Key).ToList();
        int Column(string[] names) => headers.FindIndex(h => names.Contains(h));
        var (title, description, assignee, points, deadline) =
            (Column(TitleHeaders), Column(DescriptionHeaders), Column(AssigneeHeaders), Column(PointsHeaders), Column(DeadlineHeaders));
        if (title < 0) return TaskImportErrors.NoTitleColumn;

        var lines = sheet.Select((cells, i) => (Cells: cells, Line: i + 1)).Skip(headerAt + 1)
            .Where(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (lines.Count == 0) return TaskImportErrors.Empty;
        if (lines.Count > TaskSheet.MaxRows) return TaskImportErrors.TooManyRows;

        var members = await squads.GetSheetMembersAsync(squadId, cancellationToken);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var rows = new List<TaskImportRowDto>();
        foreach (var (cells, line) in lines)
        {
            string Cell(int column) => column >= 0 && column < cells.Length ? cells[column].Trim() : "";
            var errors = new List<string>();

            var rowTitle = Cell(title);
            if (rowTitle.Length == 0) errors.Add("Write the task's title.");
            else if (rowTitle.Length > 200) errors.Add("The title is longer than 200 characters.");
            var rowDescription = Cell(description);
            if (rowDescription.Length > 2000) errors.Add("The description is longer than 2000 characters.");

            SheetMember? member = null;
            var who = Cell(assignee);
            if (who.Length > 0)
            {
                member = Match(members, who);
                if (member is null) errors.Add($"No member of this squad is called \"{who}\".");
            }

            var rowPoints = 1;
            var pointsText = Cell(points);
            if (pointsText.Length > 0)
            {
                if (double.TryParse(pointsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) && p == Math.Floor(p) && p is >= 1 and <= 13)
                    rowPoints = (int)p;
                else errors.Add("Story points are a whole number from 1 to 13.");
            }

            var due = sprint.EndDate;
            var dueText = Cell(deadline);
            if (dueText.Length > 0)
            {
                if (TaskSheet.ParseDate(dueText) is { } day)
                {
                    due = day;
                    if (day < today) errors.Add("The deadline has passed.");
                }
                else errors.Add($"Write the deadline as 2026-12-10 (\"{dueText}\").");
            }

            rows.Add(new TaskImportRowDto(line, rowTitle, rowDescription.Length == 0 ? null : rowDescription, member?.StudentId,
                member?.FullName, member?.Role.ToString(), rowPoints, due, errors));
        }

        var hasErrors = rows.Any(r => r.Errors.Count > 0);
        if (!save || hasErrors) return new TaskImportDto(sprint.Name, sprint.EndDate, 0, hasErrors, rows);

        var now = clock.GetUtcNow().UtcDateTime;
        var order = sprint.Tasks.Count;
        var created = rows.Select(r => new SquadTask
        {
            SprintId = sprint.Id,
            Title = r.Title,
            Description = r.Description,
            AssigneeStudentId = r.AssigneeStudentId,
            StoryPoints = r.StoryPoints,
            DueUtc = SquadTask.EndOfDay(r.DueDate),
            SortOrder = ++order,
            UpdatedUtc = now,
        }).ToList();
        foreach (var task in created) squads.Add(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        foreach (var task in created) await TaskMoves.AnnounceAsync(interns, live, squadId, task, 0, cancellationToken);
        return new TaskImportDto(sprint.Name, sprint.EndDate, created.Count, false, rows);
    }

    private static SheetMember? Match(IReadOnlyList<SheetMember> members, string who)
    {
        static string Norm(string s) => string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        var key = Norm(who);
        var byEmail = members.FirstOrDefault(m => Norm(m.Email) == key);
        if (byEmail is not null) return byEmail;
        var byName = members.Where(m => Norm(m.FullName) == key).ToList();
        if (byName.Count == 1) return byName[0];
        var byFirst = members.Where(m => Norm(m.FullName).Split(' ')[0] == key).ToList();
        return byFirst.Count == 1 ? byFirst[0] : null;
    }
}
