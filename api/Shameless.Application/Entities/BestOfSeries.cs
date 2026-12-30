using Shameless.Application.Picker;

namespace Shameless.Application.Entities;

/// <summary>
/// Une Série : une suite de games entre l'Équipe A et l'Équipe B, au format BO1, BO2, BO3 ou BO5.
/// Ses joueurs (<see cref="Players"/>) sont la composition courante des deux Équipes, celle de la
/// prochaine game ; la composition de chaque game jouée reste dans ses participants.
/// </summary>
public class BestOfSeries
{
    public static readonly IReadOnlyList<int> Formats = [1, 2, 3, 5];

    public int Id { get; set; }
    public DateTime PlayedAt { get; set; }
    public int Format { get; set; } // 1, 2, 3, 5

    public int TeamAWins { get; set; } = 0;
    public int TeamBWins { get; set; } = 0;

    /// <summary>Simple étiquette : la Série se joue en Fearless. En Blind pick, seulement des rôles figés (ADR 0032).</summary>
    public bool Fearless { get; set; }

    /// <summary>Tournament : une Draft de champions avant chaque game ; Blind pick : aucune, les champions se choisissent dans le client (ADR 0032).</summary>
    public ModeDeDraft ModeDeDraft { get; set; }

    public SeriesOutcome Outcome { get; set; } = SeriesOutcome.EnCours;

    /// <summary>L'Équipe gagnante ("A" | "B") quand la Série est gagnée, sinon null.</summary>
    public string? WinningTeam { get; set; }

    public int? SoireeId { get; set; }
    public Soiree? Soiree { get; set; }

    /// <summary>
    /// Jeton de concurrence : chaque commande sur la Série l'incrémente (<see cref="Touch"/>) ; son
    /// enregistrement est refusé si une commande simultanée l'a incrémenté entre-temps.
    /// </summary>
    public int Version { get; set; }

    public ICollection<CustomGame> Games { get; set; } = new List<CustomGame>();
    public ICollection<SeriesPlayer> Players { get; set; } = new List<SeriesPlayer>();

    /// <summary>Les liens d'accès (ADR 0010) : un Lien capitaine par Équipe et le Lien spectateur.</summary>
    public ICollection<LienAcces> Liens { get; set; } = new List<LienAcces>();

    /// <summary>
    /// Le code Companion : un secret long, distinct des liens d'accès, qui ne permet que de téléverser
    /// des rapports pour cette Série, et seulement tant qu'elle est en cours.
    /// </summary>
    public string CodeCompanion { get; set; } = SecretAleatoire.Nouveau();

    /// <summary>Le secret du lien public : qui l'a voit la Série et ses games terminées, même sans compte et sur un site privé. Null : pas de lien.</summary>
    public string? LienPublic { get; set; }

    /// <summary>
    /// Le Side de l'Équipe A pour la prochaine game, choisi avant sa Draft de champions (ADR 0030) ; null tant que personne
    /// n'a choisi. Repris par la game à sa création, puis remis à null pour la suivante.
    /// </summary>
    public string? SideEquipeAProchaineGame { get; set; }

    /// <summary>Vrai : un visiteur sans compte ne la voit pas, ni ses games, même sur un site public.</summary>
    public bool Privee { get; set; }

    /// <summary>Remplace le code Companion : l'ancien est refusé.</summary>
    public void RenouvelerCodeCompanion() => CodeCompanion = SecretAleatoire.Nouveau();

    public LienAcces LienCapitaine(string equipe) =>
        Liens.Single(l => l.Portee == PorteeLien.Capitaine && l.Equipe == equipe);

    /// <summary>Les deux Capitaines ont ouvert leur Lien capitaine : la draft peut être lancée (ADR 0017).</summary>
    public bool CapitainesOntRejoint =>
        Liens.Where(l => l.Portee == PorteeLien.Capitaine).All(l => l.RejointLe != null);

    /// <summary>Les deux Capitaines sont prêts : la Game est créée et la Draft de champions démarre.</summary>
    public bool CapitainesSontPrets =>
        Liens.Where(l => l.Portee == PorteeLien.Capitaine).All(l => l.EstPret);

    /// <summary>Remet les deux Capitaines « pas prêts » : la game est terminée, la suivante les attend de nouveau.</summary>
    public void RemettrePasPrets()
    {
        foreach (var lien in Liens.Where(l => l.Portee == PorteeLien.Capitaine))
            lien.PretLe = null;
    }

    public LienAcces LienSpectateur => Liens.Single(l => l.Portee == PorteeLien.Spectateur);

    /// <summary>L'accès que donne ce lien de la Série (ADR 0017 : le Lien spectateur vaut dès la création).</summary>
    public AccesParLien AccesPar(LienAcces lien) => new(Id, lien.Portee, lien.Equipe);

    public bool IsEnCours => Outcome == SeriesOutcome.EnCours;

    /// <summary>Victoires nécessaires pour gagner : 1, 2, 2, 3 pour BO1, BO2, BO3, BO5.</summary>
    public int WinsNeeded => Format / 2 + 1;

    public static bool IsValidFormat(int format) => Formats.Contains(format);

    /// <summary>Marque la Série comme modifiée par la commande en cours (voir <see cref="Version"/>).</summary>
    public void Touch() => Version++;

    /// <summary>
    /// Recompte le score à partir des games terminées et en déduit l'issue : gagnée quand une
    /// Équipe atteint le nombre de victoires du format, nulle pour un BO2 à 1-1.
    /// </summary>
    public void ApplyResults(IEnumerable<CustomGame> games)
    {
        var completed = games.Where(g => g.Status == GameStatuses.Completed).ToList();
        TeamAWins = completed.Count(g => g.WinningTeam == Equipes.A);
        TeamBWins = completed.Count(g => g.WinningTeam == Equipes.B);

        if (TeamAWins >= WinsNeeded || TeamBWins >= WinsNeeded)
        {
            Outcome = SeriesOutcome.Gagnee;
            WinningTeam = TeamAWins >= WinsNeeded ? Equipes.A : Equipes.B;
        }
        else if (Format == 2 && TeamAWins == 1 && TeamBWins == 1)
        {
            Outcome = SeriesOutcome.Nulle;
        }
    }

    /// <summary>
    /// Recompte score et issue après la correction ou la suppression d'une game terminée : la Série
    /// peut redevenir en cours (ou changer de vainqueur). Une Série interrompue le reste (ADR 0009) :
    /// seul son score suit les games terminées.
    /// </summary>
    public void RecalculerLesResultats(IEnumerable<CustomGame> games)
    {
        var interrompue = Outcome == SeriesOutcome.Interrompue;
        Outcome = SeriesOutcome.EnCours;
        WinningTeam = null;
        ApplyResults(games);
        if (interrompue)
        {
            Outcome = SeriesOutcome.Interrompue;
            WinningTeam = null;
        }
    }

    /// <summary>
    /// Les joueurs d'une Équipe, dans l'ordre de sa composition (leur Id) : la base ne garantit aucun ordre sans tri.
    /// </summary>
    public IEnumerable<SeriesPlayer> PlayersOf(string equipe) => Players.Where(p => p.Equipe == equipe).OrderBy(p => p.Id);

    /// <summary>
    /// Remplace un joueur de la composition courante. Le remplaçant ne reprend pas le rôle de capitaine :
    /// l'organisateur en désigne un nouveau. Un capitaine remplacé perd son accès : le Lien capitaine de
    /// son Équipe est renouvelé. Demande les liens chargés.
    /// </summary>
    public void Remplacer(SeriesPlayer remplace, Player remplacant)
    {
        if (remplace.Capitaine)
            LienCapitaine(remplace.Equipe).Renouveler();

        remplace.Player = remplacant;
        remplace.PlayerId = remplacant.Id;
        remplace.Capitaine = false;
    }

    /// <summary>Fait du joueur le Capitaine de son Équipe, à la place du précédent.</summary>
    public void DesignerCapitaine(SeriesPlayer capitaine)
    {
        if (!capitaine.Capitaine)
        {
            LienCapitaine(capitaine.Equipe).RejointLe = null;
            LienCapitaine(capitaine.Equipe).PretLe = null;
        }
        foreach (var player in PlayersOf(capitaine.Equipe))
            player.Capitaine = player == capitaine;
    }

    /// <summary>
    /// La game en attente est lancée : sa Draft de champions est ouverte, ou, en Blind pick, la partie a démarré. Plus
    /// personne ne change son « prêt ».
    /// </summary>
    public bool GameLancee => GameEnAttente is { } game && (game.DraftChampions != null || ModeDeDraft == ModeDeDraft.BlindPick);

    /// <summary>La game créée qui attend son résultat (sa draft a démarré au moins une fois), null entre deux games.</summary>
    public CustomGame? GameEnAttente => Games.LastOrDefault(g => g.Status == GameStatuses.Pending);

    /// <summary>Le Side de l'Équipe A pour la game à venir : celui de la game en attente, sinon celui choisi, sinon null.</summary>
    public string? SideEquipeA => GameEnAttente?.TeamASide ?? SideEquipeAProchaineGame;

    /// <summary>
    /// L'Équipe qui choisit le Side de la prochaine game : la perdante de la game précédente ; null pour la première, où
    /// l'organisateur choisit. L'organisateur peut toujours choisir à sa place.
    /// </summary>
    public string? EquipeQuiChoisitLeSide =>
        Games.Where(g => g.Status == GameStatuses.Completed).DansLOrdre().LastOrDefault()?.WinningTeam is { } gagnante
            ? Equipes.Other(gagnante)
            : null;

    /// <summary>Entre deux games d'une Série en cours : le Side de la prochaine se choisit.</summary>
    public bool SideModifiable => IsEnCours && GameEnAttente == null;

    /// <summary>
    /// Les rôles de l'Équipe se modifient entre deux games ; en Fearless, ils sont figés après la game 1, sauf s'ils sont
    /// incomplets (sans quoi son Capitaine ne pourrait plus être prêt).
    /// </summary>
    public bool RolesModifiables(string equipe) => SideModifiable
        && (!Fearless || !Games.Any(g => g.Status == GameStatuses.Completed) || !RolesComplets(equipe));

    /// <summary>Les cinq joueurs de l'Équipe ont chacun un rôle, tous différents.</summary>
    public bool RolesComplets(string equipe) =>
        PlayersOf(equipe).Select(p => p.Role).OfType<Role>().Distinct().Count() == Equipes.PlayersPerTeam;

    /// <summary>
    /// Pourquoi le Capitaine de l'Équipe ne peut pas encore être prêt : side de la prochaine game ou rôles ; null s'il le peut,
    /// et toujours après un Reset (la game en attente a déjà son side et ses rôles).
    /// </summary>
    public string? RefusDuPret(string equipe) =>
        GameEnAttente != null ? null
        : SideEquipeA == null
            ? EquipeQuiChoisitLeSide is { } choix
                ? $"Le side de la prochaine game n'est pas encore choisi : c'est à l'Équipe {choix}, qui a perdu la game précédente, de le choisir."
                : "Le side de la première game n'est pas encore choisi : l'organisateur le choisit à la création de la Série, ou depuis sa page."
            : !RolesComplets(equipe)
                ? $"L'Équipe {equipe} n'a pas encore ses cinq rôles (Top, Jungle, Mid, Adc, Support), chacun à un joueur."
                : null;

    /// <summary>Le rôle déclaré du joueur dans la composition courante (Autorole, rôle principal ou choisi), null sans rôle.</summary>
    public Role? RoleOf(int playerId) => Players.FirstOrDefault(p => p.PlayerId == playerId)?.Role;

    /// <summary>Le Capitaine de l'Équipe, ou null tant qu'aucun n'est désigné.</summary>
    public int? CapitaineOf(string equipe) => PlayersOf(equipe).SingleOrDefault(p => p.Capitaine)?.PlayerId;
}

/// <summary>Le mode de draft d'une Série (ADR 0032).</summary>
public enum ModeDeDraft
{
    Tournament,
    BlindPick
}

/// <summary>L'issue d'une Série.</summary>
public enum SeriesOutcome
{
    EnCours,
    Gagnee,
    Nulle,
    Interrompue
}
