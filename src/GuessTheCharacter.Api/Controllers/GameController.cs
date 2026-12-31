using GuessTheCharacter.Api.Security;
using GuessTheCharacter.Application.Contracts;
using GuessTheCharacter.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GuessTheCharacter.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/game")]
public sealed class GameController : ControllerBase
{
    private readonly GameService _gameService;

    public GameController(GameService gameService)
    {
        _gameService = gameService;
    }

    [HttpGet("characters")]
    public async Task<ActionResult<IReadOnlyList<CharacterSummaryDto>>> GetCharacters(
        CancellationToken cancellationToken)
    {
        Response.Headers["Cache-Control"] = "private, max-age=300";
        IReadOnlyList<CharacterSummaryDto> roster = await _gameService.GetRosterAsync(cancellationToken);
        return Ok(roster);
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<CategorySummaryDto>>> GetCategories(
        CancellationToken cancellationToken)
    {
        Response.Headers["Cache-Control"] = "private, max-age=300";
        IReadOnlyList<CategorySummaryDto> categories = await _gameService.GetCategoriesAsync(cancellationToken);
        return Ok(categories);
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<IReadOnlyList<GameSessionDto>>> GetActiveSessions(
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        IReadOnlyList<GameSessionDto> sessions = await _gameService.GetActiveSessionsAsync(userId, cancellationToken);
        return Ok(sessions);
    }

    [HttpPost("sessions")]
    public async Task<ActionResult<GameSessionDto>> StartSession(
        [FromBody] StartSessionBody? body,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        StartSessionCommand? command = body?.Categories is null
            ? null
            : new StartSessionCommand(body.Categories);
        GameSessionDto session = await _gameService.StartSessionAsync(userId, command, cancellationToken);
        return CreatedAtAction(nameof(GetSession), new { sessionId = session.SessionId }, session);
    }

    [HttpGet("sessions/{sessionId}")]
    public async Task<ActionResult<GameSessionDto>> GetSession(
        string sessionId,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        GameSessionDto session = await _gameService.GetSessionAsync(userId, sessionId, cancellationToken);
        return Ok(session);
    }

    [HttpPost("sessions/{sessionId}/questions")]
    public async Task<ActionResult<AskQuestionResultDto>> AskQuestion(
        string sessionId,
        [FromBody] AskQuestionBody body,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        AskQuestionResultDto result = await _gameService.AskQuestionAsync(
            userId,
            sessionId,
            new AskQuestionCommand(body.Question, body.Language),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("sessions/{sessionId}/guesses")]
    public async Task<ActionResult<SubmitGuessResultDto>> SubmitGuess(
        string sessionId,
        [FromBody] SubmitGuessBody body,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        SubmitGuessResultDto result = await _gameService.SubmitGuessAsync(
            userId,
            sessionId,
            new SubmitGuessCommand(body.CharacterName, body.CharacterId),
            cancellationToken);
        return Ok(result);
    }

    [HttpPost("sessions/{sessionId}/skip-guess")]
    public async Task<ActionResult<SkipGuessResultDto>> SkipGuess(
        string sessionId,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        SkipGuessResultDto result = await _gameService.SkipGuessAsync(userId, sessionId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("sessions/{sessionId}/give-up")]
    public async Task<ActionResult<GiveUpResultDto>> GiveUp(
        string sessionId,
        CancellationToken cancellationToken)
    {
        string userId = User.GetRequiredUserId();
        GiveUpResultDto result = await _gameService.GiveUpAsync(userId, sessionId, cancellationToken);
        return Ok(result);
    }

    public sealed record StartSessionBody(IReadOnlyList<string>? Categories);
    public sealed record AskQuestionBody(string Question, string? Language = null);
    public sealed record SubmitGuessBody(string CharacterName, string? CharacterId = null);
}
