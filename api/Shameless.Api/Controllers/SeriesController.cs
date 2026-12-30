using Microsoft.AspNetCore.Authorization;
using Shameless.Api.Auth;
using Shameless.Api.Contracts.Matches;
using Shameless.Api.Extensions;
using Shameless.Api.Models.Requests.Series;
using Shameless.Api.Models.Responses.Series;
using Shameless.Application.DTOs.Match;
using Shameless.Application.Entities;
using Shameless.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace Shameless.Api.Controllers;

[ApiController]
[Route("series")]
public sealed class SeriesController : ControllerBase
{
    private readonly SeriesService _seriesService;

    public SeriesController(SeriesService seriesService)
    {
        _seriesService = seriesService;
    }

    /// <summary>Crée une Série dans la Soirée ouverte.</summary>
    [HttpPost]
    [ProducesResponseType<CreateSeriesResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<CreateSeriesResponse>> Create([FromBody] CreateSeriesRequest request)
    {
        var result = await _seriesService.CreateAsync(
            request.TeamA, request.TeamB, request.Format, request.Fearless, request.ModeDeDraft);
        if (!result.IsOk) return this.Refusal(result);

        var id = result.Value!.Id;
        return Created($"/series/{id}", new CreateSeriesResponse(id));
    }

    /// <summary>
    /// Remplace un joueur d'une Équipe entre deux games d'une Série en cours. La composition
    /// courante change pour la prochaine game ; les games jouées et le score restent inchangés.
    /// </summary>
    [HttpPost("{id:int}/replacements")]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SeriesResponse>> ReplacePlayer(int id, [FromBody] ReplacePlayerRequest request)
    {
        var result = await _seriesService.ReplacePlayerAsync(id, request.ReplacedPlayerId, request.ReplacementPlayerId);
        if (!result.IsOk) return this.Refusal(result);

        return result.Value!;
    }

    /// <summary>
    /// Ajoute une game déjà jouée, sans Draft de champions, avec son Équipe gagnante ("A" | "B"). Refusé (409) si
    /// une game de la Série est déjà ouverte : son résultat se saisit par PUT /games/{id}/result.
    /// </summary>
    [HttpPost("{id:int}/games-jouees")]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SeriesResponse>> AjouterGameJouee(int id, [FromBody] SetGameResultRequest request)
    {
        var result = await _seriesService.AjouterGameJoueeAsync(id, request.Winner);
        if (!result.IsOk) return this.Refusal(result);

        return (await _seriesService.GetAsync(id))!;
    }

    /// <summary>
    /// Désigne le Capitaine d'une Équipe ("A" | "B") d'une Série en cours : à la main, au hasard ou le
    /// plus gros cost de l'Équipe. Remplace le capitaine précédent de cette Équipe.
    /// </summary>
    [HttpPut("{id:int}/capitaines/{equipe}")]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SeriesResponse>> DesignerCapitaine(
        int id, string equipe, [FromBody] DesignerCapitaineRequest request)
    {
        var result = await _seriesService.DesignerCapitaineAsync(id, equipe, request.Designation, request.PlayerId);
        if (!result.IsOk) return this.Refusal(result);

        return result.Value!;
    }

    /// <summary>
    /// Choisit le Side de l'Équipe A pour la prochaine game (ADR 0030) : "blue", "red" ou "pile-ou-face" (le serveur tire et
    /// enregistre). Pour la première game comme à la place du perdant. Draft démarrée ou Série terminée : 409.
    /// </summary>
    [HttpPut("{id:int}/side")]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SeriesResponse>> ChoisirSide(int id, [FromBody] ChoisirSideRequest request)
    {
        var result = await _seriesService.ChoisirSideAsync(id, request.Side);
        if (!result.IsOk) return this.Refusal(result);

        return result.Value!;
    }

    /// <summary>
    /// Change le rôle déclaré d'un joueur de la composition courante (ADR 0030). Draft démarrée, Fearless après la game 1
    /// ou Série terminée : 409.
    /// </summary>
    [HttpPut("{id:int}/roles/{playerId:int}")]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SeriesResponse>> ChoisirRole(int id, int playerId, [FromBody] ChoisirRoleRequest request)
    {
        var result = await _seriesService.ChoisirRoleAsync(id, playerId, request.Role);
        if (!result.IsOk) return this.Refusal(result);

        return result.Value!;
    }

    /// <summary>
    /// Lance la Revanche d'une Série terminée : une nouvelle Série dans la même Soirée, encore
    /// ouverte, entre les mêmes Équipes dans leur dernière composition.
    /// </summary>
    [HttpPost("{id:int}/rematch")]
    [ProducesResponseType<CreateSeriesResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<CreateSeriesResponse>> Rematch(int id, [FromBody] RematchRequest request)
    {
        var result = await _seriesService.CreateRevancheAsync(id, request.Format, request.Fearless, request.ModeDeDraft);
        if (!result.IsOk) return this.Refusal(result);

        var revancheId = result.Value!.Id;
        return Created($"/series/{revancheId}", new CreateSeriesResponse(revancheId));
    }

    [HttpGet("active")]
    [Authorize(Policy = Policies.Lecture)]
    [ProducesResponseType<ActiveSeriesResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ActiveSeriesResponse>> GetActiveSeries() =>
        new ActiveSeriesResponse(await _seriesService.GetEnCoursAsync(User.EstVisiteur()));

    [HttpGet("{id:int}")]
    [Authorize(Policy = Policies.Lecture)]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeriesResponse>> GetSeriesStatus(int id)
    {
        var series = await _seriesService.GetAsync(id, User.EstVisiteur());
        if (series == null) return NotFound();
        return series;
    }

    /// <summary>Change l'ordre des games terminées d'une Série (Administrateur) : la première devient la « Game 1 ».</summary>
    [HttpPut("{id:int}/ordre")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType<SeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<SeriesResponse>> Ordonner(int id, [FromBody] OrdreDesGamesRequest request)
    {
        var result = await _seriesService.OrdonnerAsync(id, request.Games);
        return result.IsOk ? result.Value! : this.Refusal(result);
    }

    /// <summary>
    /// Arrête une Série en cours : annulée (effacée) si aucune game n'est terminée, sinon interrompue
    /// sans vainqueur, ses games terminées conservées.
    /// </summary>
    [HttpPost("{id:int}/stop")]
    [ProducesResponseType<StopSeriesResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<StopSeriesResponse>> Stop(int id)
    {
        var result = await _seriesService.StopAsync(id);
        if (!result.IsOk) return this.Refusal(result);

        return new StopSeriesResponse(id, result.Value);
    }
}
