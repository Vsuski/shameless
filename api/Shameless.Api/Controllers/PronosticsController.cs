using Microsoft.AspNetCore.Authorization;
using Shameless.Api.Auth;
using Microsoft.AspNetCore.Mvc;
using Shameless.Application.Pronostics;
using Shameless.Application.Services;

namespace Shameless.Api.Controllers;

/// <summary>Les pronostics sur une Game : ceux de la prochaine d'une Série, puis évalués dans son récap.</summary>
[ApiController]
public sealed class PronosticsController : ControllerBase
{
    private readonly PronosticsService _pronostics;

    public PronosticsController(PronosticsService pronostics) => _pronostics = pronostics;

    /// <summary>
    /// Les pronostics de la Game, chaque choix marqué juste ou faux dès que son résultat est connu
    /// (vainqueur à la fin de la Game, DOFD à la clôture des votes). Ni points ni classement.
    /// </summary>
    [HttpGet("games/{id:int}/pronostics")]
    [Authorize(Policy = Policies.Lecture)]
    [ProducesResponseType<PronosticsDeLaGame>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PronosticsDeLaGame>> GetDeLaGame(int id) =>
        await _pronostics.GetDeLaGameAsync(id) is { } pronostics
            ? pronostics
            : Problem(statusCode: StatusCodes.Status404NotFound, detail: "Cette game n'existe pas.");

    /// <summary>
    /// Les pronostics déjà déposés sur la prochaine Game de la Série : qui a parié quoi, avant même son début.
    /// </summary>
    [HttpGet("series/{id:int}/pronostics")]
    [Authorize(Policy = Policies.Lecture)]
    [ProducesResponseType<PronosticsEnCours>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PronosticsEnCours>> GetEnCours(int id) =>
        await _pronostics.GetEnCoursAsync(id) is { } pronostics
            ? pronostics
            : Problem(statusCode: StatusCodes.Status404NotFound, detail: "Cette Série n'existe pas.");
}
