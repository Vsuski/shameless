using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Shameless.Application.Interfaces;
using Shameless.Application.Joueurs;

namespace Shameless.Infrastructure.Integrations.Opgg;

/// <summary>
/// Lit les peaks sur le serveur MCP public d'OP.GG (JSON-RPC, sans clé). La réponse n'est pas du JSON mais un texte
/// « Classe(valeur, …) » dont l'en-tête donne l'ordre des champs : on le vérifie avant de lire (ADR 0036).
/// </summary>
public sealed partial class PeaksOpggService(HttpClient http, ILogger<PeaksOpggService> logger) : IPeaksOpgg
{
    public static readonly Uri Adresse = new("https://mcp-api.op.gg/mcp");

    /// <summary>La même région que l'API Riot de l'Instance (euw1).</summary>
    private const string Region = "EUW";

    /// <summary>
    /// Les numéros de saison d'OP.GG. Ligne à ajouter à chaque nouvelle saison : un numéro absent est ignoré, jamais deviné.
    /// 29 ne couvre que la fin de 2024 ; OP.GG n'a pas de peak avant.
    /// </summary>
    private static readonly Dictionary<int, string> Saisons = new() { [29] = "S24", [31] = "S25", [33] = "S26" };

    private static readonly string[] Champs =
    [
        "data.summoner.current_season_high_tiers.season_id",
        "data.summoner.current_season_high_tiers.rank_entries[].game_type",
        "data.summoner.current_season_high_tiers.rank_entries[].high_rank_info.{tier,division,lp}",
        "data.summoner.previous_season_tiers[].season_id",
        "data.summoner.previous_season_tiers[].rank_entries[].game_type",
        "data.summoner.previous_season_tiers[].rank_entries[].high_rank_info.{tier,division,lp}"
    ];

    public async Task<IReadOnlyList<PeakDeSaison>?> GetPeaksSoloQAsync(string riotId)
    {
        if (riotId.Split('#') is not [var nom, var tag]) return null;

        using var requete = new HttpRequestMessage(HttpMethod.Post, Adresse)
        {
            Content = JsonContent.Create(new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "tools/call",
                @params = new
                {
                    name = "lol_get_summoner_profile",
                    arguments = new { game_name = nom, tag_line = tag, region = Region, desired_output_fields = Champs }
                }
            })
        };
        // Le serveur MCP refuse une requête qui n'accepte pas les deux formats.
        requete.Headers.Accept.ParseAdd("application/json");
        requete.Headers.Accept.ParseAdd("text/event-stream");

        using var reponse = await http.SendAsync(requete);
        reponse.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync());

        // Les erreurs arrivent aussi en 200.
        if (json.RootElement.TryGetProperty("error", out var erreur))
        {
            var message = erreur.TryGetProperty("message", out var m) ? m.GetString() : null;
            if (message == "Summoner not found") return null;
            throw new InvalidOperationException($"OP.GG a refusé la demande : {message}");
        }
        if (!json.RootElement.TryGetProperty("result", out var resultat)
            || !resultat.TryGetProperty("content", out var contenu)
            || contenu.ValueKind != JsonValueKind.Array || contenu.GetArrayLength() == 0
            || !contenu[0].TryGetProperty("text", out var texte))
            throw new FormatException("Réponse d'OP.GG sans contenu.");

        return Lire(texte.GetString() ?? "");
    }

    private List<PeakDeSaison> Lire(string texte)
    {
        if (!texte.Contains("LolGetSummonerProfile(") || EnTeteDuRang().Matches(texte).Any(e => e.Groups[1].Value.Trim() != "tier,division,lp"))
            throw new FormatException("Le format des peaks d'OP.GG a changé.");

        var peaks = new List<PeakDeSaison>();
        foreach (Match saison in Saison().Matches(texte))
        {
            if (RangSoloQ().Match(saison.Groups[2].Value) is not { Success: true } rang) continue;

            var numero = int.Parse(saison.Groups[1].Value, CultureInfo.InvariantCulture);
            if (!Saisons.TryGetValue(numero, out var libelle))
            {
                logger.LogWarning("Unknown OP.GG season {SeasonId}, peak ignored: add it to PeaksOpggService", numero);
                continue;
            }
            if (PeakDeSaison.Lire(libelle, rang.Groups[1].Value, Nombre(rang.Groups[2].Value), Nombre(rang.Groups[3].Value)) is { } peak)
                peaks.Add(peak);
        }
        return peaks;
    }

    private static int? Nombre(string valeur) => int.TryParse(valeur, CultureInfo.InvariantCulture, out var n) ? n : null;

    [GeneratedRegex(@"^class HighRankInfo\w*:(.*)$", RegexOptions.Multiline)]
    private static partial Regex EnTeteDuRang();

    /// <summary>Une saison : son numéro, puis ses files. Le nom de la classe varie selon la réponse.</summary>
    [GeneratedRegex(@"\w+\((\d+),\[([^\]]*)\]\)")]
    private static partial Regex Saison();

    [GeneratedRegex(@"""SOLORANKED"",\w+\(""(\w+)"",(\d+|null),(\d+|null)\)")]
    private static partial Regex RangSoloQ();
}
