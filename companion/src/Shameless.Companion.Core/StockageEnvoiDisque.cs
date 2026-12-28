using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shameless.Companion.Core;

/// <summary>
/// Le stockage de l'envoi sur disque : la file et le cache des pseudos dans <c>dossierDonnees</c>
/// (<c>file-envoi.json</c>, <c>administrateurs.json</c>), les Fichiers de Rapport dans <c>dossierRapports</c>.
/// </summary>
public sealed class StockageEnvoiDisque(string dossierDonnees, string dossierRapports) : IStockageEnvoi
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private string CheminFile => Path.Combine(dossierDonnees, "file-envoi.json");
    private string CheminPseudos => Path.Combine(dossierDonnees, "administrateurs.json");

    public string EcrireFichierRapport(string riotMatchId, string json)
    {
        var nom = NomDuFichier(riotMatchId);
        try
        {
            return EcrireDans(dossierRapports, nom, json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Windows peut interdire Documents à un exécutable non signé : le Rapport ne doit pas être perdu.
            return EcrireDans(Path.Combine(dossierDonnees, "Rapports"), nom, json);
        }
    }

    private static string NomDuFichier(string riotMatchId) =>
        $"rapport-{string.Concat(riotMatchId.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c))}.json";

    /// <summary>Ajoute le replay au Fichier de Rapport : importé à la main, il donne alors tout à la game.</summary>
    public void AjouterReplayAuFichier(string riotMatchId, JsonObject replay)
    {
        foreach (var dossier in new[] { dossierRapports, Path.Combine(dossierDonnees, "Rapports") })
        {
            var chemin = Path.Combine(dossier, NomDuFichier(riotMatchId));
            if (!File.Exists(chemin) || JsonNode.Parse(File.ReadAllText(chemin)) is not JsonObject rapport) continue;
            rapport["replay"] = replay;
            RemplacerFichier(chemin, rapport);
            return;
        }
    }

    /// <summary>Écrit à côté puis déplacé : une coupure ne laisse jamais un Rapport à moitié écrit.</summary>
    internal static void RemplacerFichier(string chemin, JsonObject rapport)
    {
        File.WriteAllText(chemin + ".tmp", rapport.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        File.Move(chemin + ".tmp", chemin, overwrite: true);
    }

    private static string EcrireDans(string dossier, string nom, string json)
    {
        Directory.CreateDirectory(dossier);
        var chemin = Path.Combine(dossier, nom);
        File.WriteAllText(chemin, json);
        return chemin;
    }

    public IReadOnlyList<RapportEnFile> LireFile() => Lire<List<RapportEnFile>>(CheminFile) ?? [];

    public void EcrireFile(IReadOnlyList<RapportEnFile> file) => Ecrire(CheminFile, file);

    public PseudosAdministrateurs? LirePseudos() => Lire<PseudosAdministrateurs>(CheminPseudos);

    public void EcrirePseudos(PseudosAdministrateurs pseudos) => Ecrire(CheminPseudos, pseudos);

    private static T? Lire<T>(string chemin)
    {
        try
        {
            return File.Exists(chemin) ? JsonSerializer.Deserialize<T>(File.ReadAllText(chemin), Options) : default;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return default;
        }
    }

    private void Ecrire<T>(string chemin, T valeur)
    {
        Directory.CreateDirectory(dossierDonnees);
        // Écriture atomique : un arrêt en plein milieu ne doit pas perdre la file.
        var temporaire = chemin + ".tmp";
        File.WriteAllText(temporaire, JsonSerializer.Serialize(valeur, Options));
        File.Move(temporaire, chemin, overwrite: true);
    }
}
