namespace JuniorHub.Domain.Enums;

/// <summary>A link the admin prepares with a catalog project for its squads (27 Oct 2026).</summary>
public enum ProjectLinkKind
{
    /// <summary>The squad's chat group, for example WhatsApp, Discord or Slack.</summary>
    Chat,

    /// <summary>The squad's meeting, for example Google Meet or Zoom.</summary>
    Meeting,

    /// <summary>The Figma file of the design.</summary>
    Figma,

    /// <summary>The GitHub repository to start from.</summary>
    GitHub,

    /// <summary>A shared folder, for example Google Drive.</summary>
    Drive,

    /// <summary>A brief, a document or a board, for example Google Docs, Notion or Trello.</summary>
    Docs,

    Other,
}
