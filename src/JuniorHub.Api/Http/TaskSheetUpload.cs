using JuniorHub.Application.Admin;
using JuniorHub.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Http;

/// <summary>The uploaded task sheet (form field "file"), for the admin's and the mentor's import.</summary>
internal static class TaskSheetUpload
{
    public const long MaxBytes = 2 * 1024 * 1024;

    private static readonly Error NoFile = new("SHEET_MISSING", "Choose an Excel or CSV file of up to 2 MB.", ErrorType.Validation);

    public static async Task<IActionResult> ImportAsync(
        ControllerBase controller, Guid squadId, bool save, ImportSquadTasksHandler handler, CancellationToken cancellationToken)
    {
        var request = controller.Request;
        var form = request.HasFormContentType ? await request.ReadFormAsync(cancellationToken) : null;
        if ((form?.Files.GetFile("file") ?? form?.Files.FirstOrDefault()) is not { Length: > 0 and <= MaxBytes } file)
            return NoFile.ToProblem(controller.HttpContext);
        await using var stream = file.OpenReadStream();
        return (await handler.HandleAsync(squadId, stream, file.FileName, save, cancellationToken)).ToActionResult(controller);
    }
}
