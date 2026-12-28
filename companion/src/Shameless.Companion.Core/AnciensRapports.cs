using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shameless.Companion.Core;

/// <summary>
/// Complète les Fichiers de Rapport avec l'historique du client LoL : les RiotId (absents avant la v0.1.59, le site ne
/// peut alors reconnaître personne) et le replay (absent des anciens fichiers, ou arrivé trop tard).
/// </summary>
public sealed class AnciensRapports(IReadOnlyList<string> dossiers, IClientLol client, IJournal journal, Func<TimeSpan, CancellationToken, Task>? attendre = null)
{
    private const int Essais = 6;
    private readonly Func<TimeSpan, CancellationToken, Task> _attendre = attendre ?? Task.Delay;

    /// <summary>Complète chaque fichier à qui il manque des RiotId ou le replay. L'historique répond parfois tard après le lancement du client. Ne lève rien.</summary>
    public async Task CompleterAsync(CancellationToken ct = default)
    {
        try
        {
            var aCompleter = dossiers.Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "rapport-*.json")).ToList();
            for (var essai = 1; ; essai++)
            {
                var restants = new List<string>();
                foreach (var chemin in aCompleter)
                    if (!await CompleterAsync(chemin, ct)) restants.Add(chemin);
                if (restants.Count == 0 || essai == Essais) return;
                aCompleter = restants;
                await _attendre(TimeSpan.FromSeconds(10), ct);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            if (!ct.IsCancellationRequested) journal.Ecrire($"Anciens Rapports non complétés : {e.Message}");
        }
    }

    /// <summary>Faux s'il faut réessayer : l'historique n'a pas répondu.</summary>
    private async Task<bool> CompleterAsync(string chemin, CancellationToken ct)
    {
        try
        {
            if (JsonNode.Parse(await File.ReadAllTextAsync(chemin, ct)) is not JsonObject rapport
                || rapport["joueurs"] is not JsonArray joueurs || (string?)rapport["riotMatchId"] is not { } partie)
                return true;

            var nomsManquants = joueurs.Any(j => j?["riotId"] is null);
            var replayManquant = rapport["replay"] is null;
            if (!nomsManquants && !replayManquant) return true;

            int? nommes = nomsManquants ? await NommerAsync(partie, joueurs, ct) : 0;
            var replay = replayManquant ? await EnvoiReplays.LireAsync(client, partie, ct) : null;
            if (replay is not null) rapport["replay"] = replay;
            if (nommes > 0 || replay is not null)
            {
                StockageEnvoiDisque.RemplacerFichier(chemin, rapport);
                journal.Ecrire($"Rapport {partie} complété ({nommes ?? 0} joueurs nommés, {(replay is null ? "sans" : "avec")} replay) : il peut être importé sur le site.");
            }
            return nommes is not null && (!replayManquant || replay is not null);
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            journal.Ecrire($"Rapport {Path.GetFileName(chemin)} illisible : laissé tel quel.");
            return true;
        }
    }

    /// <summary>Le nombre de joueurs nommés ; null si l'historique n'a pas répondu.</summary>
    private async Task<int?> NommerAsync(string partie, JsonArray joueurs, CancellationToken ct)
    {
        var reponse = await client.LireAsync($"/lol-match-history/v1/games/{partie[(partie.LastIndexOf('_') + 1)..]}", ct);
        if (reponse.Statut != 200) return null;

        var noms = new Dictionary<string, string>();
        foreach (var identite in JsonNode.Parse(reponse.Corps)?["participantIdentities"] as JsonArray ?? [])
            if (identite?["player"] is { } p && (string?)p["puuid"] is { } puuid
                && (string?)p["gameName"] is { Length: > 0 } nom && (string?)p["tagLine"] is { Length: > 0 } tag)
                noms[puuid] = $"{nom}#{tag}";

        var trouves = 0;
        foreach (var joueur in joueurs)
            if (joueur?["riotId"] is null && (string?)joueur?["puuid"] is { } puuid && noms.TryGetValue(puuid, out var riotId))
            {
                joueur!["riotId"] = riotId;
                trouves++;
            }
        return trouves;
    }
}
