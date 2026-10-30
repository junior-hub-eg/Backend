using JuniorHub.Api.Http;
using JuniorHub.Application.TeachingAi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JuniorHub.Api.Controllers;

/// <summary>
/// The teacher's side of the AI features (review notes of 25 Oct 2026): linking track videos to their subject, and grammar
/// passages they photograph, review and publish. AI_UNAVAILABLE (503) when the AI service cannot answer.
/// </summary>
[ApiController]
[Route("api/v1/teacher")]
[Authorize(Roles = "Teacher")]
[AllowWithoutTrack]
public sealed class TeacherTeachingAiController : ControllerBase
{
    /// <summary>Every track video, and whether the teacher already linked it.</summary>
    [HttpGet("track-videos")]
    [ProducesResponseType<IReadOnlyList<TeacherTrackVideoDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> TrackVideos([FromServices] GetTeacherTrackVideosHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The video's 3-point summary and 3 AI ideas to link it to one of the teacher's subjects.</summary>
    [HttpPost("track-videos/{id:guid}/link-ideas")]
    [ProducesResponseType<LinkSuggestionsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> LinkIdeas(Guid id, [FromBody] SuggestLinksRequest request, [FromServices] SuggestVideoLinksHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Saves the link the teacher chose or wrote; the AI writes the students' 2-question Quick Check.</summary>
    [HttpPost("video-links")]
    [ProducesResponseType<VideoLinkDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveLink([FromBody] SaveVideoLinkRequest request, [FromServices] SaveVideoLinkHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    [HttpGet("video-links")]
    [ProducesResponseType<IReadOnlyList<VideoLinkDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Links([FromServices] GetTeacherVideoLinksHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    [HttpDelete("video-links/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteLink(Guid id, [FromServices] DeleteVideoLinkHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToNoContent(this);

    /// <summary>AI Integration page: the concept videos, the teacher's subjects, grades and classes, and their published lessons.</summary>
    [HttpGet("concept-videos")]
    [ProducesResponseType<ConceptVideosPageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConceptVideos([FromServices] GetConceptVideosHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The video's summary in 3 points (written by the AI the first time, then kept). language: ar (default) or en.</summary>
    [HttpGet("concept-videos/{id:guid}/summary")]
    [ProducesResponseType<ConceptSummaryDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConceptSummary(Guid id, [FromQuery] string? language, [FromServices] GetConceptSummaryHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, language, ct)).ToActionResult(this);

    /// <summary>3 AI ideas to link the video to one of the teacher's subjects; send the ideas already shown in avoid for new ones.</summary>
    [HttpPost("concept-videos/{id:guid}/link-ideas")]
    [ProducesResponseType<ConceptIdeasDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConceptIdeas(Guid id, [FromBody] ConceptIdeasRequest request, [FromServices] SuggestConceptIdeasHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>The teacher approves a link (an idea or their own); the AI writes the 2-question Quick Check. A draft until published.</summary>
    [HttpPost("concept-videos/{id:guid}/lessons")]
    [ProducesResponseType<TeacherConceptLessonDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApproveConceptLink(
        Guid id, [FromBody] ApproveConceptLinkRequest request, [FromServices] ApproveConceptLinkHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>Publishes the lesson to some of the teacher's classes.</summary>
    [HttpPost("concept-lessons/{id:guid}/publish")]
    [ProducesResponseType<TeacherConceptLessonDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> PublishConceptLesson(
        Guid id, [FromBody] PublishConceptLessonRequest request, [FromServices] PublishConceptLessonHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    [HttpDelete("concept-lessons/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteConceptLesson(Guid id, [FromServices] DeleteConceptLessonHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToNoContent(this);

    /// <summary>A photo (or text) of a grammar passage: read and parsed by the AI, kept as a draft to review.</summary>
    [HttpPost("grammar/passages")]
    [RequestSizeLimit(10_000_000)]
    [ProducesResponseType<GrammarPassageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddPassage([FromBody] AddPassageRequest request, [FromServices] AddTeacherPassageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    [HttpGet("grammar/passages")]
    [ProducesResponseType<IReadOnlyList<GrammarPassageDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Passages([FromServices] GetTeacherPassagesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The teacher's corrections; a published passage goes back to draft.</summary>
    [HttpPut("grammar/passages/{id:guid}")]
    [ProducesResponseType<GrammarPassageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdatePassage(
        Guid id, [FromBody] UpdatePassageRequest request, [FromServices] UpdateTeacherPassageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>After the review: the students of the passage's grade see it.</summary>
    [HttpPost("grammar/passages/{id:guid}/publish")]
    [ProducesResponseType<GrammarPassageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(Guid id, [FromServices] PublishTeacherPassageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToActionResult(this);

    [HttpDelete("grammar/passages/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePassage(Guid id, [FromServices] DeletePassageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, ct)).ToNoContent(this);
}

/// <summary>
/// The student's side: the videos their teachers linked to a subject with a Quick Check, and the grammar coach (topics,
/// lessons, sentences to parse, Quick Checks, passages). School features, so no track is needed.
/// </summary>
[ApiController]
[Route("api/v1/student")]
[Authorize(Roles = "Student")]
[AllowWithoutTrack]
public sealed class StudentTeachingAiController : ControllerBase
{
    [HttpGet("video-links")]
    [ProducesResponseType<IReadOnlyList<VideoLinkDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Links([FromServices] GetStudentVideoLinksHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Answers the 2-question Quick Check under a linked video (once); XP for each right answer.</summary>
    [HttpPost("video-links/{id:guid}/check")]
    [ProducesResponseType<VideoLinkResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Check(Guid id, [FromBody] CheckVideoLinkRequest request, [FromServices] CheckVideoLinkHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>The AI concept videos the student's teachers published to their classes, with the teacher's link and a Quick Check.</summary>
    [HttpGet("concept-lessons")]
    [ProducesResponseType<IReadOnlyList<StudentConceptLessonDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ConceptLessons([FromServices] GetStudentConceptLessonsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>Answers the Quick Check under a concept video (once); XP for each right answer.</summary>
    [HttpPost("concept-lessons/{id:guid}/check")]
    [ProducesResponseType<ConceptCheckResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CheckConceptLesson(
        Guid id, [FromBody] CheckConceptLessonRequest request, [FromServices] CheckConceptLessonHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>The grammar topics with the student's status in each: New, Practicing or Mastered.</summary>
    [HttpGet("grammar/topics")]
    [ProducesResponseType<IReadOnlyList<GrammarTopicDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Topics([FromServices] GetGrammarTopicsHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>The explanation in 3-4 points, 2 solved sentences, and a new sentence to parse.</summary>
    [HttpPost("grammar/topics/{key}/lesson")]
    [ProducesResponseType<GrammarLessonDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Lesson(string key, [FromServices] StartGrammarLessonHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(key, ct)).ToActionResult(this);

    /// <summary>The role chosen for each word, in order. Right: XP and a harder sentence. Wrong: what, why and guiding questions.</summary>
    [HttpPost("grammar/exercises/{id:guid}/answer")]
    [ProducesResponseType<SentenceResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Answer(Guid id, [FromBody] AnswerSentenceRequest request, [FromServices] AnswerGrammarSentenceHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>A 5-question Quick Check of the topic.</summary>
    [HttpPost("grammar/topics/{key}/quick-check")]
    [ProducesResponseType<GrammarQuizDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> QuickCheck(string key, [FromServices] StartGrammarQuizHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(key, ct)).ToActionResult(this);

    /// <summary>The Quick Check's answers; 4 of 5 or more makes the topic Mastered.</summary>
    [HttpPost("grammar/quick-checks/{id:guid}/answer")]
    [ProducesResponseType<GrammarQuizResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AnswerQuickCheck(Guid id, [FromBody] AnswerQuizRequest request, [FromServices] AnswerGrammarQuizHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(id, request, ct)).ToActionResult(this);

    /// <summary>"اسأل المساعد الذكي": a short answer about the topic; context is the sentence on screen, history the last turns.</summary>
    [HttpPost("grammar/topics/{key}/ask")]
    [ProducesResponseType<AskGrammarResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ask(string key, [FromBody] AskGrammarRequest request, [FromServices] AskGrammarHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(key, request, ct)).ToActionResult(this);

    /// <summary>The student's own passages and the ones their teachers published.</summary>
    [HttpGet("grammar/passages")]
    [ProducesResponseType<IReadOnlyList<GrammarPassageDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Passages([FromServices] GetStudentPassagesHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToActionResult(this);

    /// <summary>A photo (or text) of a passage, read and parsed for the student.</summary>
    [HttpPost("grammar/passages")]
    [RequestSizeLimit(10_000_000)]
    [ProducesResponseType<GrammarPassageDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddPassage([FromBody] AddPassageRequest request, [FromServices] AddStudentPassageHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(request, ct)).ToActionResult(this);

    /// <summary>Deletes one of the student's own passages; a passage their teacher published cannot be deleted. 404 PASSAGE_NOT_FOUND.</summary>
    [HttpDelete("grammar/passages/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeletePassage(Guid id, [FromServices] DeleteStudentPassageHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(id, ct);
        return result.IsSuccess ? NoContent() : result.Error!.ToProblem(HttpContext);
    }
}
