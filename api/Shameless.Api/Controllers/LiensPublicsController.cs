using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shameless.Api.Auth;
using Shameless.Api.Extensions;
using Shameless.Application.DTOs.Match;
using Shameless.Application.Services;

namespace Shameless.Api.Controllers;

/// <param name="Lien">Le secret à mettre dans l'URL ; null sans lien.</param>
/// <param name="Privee">Un visiteur sans compte ne la voit pas, même sur un site public.</param>
public sealed record LienPublicResponse(string? Lien, bool Privee);

/// <summary>Les liens publics des games et des Séries : créés et retirés par un Administrateur, ouverts à tous.</summary>
[ApiController]
[Route("partage")]
[Authorize(Policy = Policies.Admin)]
public sealed class LiensPublicsController(LiensPublicsService liens, CustomGameService games, ReplaysService replays) : ControllerBase
{
    /// <summary>Le lien public de la game, null si elle est privée.</summary>
    [HttpGet("/games/{id:int}/lien-public")]
    [ProducesResponseType<LienPublicResponse>(StatusCodes.Status200OK)]
    public async Task<LienPublicResponse> LienGame(int id)
    {
        var (lien, privee) = await liens.DeLaGameAsync(id);
        return new(lien, privee);
    }

    /// <summary>Rend la game publique : qui a son lien la voit, sans compte.</summary>
    [HttpPut("/games/{id:int}/lien-public")]
    [ProducesResponseType<LienPublicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LienPublicResponse>> RendreGamePublique(int id) => Reponse(await liens.PublierGameAsync(id, true));

    /// <summary>Rend la game privée : il faut un compte pour la voir, et son lien ne vaut plus rien.</summary>
    [HttpDelete("/games/{id:int}/lien-public")]
    [ProducesResponseType<LienPublicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LienPublicResponse>> RendreGamePrivee(int id) => Reponse(await liens.PublierGameAsync(id, false));

    /// <summary>Le lien public de la Série, null si elle est privée.</summary>
    [HttpGet("/series/{id:int}/lien-public")]
    [ProducesResponseType<LienPublicResponse>(StatusCodes.Status200OK)]
    public async Task<LienPublicResponse> LienSerie(int id)
    {
        var (lien, privee) = await liens.DeLaSerieAsync(id);
        return new(lien, privee);
    }

    /// <summary>Rend la Série publique : qui a son lien la voit, sans compte.</summary>
    [HttpPut("/series/{id:int}/lien-public")]
    [ProducesResponseType<LienPublicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LienPublicResponse>> RendreSeriePublique(int id) => Reponse(await liens.PublierSerieAsync(id, true));

    /// <summary>Rend la Série et ses games privées : il faut un compte pour les voir, et son lien ne vaut plus rien.</summary>
    [HttpDelete("/series/{id:int}/lien-public")]
    [ProducesResponseType<LienPublicResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<LienPublicResponse>> RendreSeriePrivee(int id) => Reponse(await liens.PublierSerieAsync(id, false));

    /// <summary>La page d'une game, par son lien public ou celui de sa Série.</summary>
    [HttpGet("games/{lien}")]
    [AllowAnonymous]
    [ProducesResponseType<GameRecapResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<GameRecapResponse>> Game(string lien) =>
        await liens.GameAsync(lien) is { } id && await games.GetRecapAsync(id) is { } recap ? recap : LienInconnu();

    /// <summary>Le replay d'une game, par le même lien.</summary>
    [HttpGet("games/{lien}/replay")]
    [AllowAnonymous]
    [ProducesResponseType<ReplayDeGameResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ReplayDeGameResponse>> Replay(string lien)
    {
        if (await liens.GameAsync(lien) is not { } id) return LienInconnu();
        return await replays.GetAsync(id) is { } replay
            ? replay
            : Problem(statusCode: StatusCodes.Status404NotFound, detail: "Cette game n'a pas de replay.");
    }

    /// <summary>Une Série par son lien public : son score et le lien de chacune de ses games terminées.</summary>
    [HttpGet("series/{lien}")]
    [AllowAnonymous]
    [ProducesResponseType<SeriePublique>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<SeriePublique>> Serie(string lien) =>
        await liens.SerieAsync(lien) is { } serie ? serie : LienInconnu();

    private ActionResult<LienPublicResponse> Reponse(CommandResult<string?> result) =>
        result.IsOk ? new LienPublicResponse(result.Value, Privee: result.Value is null) : this.Refusal(result);

    private ObjectResult LienInconnu() =>
        Problem(statusCode: StatusCodes.Status404NotFound, detail: "Ce lien ne mène à rien : il a été retiré.");
}
