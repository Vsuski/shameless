using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shameless.Companion.Core;

/// <summary>
/// Les Fichiers de Rapport d'avant la v0.1.59 n'ont pas de RiotId : le site ne peut y reconnaître personne. Il est
/// retrouvé dans l'historique du client LoL, et le fichier devient importable.
/// </summary>
public sealed class AnciensRapports(IReadOnlyList<string> dossiers, IClientLol client, IJournal journal, Func<TimeSpan, CancellationToken, Task>? attendre = null)
{
    private const int Essais = 6;
    private readonly Func<TimeSpan, CancellationToken, Task> _attendre = attendre ?? Task.Delay;

    /// <summary>Complète chaque fichier à qui il manque des RiotId. L'historique répond parfois tard après le lancement du client. Ne lève rien.</summary>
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
                || rapport["joueurs"] is not JsonArray joueurs || joueurs.All(j => j?["riotId"] is not null)
                || (string?)rapport["riotMatchId"] is not { } partie)
                return true;

            var reponse = await client.LireAsync($"/lol-match-history/v1/games/{partie[(partie.LastIndexOf('_') + 1)..]}", ct);
            if (reponse.Statut != 200) return false;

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
            if (trouves == 0) return true;

            // Écrit à côté puis déplacé : une coupure ne laisse jamais un Rapport à moitié écrit.
            await File.WriteAllTextAsync(chemin + ".tmp", rapport.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web)), ct);
            File.Move(chemin + ".tmp", chemin, overwrite: true);
            journal.Ecrire($"Rapport {partie} complété : {trouves} joueurs nommés, il peut être importé sur le site.");
            return true;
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
}
