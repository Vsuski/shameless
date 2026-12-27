using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shameless.Api.Auth;
using Shameless.Api.Extensions;
using Shameless.Application.DTOs.Match;
using Shameless.Application.Interfaces;
using Shameless.Application.Services;

namespace Shameless.Api.Controllers;

/// <summary>
/// Les games de test de l'Administration : une custom contre des bots, jouée avec le Companion de l'Administrateur,
/// pour voir ce qu'il récupère. Elles ne comptent nulle part.
/// </summary>
[ApiController]
[Route("tests")]
[Authorize(Policy = Policies.Admin)]
public sealed class GamesDeTestController(GamesDeTestService tests, IUserRepository users) : ControllerBase
{
    /// <summary>Les games de test, la plus récente d'abord.</summary>
    [HttpGet]
    [ProducesResponseType<List<GameDeTestResume>>(StatusCodes.Status200OK)]
    public Task<List<GameDeTestResume>> Lister() => tests.ListerAsync();

    /// <summary>
    /// Lance une game de test sur le Companion du Joueur relié au Discord de l'Administrateur ; celle qui attendait
    /// encore est abandonnée. Sans Joueur relié : 409.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<EtatDeGameDeTest>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<EtatDeGameDeTest>> Lancer()
    {
        if (await users.GetByDiscordIdAsync(long.Parse(User.DiscordId())) is not { PlayerId: { } playerId })
            return Problem(statusCode: StatusCodes.Status409Conflict,
                detail: "Ton Discord n'est relié à aucun Joueur : connecte le Companion une fois avec ton compte LoL ouvert.");
        var test = await tests.LancerAsync(playerId);
        return (await tests.EtatAsync(test.Id)).Value!;
    }

    /// <summary>Où en est la game de test : Companion connecté avec son code, Rapport reçu.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<EtatDeGameDeTest>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<EtatDeGameDeTest>> Etat(int id)
    {
        var result = await tests.EtatAsync(id);
        return result.IsOk ? result.Value! : this.Refusal(result);
    }

    /// <summary>Abandonne la game de test qui attend son Rapport. Plus en attente : 409.</summary>
    [HttpPost("{id:int}/abandon")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Abandonner(int id)
    {
        var result = await tests.AbandonnerAsync(id);
        return result.IsOk ? NoContent() : this.Refusal(result);
    }

    /// <summary>La page de la game de test, la même que celle d'une game, sous un id négatif. Sans Rapport : 404.</summary>
    [HttpGet("{id:int}/recap")]
    [ProducesResponseType<GameRecapResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<GameRecapResponse>> Recap(int id) =>
        await tests.GetRecapAsync(id) is { } recap
            ? recap
            : Problem(statusCode: StatusCodes.Status404NotFound, detail: "Cette game de test n'a pas encore de Rapport.");

    /// <summary>Le replay de la game de test. Sans replay : 404.</summary>
    [HttpGet("{id:int}/replay")]
    [ProducesResponseType<ReplayDeGameResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ReplayDeGameResponse>> Replay(int id) =>
        await tests.GetReplayAsync(id) is { } replay
            ? replay
            : Problem(statusCode: StatusCodes.Status404NotFound, detail: "Cette game de test n'a pas de replay.");

    /// <summary>Rend la game de test publique : qui a son lien la voit, sans compte. Sans Rapport : 409.</summary>
    [HttpPut("{id:int}/lien-public")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public Task<IActionResult> RendrePublique(int id) => PublierAsync(id, true);

    /// <summary>Rend la game de test privée : son lien ne vaut plus rien.</summary>
    [HttpDelete("{id:int}/lien-public")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<IActionResult> RendrePrivee(int id) => PublierAsync(id, false);

    private async Task<IActionResult> PublierAsync(int id, bool publique)
    {
        var result = await tests.PublierAsync(id, publique);
        return result.IsOk ? NoContent() : this.Refusal(result);
    }

    /// <summary>La page d'une game de test publique, ouverte à tous par son lien, même sur un site privé.</summary>
    [HttpGet("publiques/{lien}/recap")]
    [AllowAnonymous]
    [ProducesResponseType<GameRecapResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<GameRecapResponse>> RecapPublic(string lien) =>
        await tests.IdDuLienPublicAsync(lien) is { } id ? await Recap(id) : LienInconnu();

    /// <summary>Le replay d'une game de test publique, par son lien.</summary>
    [HttpGet("publiques/{lien}/replay")]
    [AllowAnonymous]
    [ProducesResponseType<ReplayDeGameResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ReplayDeGameResponse>> ReplayPublic(string lien) =>
        await tests.IdDuLienPublicAsync(lien) is { } id ? await Replay(id) : LienInconnu();

    private ObjectResult LienInconnu() =>
        Problem(statusCode: StatusCodes.Status404NotFound, detail: "Ce lien ne mène à aucune game : elle n'est plus publique.");
}
