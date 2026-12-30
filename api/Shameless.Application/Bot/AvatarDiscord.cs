namespace Shameless.Application.Bot;

/// <summary>
/// La photo Discord d'un votant ou d'un pronostiqueur, donnée par le bot. Le site l'affiche telle quelle : seules les
/// images du CDN de Discord sont gardées, pour qu'une URL quelconque ne finisse pas dans un &lt;img&gt; du site.
/// </summary>
public static class AvatarDiscord
{
    public const int LongueurMax = 500;
    private const string Cdn = "https://cdn.discordapp.com/";

    /// <summary>L'URL si elle vient du CDN de Discord et tient en <see cref="LongueurMax"/> caractères ; null sinon.</summary>
    public static string? Valide(string? url) =>
        url is { Length: <= LongueurMax } && url.StartsWith(Cdn, StringComparison.Ordinal) ? url : null;
}
