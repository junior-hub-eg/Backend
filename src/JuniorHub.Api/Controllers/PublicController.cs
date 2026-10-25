using JuniorHub.Api.Http;
using JuniorHub.Application.Learning;
using JuniorHub.Application.Mentorship;
using JuniorHub.Application.Recruitment;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// Public catalog endpoints (6. الموقع العام قبل تسجيل الدخول):
/// browse active mentors, practice internship jobs, courses / tracks, and intern project showcase.
/// Accessible without logging in.
/// </summary>
[ApiController]
[Route("api/v1/public")]
[AllowAnonymous]
[AllowWithoutTrack]
public sealed class PublicController : ControllerBase
{
    /// <summary>
    /// Public mentor browse: active mentors with filtering by track code, minimum experience, and search term.
    /// Maps to /monitor mentor browse before sign-in.
    /// </summary>
    [HttpGet("mentors")]
    [ProducesResponseType<IReadOnlyList<MentorDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mentors(
        [FromQuery] string? track,
        [FromQuery] int? minExperience,
        [FromQuery] string? search,
        [FromServices] GetPublicMentorsHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(track, minExperience, search, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Public practice job listings (always Simulation): browse available jobs with optional track and search filter.
    /// Maps to /recruitment job listings before sign-in.
    /// </summary>
    [HttpGet("jobs")]
    [ProducesResponseType<JobListDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Jobs(
        [FromQuery] string? track,
        [FromQuery] string? search,
        [FromServices] GetPublicJobsHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(track, search, cancellationToken));

    /// <summary>
    /// Public tracks and course catalog: returns all tracks with lesson flags and video counts.
    /// Maps to /courses before sign-in.
    /// </summary>
    [HttpGet("tracks")]
    [ProducesResponseType<IReadOnlyList<PublicTrackDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Tracks(
        [FromServices] GetPublicTracksHandler handler,
        CancellationToken cancellationToken) =>
        Ok(await handler.HandleAsync(cancellationToken));

    /// <summary>
    /// Public intern showcase: lists active intern squads and projects.
    /// Maps to /interns before sign-in.
    /// </summary>
    [HttpGet("interns")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Interns(
        [FromServices] JuniorHubDbContext db,
        CancellationToken cancellationToken)
    {
        var squads = await db.Squads.AsNoTracking()
            .Include(s => s.Members)
            .OrderByDescending(s => s.ProjectStatus)
            .Take(20)
            .Select(s => new
            {
                s.Id,
                s.Name,
                ProjectTitle = s.ProjectTitle ?? s.Name,
                ProjectDescription = s.ProjectDescription ?? "",
                Level = s.Level.ToString(),
                Status = s.ProjectStatus.ToString(),
                MembersCount = s.Members.Count
            })
            .ToListAsync(cancellationToken);

        return Ok(squads);
    }

    /// <summary>A teacher's booking link (/book/{slug}): name, school, office and office hours in the next two weeks.</summary>
    [HttpGet("teachers/{slug}")]
    [ProducesResponseType<JuniorHub.Application.Teachers.PublicTeacherDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Teacher(string slug, [FromServices] JuniorHub.Application.Teachers.GetPublicTeacherHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(slug, ct)).ToActionResult(this);
}
