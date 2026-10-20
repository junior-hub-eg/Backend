namespace JuniorHub.Application.Abstractions;

/// <summary>The signed-in mentor (decision of 21 Oct 2026): monitor endpoints work only on this mentor's squads.</summary>
public interface ICurrentMentor
{
    Guid Id { get; }
}
