using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security;
using System.Text;
using System.Text.Json;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JuniorHub.Tests.Api.TracksApiTests;

namespace JuniorHub.Tests.Api;

/// <summary>
/// 3 Dec 2026: the admin and the squad's mentor add a sprint's tasks from an Excel or CSV sheet. The sheet is shown row by
/// row first; nothing is saved while a row is wrong; saving adds every task to the active sprint at once.
/// </summary>
public sealed class TaskSheetImportApiTests
{
    private sealed record Member(Guid Id, string FullName, string Email);

    private static async Task<(ApiFactory Factory, HttpClient Client, Guid SquadId, List<Member> Members, string Admin, string Monitor, string Other, string Student)> SetUpAsync()
    {
        var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var admin = await client.AdminTokenAsync();
        var student = await client.LoginWithTrackAsync(trackCode: "FRONTEND");
        var (squadId, _, monitorId) = await InternTaskFlow.SquadAsync(client, student);
        var monitor = await InternTaskFlow.MonitorTokenAsync(factory, client, monitorId);
        List<Member> members;
        Guid otherId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<JuniorHubDbContext>();
            members = await (
                from m in db.SquadMembers
                where m.SquadId == squadId && m.LeftUtc == null
                join u in db.Users on m.StudentId equals u.Id
                orderby m.JoinedUtc
                select new Member(m.StudentId, u.FullName, u.Email)).ToListAsync();
            otherId = await db.Mentors.Where(m => m.Id != monitorId).Select(m => m.Id).FirstAsync();
        }
        var other = await InternTaskFlow.MonitorTokenAsync(factory, client, otherId);
        return (factory, client, squadId, members, admin, monitor, other, student);
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, string path, string token, byte[] file, string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(content, "file", fileName);
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request);
    }

    private static async Task<JsonElement> OkAsync(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }

    private static string Day(int fromToday) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(fromToday).ToString("yyyy-MM-dd");

    [Fact]
    public async Task A_csv_sheet_is_shown_first_and_saved_only_when_every_row_is_right()
    {
        var (factory, client, squadId, members, admin, _, _, _) = await SetUpAsync();
        await using var _f = factory;
        var (first, second) = (members[0], members[1]);
        var path = $"/api/v1/admin/squads/{squadId}/tasks/import";

        // Semicolons, a byte-order mark and headers written differently, as Excel saves a CSV.
        var wrong = "﻿Task;Details;Assigned to;SP;Due date\r\n" +
                    $"Build the login page;\"Email and password; show errors\";{first.Email.ToUpperInvariant()};3;{Day(3)}\r\n" +
                    $"Design the home page;;{second.FullName};20;{Day(-2)}\r\n" +
                    ";;;;\r\n" +
                    "Write the API docs;;Nobody Here;;\r\n";
        var preview = await OkAsync(await UploadAsync(client, path + "?save=true", admin, Encoding.UTF8.GetBytes(wrong), "tasks.csv"));
        Assert.True(preview.GetProperty("hasErrors").GetBoolean());
        Assert.Equal(0, preview.GetProperty("created").GetInt32());
        var rows = preview.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(3, rows.Count);
        Assert.Equal(first.Id, rows[0].GetProperty("assigneeStudentId").GetGuid());
        Assert.Equal("Email and password; show errors", rows[0].GetProperty("description").GetString());
        Assert.Empty(rows[0].GetProperty("errors").EnumerateArray());
        Assert.Equal(2, rows[1].GetProperty("errors").GetArrayLength());
        Assert.Equal(5, rows[2].GetProperty("line").GetInt32());
        Assert.Single(rows[2].GetProperty("errors").EnumerateArray());

        var detail = await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin));
        Assert.DoesNotContain(detail.GetProperty("tasks").EnumerateArray(), t => t.GetProperty("title").GetString() == "Build the login page");

        var right = "Title,Description,Assignee,Story points,Deadline\n" +
                    $"Build the login page,\"Email and password, show errors\",{first.Email},3,{Day(3)}\n" +
                    $"Design the home page,,{second.FullName},5,\n" +
                    "Write the API docs,,,,\n";
        var shown = await OkAsync(await UploadAsync(client, path, admin, Encoding.UTF8.GetBytes(right), "tasks.csv"));
        Assert.False(shown.GetProperty("hasErrors").GetBoolean());
        Assert.Equal(0, shown.GetProperty("created").GetInt32());

        var saved = await OkAsync(await UploadAsync(client, path + "?save=true", admin, Encoding.UTF8.GetBytes(right), "tasks.csv"));
        Assert.Equal(3, saved.GetProperty("created").GetInt32());
        var tasks = (await OkAsync(await client.GetAsync($"/api/v1/admin/squads/{squadId}/full", admin))).GetProperty("tasks").EnumerateArray().ToList();
        var login = tasks.Single(t => t.GetProperty("title").GetString() == "Build the login page");
        Assert.Equal(first.Id, login.GetProperty("assigneeStudentId").GetGuid());
        Assert.Equal(3, login.GetProperty("storyPoints").GetInt32());
        var home = tasks.Single(t => t.GetProperty("title").GetString() == "Design the home page");
        Assert.Equal(second.Id, home.GetProperty("assigneeStudentId").GetGuid());
        Assert.Equal(JsonValueKind.Null, tasks.Single(t => t.GetProperty("title").GetString() == "Write the API docs").GetProperty("assigneeStudentId").ValueKind);
    }

    [Fact]
    public async Task The_squads_mentor_imports_an_excel_sheet_and_no_one_else_can()
    {
        var (factory, client, squadId, members, admin, monitor, other, student) = await SetUpAsync();
        await using var _f = factory;
        var path = $"/api/v1/monitor/squads/{squadId}/tasks/import";
        var due = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(4);
        var serial = due.ToDateTime(TimeOnly.MinValue).ToOADate().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sheet = Xlsx(
            ["Title", "Assignee", "Story points", "Deadline"],
            ["Set up the database", members[0].FullName, "2", serial],
            ["Plan the screens", members[1].Email, "", ""]);

        foreach (var token in new[] { other, student })
            Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync(client, path + "?save=true", token, sheet, "Sprint 2.xlsx")).StatusCode);

        var saved = await OkAsync(await UploadAsync(client, path + "?save=true", monitor, sheet, "Sprint 2.xlsx"));
        Assert.Equal(2, saved.GetProperty("created").GetInt32());
        var rows = saved.GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(due.ToString("yyyy-MM-dd"), rows[0].GetProperty("dueDate").GetString());
        Assert.Equal(saved.GetProperty("sprintEnd").GetString(), rows[1].GetProperty("dueDate").GetString());

        var full = await OkAsync(await client.GetAsync($"/api/v1/monitor/squads/{squadId}/full", monitor));
        Assert.Contains(full.GetProperty("tasks").EnumerateArray(), t => t.GetProperty("title").GetString() == "Set up the database");

        // A file that is not a sheet, or a sheet without a title column, is refused.
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, path, monitor, [1, 2, 3], "tasks.xls")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await UploadAsync(client, path, monitor, Encoding.UTF8.GetBytes("Name,Points\nx,1\n"), "tasks.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await UploadAsync(client, $"/api/v1/admin/squads/{squadId}/tasks/import", admin, [], "x.csv")).StatusCode);
    }

    /// <summary>A minimal workbook: the first row's cells as shared strings, the rest inline (as Excel and Google Sheets mix them).</summary>
    private static byte[] Xlsx(params string[][] rows)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Write(string path, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open());
                writer.Write(xml);
            }
            const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            Write("xl/workbook.xml",
                $"<workbook xmlns=\"{ns}\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Tasks\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Write("xl/_rels/workbook.xml.rels",
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/tasks.xml\" Type=\"worksheet\"/></Relationships>");
            Write("xl/sharedStrings.xml", $"<sst xmlns=\"{ns}\">" + string.Concat(rows[0].Select(h => $"<si><t>{SecurityElement.Escape(h)}</t></si>")) + "</sst>");
            var body = new StringBuilder();
            for (var r = 0; r < rows.Length; r++)
            {
                body.Append($"<row r=\"{r + 1}\">");
                for (var c = 0; c < rows[r].Length; c++)
                {
                    var cell = $"{(char)('A' + c)}{r + 1}";
                    var value = rows[r][c];
                    if (r == 0) body.Append($"<c r=\"{cell}\" t=\"s\"><v>{c}</v></c>");
                    else if (double.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out _)) body.Append($"<c r=\"{cell}\"><v>{value}</v></c>");
                    else if (value.Length > 0) body.Append($"<c r=\"{cell}\" t=\"inlineStr\"><is><t>{SecurityElement.Escape(value)}</t></is></c>");
                }
                body.Append("</row>");
            }
            Write("xl/worksheets/tasks.xml", $"<worksheet xmlns=\"{ns}\"><sheetData>{body}</sheetData></worksheet>");
        }
        return buffer.ToArray();
    }
}
