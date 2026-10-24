using JuniorHub.Api.Http;
using JuniorHub.Application.Recruitment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>Recruitment Practice: practice jobs, the 5-question interview and simulation certificates (US-36 to US-40).</summary>
[ApiController]
[Route("api/v1")]
public sealed class RecruitmentController : ControllerBase
{
    /// <summary>The practice jobs (always Simulation). Accessible without sign-in.</summary>
    [AllowAnonymous]
    [HttpGet("recruitment/jobs")]
    [ProducesResponseType<JobListDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Jobs(
        [FromServices] GetJobsHandler handler,
        [FromServices] GetPublicJobsHandler publicHandler,
        CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
        }
        return Ok(await publicHandler.HandleAsync(null, null, cancellationToken));
    }

    /// <summary>A practice job, the student's application, and its 5 questions (no answers) once they applied.</summary>
    [HttpGet("recruitment/jobs/{id:guid}")]
    [ProducesResponseType<JobDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Job(Guid id, [FromServices] GetJobHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Apply to a practice job. 409 ALREADY_APPLIED the second time.</summary>
    [HttpPost("recruitment/jobs/{id:guid}/apply")]
    [ProducesResponseType<JobDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Apply(Guid id, [FromServices] ApplyToJobHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Submit the interview: one option index per question. 60% passes and issues a certificate.</summary>
    [HttpPost("recruitment/jobs/{id:guid}/interview")]
    [ProducesResponseType<InterviewResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Interview(
        Guid id, [FromBody] InterviewAnswersRequest request, [FromServices] SubmitInterviewHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>The student's simulation certificates, newest first.</summary>
    [HttpGet("student/certificates")]
    [ProducesResponseType<IReadOnlyList<CertificateDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MyCertificates([FromServices] GetMyCertificatesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    /// <summary>Anyone can check a certificate code, for example JH-SIM-4F7K2Q.</summary>
    [AllowAnonymous]
    [HttpGet("recruitment/certificates/{code}")]
    [ProducesResponseType<CertificateDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Verify(string code, [FromServices] VerifyCertificateHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(code, cancellationToken)).ToActionResult(this);
}
