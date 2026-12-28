using Shameless.Application.Companion;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Application.Stats;

namespace Shameless.Application.Services;

/// <summary>Un rapport traité : sa game et où en est le rapport.</summary>
public sealed record RapportTraite(CustomGame Game, StatutRapport Statut);

/// <summary>Le résultat d'un Import d'un Rapport : la game importée, ou la liste des écarts qui l'ont fait refuser.</summary>
public sealed record ImportDeRapport(CustomGame? Game, IReadOnlyList<string> Ecarts)
{
    public bool EstAccepte => Game != null;
    public static ImportDeRapport Accepte(CustomGame game) => new(game, []);
    public static ImportDeRapport Refuse(IReadOnlyList<string> ecarts) => new(null, ecarts);
}

/// <summary>
/// Les rapports de fin de game envoyés par le Companion avec le code de sa Série (ADR 0004). Un rapport
/// conforme à la composition de la game en attente, à deux joueurs près, la termine comme une saisie manuelle,
/// qui reste disponible en secours. Un rapport qui s'en écarte plus est en revue : l'organisateur l'accepte ou le
/// rejette. Un identifiant Riot n'est rattaché qu'à une game, garanti par la base : le même rapport
/// renvoyé (reprise réseau, plusieurs joueurs équipés) désigne la game déjà rattachée, ou le rapport
/// déjà en revue ou rejeté, sans rien créer.
/// </summary>
public sealed class RapportsCompanionService
{
    private readonly IBestOfSeriesRepository _series;
    private readonly ICustomGameRepository _games;
    private readonly SeriesService _seriesService;
    private readonly IPlayerRepository _players;
    private readonly IRiotService _riot;
    private readonly IChampionCatalog _champions;
    private readonly CostCalculationService _costs;
    private readonly TimeProvider _clock;

    public RapportsCompanionService(
        IBestOfSeriesRepository series,
        ICustomGameRepository games,
        SeriesService seriesService,
        IPlayerRepository players,
        IRiotService riot,
        IChampionCatalog champions,
        CostCalculationService costs,
        TimeProvider clock)
    {
        _series = series;
        _games = games;
        _seriesService = seriesService;
        _players = players;
        _riot = riot;
        _champions = champions;
        _costs = costs;
        _clock = clock;
    }

    /// <summary>
    /// Rattache un rapport à la game en attente de la Série du code : si au moins huit des dix participants
    /// de cette game (Remplacements compris) sont détectés, chacun dans son Équipe, la game est terminée
    /// avec le vainqueur du rapport et garde ses données Riot et les champions joués. Sinon le rapport
    /// est en revue et la game reste en attente. Un identifiant Riot déjà reçu désigne sa game, sans
    /// rien modifier, avant toute autre vérification. Tant qu'un rapport est en revue, un autre rapport
    /// de la game est refusé ; le même (même identifiant Riot) répond son statut, « en revue » ou « rejeté ».
    /// </summary>
    public async Task<CommandResult<RapportTraite>> RecevoirAsync(int seriesId, RapportDeGame rapport)
    {
        var invalidite = rapport.Invalidite();
        if (invalidite != null)
            return CommandResult<RapportTraite>.Invalid(invalidite);

        // La Série est lue avant de chercher l'identifiant Riot : un envoi simultané qui rattache le
        // même rapport entre les deux lectures est vu comme déjà reçu, jamais comme une game manquante.
        var series = await _series.GetWithGamesAsync(seriesId);
        var dejaRecu = await DejaRecuAsync(seriesId, rapport);
        if (dejaRecu != null)
            return dejaRecu;

        if (series != null && await EnRetardAsync(series, rapport) is { } enRetard)
            return enRetard;

        if (series is not { IsEnCours: true })
            return CommandResult<RapportTraite>.NotFound("Cette Série n'existe pas ou est terminée.");

        var game = series.Games.SingleOrDefault(g => g.Status == GameStatuses.Pending);
        if (game == null)
            return CommandResult<RapportTraite>.Conflict(
                "Aucune game de cette Série n'attend de rapport : lancez la game avant d'envoyer son rapport.");

        // Le même rapport (même identifiant Riot) a déjà été reconnu ci-dessus : celui-ci en est un autre.
        if (game.RapportEnRevue != null)
            return CommandResult<RapportTraite>.Conflict(
                "Un rapport de la game en attente est déjà en revue : l'organisateur doit l'accepter ou le rejeter.");

        var convertis = await ConvertirLesChampionsAsync(rapport);
        if (!convertis.IsOk) return convertis.As<RapportTraite>();
        var recu = convertis.Value!;
        rapport = await AvecLesPuuidsDuSiteAsync(recu);

        var ecart = rapport.EcartAvec(game);
        if (!ecart.EstTolerable)
        {
            rapport = await AvecRiotIdsDesInconnusAsync(rapport, ecart);
            game.Rapports.Add(RapportCompanion.EnRevue(rapport, Maintenant()));
            if (await _games.TrySaveChangesAsync())
                return EnRevue(game);

            // Refusé par la base : un envoi simultané a mis ce rapport, ou un autre, en revue entre-temps.
            return await DejaRecuAsync(seriesId, rapport) ?? CommandResult<RapportTraite>.Conflict(
                "Un autre rapport de cette game vient d'être mis en revue : l'organisateur doit l'accepter ou le rejeter.");
        }

        game.AppliquerRapport(rapport);
        await RetenirLesPuuidsAsync(recu);
        var terminee = Accepte(await _seriesService.TerminerAsync(game, series, rapport.EquipeGagnanteDans(game)));
        if (terminee.IsOk)
            return terminee;

        // Refusé par la base : un envoi simultané du même rapport a pu le rattacher entre-temps.
        return await DejaRecuAsync(seriesId, rapport) ?? terminee;
    }

    /// <summary>
    /// Le rapport d'une partie finie avant l'ouverture de la game en attente : le Companion n'a pas pu l'envoyer à temps et
    /// le vainqueur a été saisi à la main. Il complète sa game sans en changer le résultat, et ne touche jamais la suivante.
    /// Null si le rapport n'est pas en retard, ou si rien ne permet de le dire.
    /// </summary>
    private async Task<CommandResult<RapportTraite>?> EnRetardAsync(BestOfSeries series, RapportDeGame rapport)
    {
        if (ChampsLcu.De(rapport.Donnees)?.Long("endOfGameTimestamp") is not (> 0 and var ms)) return null;
        var fin = DateTime.UnixEpoch.AddMilliseconds(ms);
        var ouverte = series.Games.SingleOrDefault(g => g.Status == GameStatuses.Pending);
        if (ouverte != null && fin >= ouverte.PlayedAt) return null;

        // Le vainqueur se saisit une fois la partie finie, à quelques minutes près. Une game ouverte après la fin de la
        // partie n'est pas la sienne, sauf « déjà jouée », créée et terminée d'un coup.
        var possibles = series.Games
            .Where(g => g.Status == GameStatuses.Completed && g.RiotMatchId == null && g.CompletedAt is { } saisie
                && saisie.AddMinutes(5) >= fin && (g.PlayedAt <= fin || saisie - g.PlayedAt < TimeSpan.FromMinutes(1)))
            .OrderBy(g => g.CompletedAt)
            .ToList();
        // Deux games saisies à la suite : l'heure ne les distingue pas, on ne devine pas.
        var sure = possibles.Count > 0 && (possibles.Count == 1 || possibles[1].CompletedAt - possibles[0].CompletedAt > TimeSpan.FromMinutes(15));
        if (sure)
        {
            var import = await ImporterAsync(possibles[0].Id, rapport);
            if (!import.IsOk) return await DejaRecuAsync(series.Id, rapport) ?? import.As<RapportTraite>();
            if (import.Value!.Game is { } completee)
                return CommandResult<RapportTraite>.Ok(new RapportTraite(completee, StatutRapport.Accepte));
        }
        return ouverte == null ? null : CommandResult<RapportTraite>.Conflict(
            "Ce rapport est celui d'une game déjà terminée : un Administrateur peut l'importer depuis « Modifier la game ».");
    }

    /// <summary>
    /// L'Import d'un Rapport (ADR 0020) : le Fichier de Rapport d'un Administrateur sur une game
    /// terminée. Même validation que le rapport ; ses participants, ses Sides et son vainqueur doivent
    /// être ceux de la game, sinon le refus est complet et liste les écarts. L'import ne change jamais
    /// le vainqueur ni la composition : il donne à la game ses données Riot, champions et stats, puis
    /// recalcule les costs.
    /// </summary>
    public async Task<CommandResult<ImportDeRapport>> ImporterAsync(int gameId, RapportDeGame rapport)
    {
        var invalidite = rapport.Invalidite();
        if (invalidite != null)
            return CommandResult<ImportDeRapport>.Invalid(invalidite);

        var game = await _games.GetByIdWithParticipantsAsync(gameId);
        if (game == null)
            return CommandResult<ImportDeRapport>.NotFound("Cette game n'existe pas.");
        if (game.Status != GameStatuses.Completed)
            return CommandResult<ImportDeRapport>.Conflict(
                "Cette game n'est pas terminée : un rapport s'importe sur une game terminée.");

        var convertis = await ConvertirLesChampionsAsync(rapport);
        if (!convertis.IsOk) return convertis.As<ImportDeRapport>();
        var recu = convertis.Value!;
        rapport = await AvecLesPuuidsDuSiteAsync(recu);

        var ecarts = rapport.EcartsPourImport(game);
        if (ecarts.Count > 0)
            return CommandResult<ImportDeRapport>.Ok(ImportDeRapport.Refuse(ecarts));

        var autre = await _games.GetByRiotMatchIdAsync(rapport.RiotMatchId);
        if (autre != null && autre.Id != game.Id)
            return CommandResult<ImportDeRapport>.Conflict("Cette partie Riot est déjà rattachée à une autre game.");
        if (game.RiotMatchId != null && game.RiotMatchId != rapport.RiotMatchId)
            return CommandResult<ImportDeRapport>.Conflict(
                "Cette game porte déjà les données d'une autre partie Riot : elle ne les remplace pas.");

        game.AppliquerRapport(rapport);
        await RetenirLesPuuidsAsync(recu);
        if (!await _games.TrySaveChangesAsync())
            return CommandResult<ImportDeRapport>.Conflict(
                "Cette game ou cette partie Riot vient d'être modifiée par une autre commande : rechargez et réessayez.");

        await _costs.RecalculateCosts(game.Id);
        return CommandResult<ImportDeRapport>.Ok(ImportDeRapport.Accepte(game));
    }

    /// <summary>
    /// Ajoute à une Série incomplète, en cours ou interrompue, une game retrouvée par son Fichier de Rapport (ADR 0020).
    /// Composition courante de la Série, avec la même tolérance qu'à la réception ; Sides, vainqueur et heures du rapport.
    /// </summary>
    public async Task<CommandResult<ImportDeRapport>> AjouterALaSerieAsync(int seriesId, RapportDeGame rapport)
    {
        var invalidite = rapport.Invalidite();
        if (invalidite != null)
            return CommandResult<ImportDeRapport>.Invalid(invalidite);

        var series = await _series.GetWithGamesAsync(seriesId);
        if (series == null)
            return CommandResult<ImportDeRapport>.NotFound("Cette Série n'existe pas.");
        if (series.Outcome is not (SeriesOutcome.EnCours or SeriesOutcome.Interrompue))
            return CommandResult<ImportDeRapport>.Conflict("Cette Série est complète : elle n'a plus de game à ajouter.");
        if (series.Games.Any(g => g.Status == GameStatuses.Pending))
            return CommandResult<ImportDeRapport>.Conflict("Une game de cette Série est déjà ouverte : termine-la d'abord.");
        if (await _games.GetByRiotMatchIdAsync(rapport.RiotMatchId) != null)
            return CommandResult<ImportDeRapport>.Conflict("Cette partie est déjà sur le site.");

        var convertis = await ConvertirLesChampionsAsync(rapport);
        if (!convertis.IsOk) return convertis.As<ImportDeRapport>();
        var recu = convertis.Value!;
        rapport = await AvecLesPuuidsDuSiteAsync(recu);

        var (debut, fin) = HeuresDe(rapport, series);
        var game = _seriesService.NouvelleGame(series);
        if (!rapport.EcartAvec(game).EstTolerable)
            return CommandResult<ImportDeRapport>.Ok(ImportDeRapport.Refuse(rapport.EcartsPourImport(game)));

        game.AppliquerRapport(rapport);
        await RetenirLesPuuidsAsync(recu);
        var terminee = await _seriesService.TerminerApresCoupAsync(game, series, rapport.EquipeGagnanteDans(game), debut, fin);
        return terminee.IsOk
            ? CommandResult<ImportDeRapport>.Ok(ImportDeRapport.Accepte(game))
            : terminee.As<ImportDeRapport>();
    }

    /// <summary>
    /// Le début et la fin de la partie d'après le client LoL. Une fin absente ou hors de la Série (horloge déréglée)
    /// place la game juste après la dernière.
    /// </summary>
    private (DateTime Debut, DateTime Fin) HeuresDe(RapportDeGame rapport, BestOfSeries series)
    {
        var duree = TimeSpan.FromSeconds(Math.Max(0, DonneesDuMatch.Lire(rapport.Donnees)?.DurationSeconds ?? 0));
        var fin = ChampsLcu.De(rapport.Donnees)?.Long("endOfGameTimestamp");
        if (fin >= new DateTimeOffset(series.PlayedAt).ToUnixTimeMilliseconds() && fin <= _clock.GetUtcNow().ToUnixTimeMilliseconds())
        {
            var vraieFin = DateTimeOffset.FromUnixTimeMilliseconds(fin.Value).UtcDateTime;
            return (vraieFin - duree, vraieFin);
        }
        var debut = series.Games.Select(g => g.PlayedAt).Append(series.PlayedAt).Max().AddMinutes(1);
        return (debut, debut + duree);
    }

    /// <summary>
    /// L'organisateur accepte un rapport en revue : la game est terminée avec ce rapport, comme pour un
    /// rapport conforme. L'Équipe gagnante est celle des participants détectés sur le Side gagnant.
    /// </summary>
    public async Task<CommandResult<RapportTraite>> AccepterAsync(int rapportId)
    {
        var enRevue = await EnRevueAsync(rapportId);
        if (!enRevue.IsOk) return enRevue.As<RapportTraite>();
        var (revue, game, series) = enRevue.Value!;

        var rapport = revue.Rapport();
        game.AppliquerRapport(rapport);
        revue.Decider(StatutRapport.Accepte, Maintenant());
        return Accepte(await _seriesService.TerminerAsync(game, series, rapport.EquipeGagnanteDans(game)));
    }

    /// <summary>
    /// L'organisateur rejette un rapport en revue : il est écarté et la game attend toujours un autre
    /// rapport ou une saisie manuelle.
    /// </summary>
    public async Task<CommandResult<RapportTraite>> RejeterAsync(int rapportId)
    {
        var enRevue = await EnRevueAsync(rapportId);
        if (!enRevue.IsOk) return enRevue.As<RapportTraite>();
        var (revue, game, _) = enRevue.Value!;

        revue.Decider(StatutRapport.Rejete, Maintenant());
        if (!await _games.TrySaveChangesAsync())
            return CommandResult<RapportTraite>.Conflict(DejaDecide);
        return CommandResult<RapportTraite>.Ok(new RapportTraite(game, StatutRapport.Rejete));
    }

    /// <summary>
    /// Le rapport où chaque joueur détecté inattendu, inconnu de l'Instance, porte son RiotId pour que
    /// l'organisateur sache qui c'est. Riot qui ne répond pas laisse le joueur sans RiotId : le rapport
    /// est mis en revue quand même, signalé par son PUUID.
    /// </summary>
    private async Task<RapportDeGame> AvecRiotIdsDesInconnusAsync(RapportDeGame rapport, EcartDeComposition ecart)
    {
        // Le client a déjà donné le RiotId : son PUUID, lui, ne dit rien à Riot.
        var inattendus = ecart.Inattendus.Where(p => rapport.Joueurs.Single(j => j.Puuid == p).RiotId == null).ToList();
        if (inattendus.Count == 0)
            return rapport;

        var connus = (await _players.GetByPuuidsAsync(inattendus)).Select(p => p.PUUID).ToHashSet();
        var riotIds = new Dictionary<string, string?>();
        foreach (var puuid in inattendus.Where(p => !connus.Contains(p)))
        {
            try { riotIds[puuid] = await _riot.GetRiotIdFromPuuidAsync(puuid); }
            catch (Exception ex) when (ex is HttpRequestException or Riot.RiotException) { riotIds[puuid] = null; }
        }
        return rapport with
        {
            Joueurs = rapport.Joueurs
                .Select(j => riotIds.TryGetValue(j.Puuid, out var riotId) ? j with { RiotId = riotId } : j)
                .ToList()
        };
    }

    /// <summary>
    /// Le rapport où chaque Joueur de l'Instance porte le PUUID que le site connaît. Riot chiffre les PUUID de son
    /// API avec la clé de l'Instance : celui du client LoL n'y correspond jamais. Le RiotId relie les deux, à défaut le
    /// PUUID du client déjà appris (<see cref="Player.PuuidClient"/>).
    /// </summary>
    internal async Task<RapportDeGame> AvecLesPuuidsDuSiteAsync(RapportDeGame rapport)
    {
        var parRiotId = await ParRiotIdAsync(rapport);
        var parPuuidClient = (await _players.GetByPuuidsAsync(rapport.Joueurs.Select(j => j.Puuid).ToList()))
            .Where(p => p.PuuidClient != null)
            .GroupBy(p => p.PuuidClient!)
            .ToDictionary(g => g.Key, g => g.First());
        var duSite = rapport.Joueurs.ToDictionary(j => j.Puuid, j =>
            (parRiotId.GetValueOrDefault(j.RiotId ?? "") ?? parPuuidClient.GetValueOrDefault(j.Puuid))?.PUUID ?? j.Puuid);
        if (duSite.Values.Distinct().Count() != duSite.Count) return rapport; // deux joueurs pour un même Joueur du site : on ne devine pas

        return rapport with
        {
            Joueurs = rapport.Joueurs.Select(j => j with { Puuid = duSite[j.Puuid] }).ToList(),
            Chronologie = rapport.Chronologie is { Points: { } points } chronologie
                ? chronologie with
                {
                    Points = points.Select(p => p with
                    {
                        Joueurs = p.Joueurs?.Select(j => j with { Puuid = duSite[j.Puuid!] }).ToList()
                    }).ToList()
                }
                : rapport.Chronologie
        };
    }

    private async Task<Dictionary<string, Player>> ParRiotIdAsync(RapportDeGame rapport) =>
        (await _players.GetByRiotIdsAsync(rapport.Joueurs.Select(j => j.RiotId).OfType<string>().ToList()))
            .GroupBy(p => p.RiotId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Apprend le PUUID du client de chaque Joueur que ce rapport nomme : il sera reconnu sans RiotId, ou après en avoir
    /// changé. Réservé à un rapport accepté, tel que reçu ; enregistré avec la game.
    /// </summary>
    private async Task RetenirLesPuuidsAsync(RapportDeGame recu)
    {
        var parRiotId = await ParRiotIdAsync(recu);
        foreach (var ancien in await _players.GetByPuuidsAsync(recu.Joueurs.Select(j => j.Puuid).ToList()))
            if (recu.Joueurs.Any(j => j.Puuid == ancien.PuuidClient && parRiotId.ContainsKey(j.RiotId ?? "")))
                ancien.PuuidClient = null; // le compte porte aujourd'hui le nom d'un autre Joueur
        foreach (var joueur in recu.Joueurs)
            if (parRiotId.GetValueOrDefault(joueur.RiotId ?? "") is { } player && player.PUUID != joueur.Puuid)
                player.PuuidClient = joueur.Puuid;
    }

    /// <summary>
    /// Le rapport où le champion de chaque joueur, reçu comme l'id numérique du client (ADR 0019), est
    /// l'id Data Dragon du catalogue. Un id que le catalogue ne connaît pas (nouveau champion, catalogue
    /// pas encore à jour) n'est pas deviné : le rapport reste en attente, rien n'est appliqué, et le
    /// Companion le renvoie plus tard.
    /// </summary>
    internal async Task<CommandResult<RapportDeGame>> ConvertirLesChampionsAsync(RapportDeGame rapport)
    {
        var parCle = (await _champions.GetAllAsync()).ToDictionary(c => c.Key, c => c.Id);
        var inconnus = rapport.Joueurs.Select(j => j.ChampionId).Where(id => !parCle.ContainsKey(id)).Distinct().ToList();
        if (inconnus.Count > 0)
            return CommandResult<RapportDeGame>.Indisponible(
                $"Champion inconnu du catalogue (id {string.Join(", ", inconnus)}) : le rapport reste en attente, renvoyez-le quand le catalogue sera à jour.");

        return CommandResult<RapportDeGame>.Ok(rapport with
        {
            Joueurs = rapport.Joueurs.Select(j => j with { ChampionId = parCle[j.ChampionId] }).ToList()
        });
    }

    private const string DejaDecide = "Ce rapport n'est plus en revue : l'organisateur a déjà décidé.";

    private sealed record Revue(RapportCompanion Rapport, CustomGame Game, BestOfSeries Series);

    private async Task<CommandResult<Revue>> EnRevueAsync(int rapportId)
    {
        var revue = await _games.GetRapportAsync(rapportId);
        if (revue == null)
            return CommandResult<Revue>.NotFound("Ce rapport n'existe pas, ou a disparu avec sa game.");
        if (revue.Statut != StatutRapport.EnRevue)
            return CommandResult<Revue>.Conflict(DejaDecide);

        var series = revue.Game.SeriesId == null ? null : await _series.GetWithGamesAsync(revue.Game.SeriesId.Value);
        if (series is not { IsEnCours: true })
            return CommandResult<Revue>.Conflict("Cette Série est terminée : son score ne change plus.");
        return CommandResult<Revue>.Ok(new Revue(revue, series.Games.Single(g => g.Id == revue.GameId), series));
    }

    /// <summary>
    /// Le rapport déjà reçu sous l'identifiant Riot du rapport, sans rien modifier, ou null s'il ne
    /// l'a jamais été : la game qu'il a terminée (Accepte), ou sa game s'il est en revue ou rejeté.
    /// Reçu pour une game d'une autre Série : refusé, sans rien en dévoiler.
    /// </summary>
    private async Task<CommandResult<RapportTraite>?> DejaRecuAsync(int seriesId, RapportDeGame rapport)
    {
        var game = await _games.GetByRiotMatchIdAsync(rapport.RiotMatchId);
        var statut = StatutRapport.Accepte;
        if (game == null)
        {
            var garde = await _games.GetRapportByRiotMatchIdAsync(rapport.RiotMatchId);
            if (garde == null)
                return null;
            (game, statut) = (garde.Game, garde.Statut);
        }
        if (game.SeriesId != seriesId)
            return CommandResult<RapportTraite>.Conflict(
                "Cette partie Riot est déjà rattachée à une game d'une autre Série.");

        return CommandResult<RapportTraite>.Ok(new RapportTraite(game, statut));
    }

    private static CommandResult<RapportTraite> EnRevue(CustomGame game) =>
        CommandResult<RapportTraite>.Ok(new RapportTraite(game, StatutRapport.EnRevue));

    private static CommandResult<RapportTraite> Accepte(CommandResult<CustomGame> terminee) =>
        terminee.IsOk
            ? CommandResult<RapportTraite>.Ok(new RapportTraite(terminee.Value!, StatutRapport.Accepte))
            : terminee.As<RapportTraite>();

    private DateTime Maintenant() => _clock.GetUtcNow().UtcDateTime;
}
