namespace JuniorHub.Domain.Enums;

/// <summary>A link to a squad member's work, for the session with the mentor.</summary>
public enum WorkLinkKind
{
    /// <summary>The Figma file or prototype (UI/UX).</summary>
    Figma,

    /// <summary>The GitHub repository.</summary>
    GitHub,

    /// <summary>The site online, for example on Vercel (Frontend).</summary>
    LiveSite,

    /// <summary>The API on its server, for example its Swagger page (Backend).</summary>
    Api,

    /// <summary>Something to try: a demo, a dashboard, a notebook or a build (Mobile, AI, Data, Gaming).</summary>
    Demo,

    /// <summary>The test plan or bug report (Testing).</summary>
    TestReport,

    /// <summary>The squad's daily standup meeting, for example Google Meet or Zoom.</summary>
    Standup,

    /// <summary>The squad's backlog grooming meeting, for example Google Meet or Zoom.</summary>
    Grooming,

    /// <summary>Anything else that shows the work.</summary>
    Other,
}
