using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Shameless.Application.Clips;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;

namespace Shameless.Api.Auth;

public static class Policies
{
    public const string Admin = "Admin";
    public const string Superadmin = "Superadmin";

    /// <summary>Une lecture ouverte aux visiteurs quand le site est public (ADR 0027). Jamais sur un secret ni une commande.</summary>
    public const string Lecture = "Lecture";
}

/// <summary>Admin = Administrateur ou Superadministrateur en base, relu à chaque requête (ADR 0017).</summary>
/// <param name="SuperadminSeulement">Un simple Administrateur ne suffit pas.</param>
public sealed record AdminRequirement(bool SuperadminSeulement = false) : IAuthorizationRequirement;

public sealed class AdminHandler(IUserRepository users) : AuthorizationHandler<AdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        if (context.User.DiscordIdOrNull() is not { } discordId) return;

        var user = await users.GetByDiscordIdAsync(discordId);
        if (user?.Role == UserRole.Superadministrateur || (user?.Role == UserRole.Administrateur && !requirement.SuperadminSeulement))
            context.Succeed(requirement);
    }
}

public sealed record LectureRequirement : IAuthorizationRequirement;

/// <summary>
/// Un visiteur lit un site public, sauf ce qui touche une game ou une Série privée : toute route de lecture « games/{id} »,
/// « series/{id} » ou « clips/{id} » est vérifiée ici, les listes le sont dans leur service.
/// </summary>
public sealed class LectureHandler(
    IOptions<InstanceOptions> instance, ICustomGameRepository games, IBestOfSeriesRepository series, IClipRepository clips)
    : AuthorizationHandler<LectureRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, LectureRequirement requirement)
    {
        if (!context.User.EstVisiteur() || (instance.Value.SitePublic && !await EstPriveAsync(context.Resource as HttpContext)))
            context.Succeed(requirement);
    }

    private async Task<bool> EstPriveAsync(HttpContext? http)
    {
        if ((http?.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText is not { } route) return false;
        if (!int.TryParse((http.GetRouteValue("gameId") ?? http.GetRouteValue("id"))?.ToString(), out var id)) return false;
        return route.Split('/')[0] switch
        {
            "games" => await games.EstPriveeAsync(id),
            "series" => await series.GetByIdAsync(id) is { Privee: true },
            "clips" => await clips.DUneGamePriveeAsync(id),
            _ => false,
        };
    }
}
