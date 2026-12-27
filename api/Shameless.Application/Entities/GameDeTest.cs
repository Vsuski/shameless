using Shameless.Application.Companion;

namespace Shameless.Application.Entities;

/// <summary>
/// Une Game de test : une custom contre des bots, lancée depuis l'Administration pour vérifier ce que le Companion
/// récupère. Elle a son propre code Companion, donné au Companion de son Joueur à la place de celui de sa Série, et
/// garde le Rapport tel que reçu. Elle ne compte nulle part : ni classement, ni stats, ni cost, ni bot.
/// </summary>
public class GameDeTest
{
    public int Id { get; set; }

    /// <summary>Le Joueur dont le Companion joue la game : celui de l'Administrateur qui l'a lancée.</summary>
    public int PlayerId { get; set; }
    public Player Player { get; set; } = null!;

    /// <summary>Le code Companion de la game, valable tant qu'elle attend son Rapport (puis pour son replay).</summary>
    public string CodeCompanion { get; set; } = SecretAleatoire.Nouveau();
    public DateTime LanceeLe { get; set; }

    /// <summary>Abandonnée sans Rapport : relancer une game de test abandonne celle qui attendait.</summary>
    public DateTime? AbandonneeLe { get; set; }

    public DateTime? RecueLe { get; set; }
    public string? RiotMatchId { get; set; }

    /// <summary>Le Rapport reçu (même JSON qu'un rapport en revue), champions déjà convertis ; null avant.</summary>
    public string? Rapport { get; set; }

    /// <summary>Le replay reçu, brut (ADR 0026) ; null sans replay.</summary>
    public string? Replay { get; set; }

    /// <summary>
    /// Le secret du lien public : qui l'a voit la game et son replay, même sans compte. Null : la game est privée. Ce
    /// n'est jamais le code Companion, qui permet d'envoyer.
    /// </summary>
    public string? LienPublic { get; set; }

    public bool EnAttente => RecueLe is null && AbandonneeLe is null;

    public RapportDeGame? RapportRecu() => Rapport is null ? null : RapportCompanion.Lire(RiotMatchId!, Rapport);

    public void Recevoir(RapportDeGame rapport, DateTime le)
    {
        RiotMatchId = rapport.RiotMatchId;
        Rapport = RapportCompanion.Serialiser(rapport);
        RecueLe = le;
    }
}
