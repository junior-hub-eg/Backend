using System.Text.RegularExpressions;
using JuniorHub.Domain.Common;

namespace JuniorHub.Domain.Recruitment;

/// <summary>Issued for a passed attempt. Always states it is not a job offer (BR-12).</summary>
public sealed partial class SimulationCertificate : Entity
{
    public const string Disclaimer = "Simulation completed. This is not a job offer.";

    private SimulationCertificate() { }

    internal SimulationCertificate(Guid simulationAttemptId, string certificateCode, DateTime issuedUtc)
    {
        if (!CodeFormat().IsMatch(certificateCode))
            throw new ArgumentException("Certificate code must look like JH-SIM-XXXXXX.", nameof(certificateCode));

        SimulationAttemptId = simulationAttemptId;
        CertificateCode = certificateCode;
        IssuedUtc = issuedUtc;
    }

    public Guid SimulationAttemptId { get; private set; }

    /// <summary>Unique, for example "JH-SIM-4F7K2Q".</summary>
    public string CertificateCode { get; private set; } = "";
    public DateTime IssuedUtc { get; private set; }

    [GeneratedRegex("^JH-SIM-[A-Z0-9]{6}$")]
    private static partial Regex CodeFormat();
}
