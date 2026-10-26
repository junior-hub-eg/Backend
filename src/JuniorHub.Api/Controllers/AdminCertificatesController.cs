using JuniorHub.Api.Http;
using JuniorHub.Application.Certificates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// Track completion and capstone certificates (26 Oct 2026): students who earned one wait for the admin's approval, the
/// admin signs, issues by hand or revokes. Anyone verifies a credential id on GET /recruitment/certificates/{code}.
/// </summary>
[ApiController]
[Route("api/v1/admin")]
[Authorize(Roles = "Admin")]
[AllowWithoutTrack]
public sealed class AdminCertificatesController : ControllerBase
{
    /// <summary>Certificates, newest first. status: Pending, Issued or Revoked; kind: TrackCompletion or Capstone; q searches name, title and id.</summary>
    [HttpGet("certificates")]
    [ProducesResponseType<AdminCertificatePageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] string? trackCode, [FromQuery] string? kind, [FromQuery] string? q,
        [FromQuery] int? page, [FromQuery] int? pageSize, [FromServices] GetAdminCertificatesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(status, trackCode, kind, q, page, pageSize, cancellationToken)).ToActionResult(this);

    /// <summary>Issued, pending and revoked counts, issued this month, and counts per track.</summary>
    [HttpGet("certificates/stats")]
    [ProducesResponseType<AdminCertificateStatsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Stats([FromServices] GetAdminCertificateStatsHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);

    [HttpGet("certificates/{id:guid}")]
    [ProducesResponseType<AdminCertificateDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, [FromServices] GetAdminCertificateHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Issues and signs a certificate by hand. 409 CERTIFICATE_EXISTS when one is pending or issued already.</summary>
    [HttpPost("certificates")]
    [ProducesResponseType<AdminCertificateDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Issue(
        [FromBody] IssueCertificateRequest request, [FromServices] IssueCertificateHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).ToActionResult(this);

    /// <summary>Signs a pending certificate; the student is notified.</summary>
    [HttpPost("certificates/{id:guid}/approve")]
    [ProducesResponseType<AdminCertificateDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Approve(Guid id, [FromServices] ApproveCertificateHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, cancellationToken)).ToActionResult(this);

    /// <summary>Revokes a pending or issued certificate with a reason; verification then shows it as revoked.</summary>
    [HttpPost("certificates/{id:guid}/revoke")]
    [ProducesResponseType<AdminCertificateDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Revoke(
        Guid id, [FromBody] RevokeCertificateRequest request, [FromServices] RevokeCertificateHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(id, request, cancellationToken)).ToActionResult(this);

    /// <summary>Adds a pending certificate for every eligible student who has none yet (safe to run again).</summary>
    [HttpPost("certificates/scan")]
    [ProducesResponseType<CertificateScanResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Scan([FromServices] ScanCertificatesHandler handler, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(cancellationToken)).ToActionResult(this);
}
