using Shameless.Application.Entities;
using Shameless.Application.Picker;
using Shameless.Application.Stats;

namespace Shameless.Tests.Unit;

/// <summary>
/// Le score façon DPM d'un Joueur pour une Game (ADR 0031) : des points par stat, rangés en cinq catégories
/// (Global, Vs adversaire, Objectifs, Équipe, Rôle) avec une lettre chacune, dont la somme fait la note. Les
/// valeurs attendues sont calculées à la main depuis les barèmes de l'ADR.
/// </summary>
public class NoteDePerformanceTests
{
    private const int TrenteMinutes = 1800;

    /// <summary>Des stats où chaque champ est donné : de quoi mesurer toutes les lignes du barème.</summary>
    private static StatsDuParticipant Complet(
        int kills = 6, int deaths = 5, int assists = 7, int minions = 184, int neutres = 0, int degats = 18150,
        int subis = 18000, int or = 15840, int vision = 25, int objectifs = 7440, int tourelles = 1, int niveau = 15,
        int serie = 3, int xp = 12000, bool premierSang = false, int voles = 0, int dragons = 0, int barons = 0,
        int posees = 30, int detruites = 9, int controle = 4, int soins = 3000, int boucliers = 3000, int cc = 36) =>
        new(kills, deaths, assists, minions, neutres, degats, subis, or, vision, posees, detruites, controle, objectifs,
            tourelles, dragons, barons, niveau, Position: null, LargestKillingSpree: serie, TotalHeal: soins,
            DamageShielded: boucliers, TimeCcingOthers: cc, ChampExperience: xp, FirstBloodKill: premierSang,
            ObjectivesStolen: voles);

    private static readonly NotesDeLaGame.TotauxDEquipe EquipeType = new(Kills: 20, Degats: 60500, Or: null, DegatsSubis: 100000);

    private static ObjectifsDEquipe Objectifs(int dragons, int barons, int herauts, int larves) =>
        new(dragons, barons, herauts, larves, null, null, null, null, null);

    private static LigneDuScore Ligne(NoteDePerformance note, StatDuScore stat) =>
        note.Categories.SelectMany(c => c.Lignes).Single(l => l.Stat == stat);

    private static ScoreDeCategorie Categorie(NoteDePerformance note, CategorieDuScore categorie) =>
        note.Categories.Single(c => c.Categorie == categorie);

    [Fact]
    public void Un_mid_note_stat_par_stat_a_des_points_et_une_lettre_par_categorie_dont_la_somme_fait_la_note()
    {
        // 30 minutes : 10 kills, 2 morts, 7 assists, 240 CS (8/min), 18 300 d'or (610/min), 18 150 dégâts (605/min),
        // vision 30 (1/min), premier sang ; en face : même XP, 3 000 d'or et 60 CS de moins, même vision.
        var mid = Complet(kills: 10, deaths: 2, minions: 240, or: 18300, vision: 30, niveau: 18, premierSang: true);
        var adversaire = Complet(minions: 180, or: 15300, vision: 30);

        var note = NoteDePerformance.Calculer(
            mid, RoleJoue.Determiner(Role.Mid), EquipeType, TrenteMinutes, Objectifs(dragons: 2, barons: 0, herauts: 1, larves: 3), adversaire)!;

        Assert.Equal(
            [CategorieDuScore.Global, CategorieDuScore.VsAdversaire, CategorieDuScore.Objectifs, CategorieDuScore.Equipe, CategorieDuScore.Role],
            note.Categories.Select(c => c.Categorie));
        Assert.Equal(8, Ligne(note, StatDuScore.Kills).Points);          // 10 kills : l'excellent du mid
        Assert.Equal(0, Ligne(note, StatDuScore.Morts).Points);          // 2 morts : rien de retiré
        Assert.Equal(2.5, Ligne(note, StatDuScore.Assists).Points);      // 7 assists : la moyenne
        Assert.Equal(3, Ligne(note, StatDuScore.PremierSang).Points);    // bonus
        Assert.Equal((36.5, LettreDImpact.SPlus), (Categorie(note, CategorieDuScore.Global).Points, Categorie(note, CategorieDuScore.Global).Lettre));

        Assert.Equal(3000, Ligne(note, StatDuScore.EcartDOr).Valeur);
        Assert.Equal(6, Ligne(note, StatDuScore.EcartDOr).Points);
        Assert.Equal(3, Ligne(note, StatDuScore.EcartDXp).Points);       // écart nul : la moitié
        Assert.Equal((15.5, LettreDImpact.A), (Categorie(note, CategorieDuScore.VsAdversaire).Points, Categorie(note, CategorieDuScore.VsAdversaire).Lettre));

        Assert.Equal((8, LettreDImpact.C), (Categorie(note, CategorieDuScore.Objectifs).Points, Categorie(note, CategorieDuScore.Objectifs).Lettre));
        Assert.Equal(0.85, Ligne(note, StatDuScore.ParticipationAuxKills).Valeur);
        Assert.Equal((16.4, LettreDImpact.S), (Categorie(note, CategorieDuScore.Equipe).Points, Categorie(note, CategorieDuScore.Equipe).Lettre));
        Assert.Equal((10, LettreDImpact.B), (Categorie(note, CategorieDuScore.Role).Points, Categorie(note, CategorieDuScore.Role).Lettre));
        Assert.Equal(86, note.Note);                                     // 36,5 + 15,5 + 8 + 16,4 + 10
    }

    [Fact]
    public void Les_morts_retirent_jusqu_a_10_points_et_les_stats_absentes_sont_omises_les_autres_remises_a_l_echelle()
    {
        var stats = new StatsDuParticipant(6, 9, 7, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

        var note = NoteDePerformance.Calculer(stats, RoleJoue.Determiner(Role.Mid), new NotesDeLaGame.TotauxDEquipe(null, null, null), dureeSecondes: null)!;

        var global = Assert.Single(note.Categories);
        Assert.Equal([StatDuScore.Kills, StatDuScore.Morts, StatDuScore.Assists], global.Lignes.Select(l => l.Stat));
        Assert.Equal(-10, Ligne(note, StatDuScore.Morts).Points);        // 9 morts : le pire du mid
        Assert.Equal(33.8, Ligne(note, StatDuScore.Kills).Points);       // la moyenne, sur 8 points remis à 110 / 13
        Assert.Equal(21.2, Ligne(note, StatDuScore.Assists).Points);
        Assert.Equal(45, note.Note);                                     // 55 − 10
        Assert.Equal(LettreDImpact.C, global.Lettre);                    // (45 + 10) / 120
    }

    [Fact]
    public void Un_joueur_a_la_moyenne_de_son_role_sur_chaque_stat_mesuree_a_50()
    {
        var stats = new StatsDuParticipant(6, 5, 7, null, null, 18150, null, null, null, null, null, null, null, null, null, null, null, null);
        // 6 kills, 5 morts, 7 assists, 605 dégâts par minute, 24 % des dégâts de l'Équipe : la moyenne du mid.
        var equipe = new NotesDeLaGame.TotauxDEquipe(Kills: null, Degats: 75625, Or: null);

        var note = NoteDePerformance.Calculer(stats, RoleJoue.Determiner(Role.Mid), equipe, TrenteMinutes)!;

        Assert.Equal(50, note.Note);
        Assert.Equal(-5, Ligne(note, StatDuScore.Morts).Points);
    }

    [Fact]
    public void Les_objectifs_comptent_deux_fois_plus_pour_le_jungler_que_pour_le_mid()
    {
        var stats = Complet(objectifs: 30000);
        var tout = Objectifs(dragons: 4, barons: 2, herauts: 1, larves: 3);

        double ObjectifsDu(Role role) => Categorie(
            NoteDePerformance.Calculer(stats, RoleJoue.Determiner(role), EquipeType, TrenteMinutes, tout, stats)!, CategorieDuScore.Objectifs).Points;

        Assert.Equal(30, ObjectifsDu(Role.Jungle));
        Assert.Equal(15, ObjectifsDu(Role.Mid));
    }

    [Fact]
    public void Chaque_role_a_ses_propres_stats_dans_l_onglet_du_role_et_le_support_n_est_pas_note_sur_le_cs()
    {
        var stats = Complet();
        IEnumerable<StatDuScore> RoleDu(Role? role) =>
            NoteDePerformance.Calculer(stats, RoleJoue.Determiner(role), EquipeType, TrenteMinutes)!.Categories
                .Where(c => c.Categorie == CategorieDuScore.Role).SelectMany(c => c.Lignes).Select(l => l.Stat);

        Assert.Equal([StatDuScore.Tourelles, StatDuScore.DegatsSubisParMinute, StatDuScore.Niveau], RoleDu(Role.Top));
        Assert.Equal([StatDuScore.DragonsTues, StatDuScore.BaronsTues, StatDuScore.MonstresParMinute], RoleDu(Role.Jungle));
        Assert.Equal([StatDuScore.Tourelles, StatDuScore.Niveau, StatDuScore.PlusGrandeSerie], RoleDu(Role.Mid));
        Assert.Equal([StatDuScore.Tourelles, StatDuScore.Niveau, StatDuScore.PlusGrandeSerie], RoleDu(Role.Adc));
        Assert.Equal(
            [StatDuScore.BalisesPoseesParMinute, StatDuScore.BalisesDetruitesParMinute, StatDuScore.BalisesDeControle,
             StatDuScore.SoinsEtBoucliersParMinute, StatDuScore.ControleParMinute],
            RoleDu(Role.Support));
        Assert.Empty(RoleDu(null));
        Assert.DoesNotContain(
            NoteDePerformance.Calculer(stats, RoleJoue.Determiner(Role.Support), EquipeType, TrenteMinutes)!.Categories.SelectMany(c => c.Lignes),
            l => l.Stat == StatDuScore.CsParMinute);
    }

    [Fact]
    public void Un_role_complet_a_110_points_a_gagner_et_10_a_perdre_mais_la_note_reste_entre_0_et_100()
    {
        var parfait = Complet(kills: 30, deaths: 0, assists: 30, minions: 400, neutres: 200, degats: 60000, subis: 60000, or: 30000,
            vision: 150, objectifs: 30000, tourelles: 5, niveau: 18, serie: 10, xp: 20000, dragons: 4, barons: 2,
            posees: 60, detruites: 20, controle: 10, soins: 20000, boucliers: 10000, cc: 100);
        var nul = Complet(kills: 0, deaths: 15, assists: 0, minions: 0, neutres: 0, degats: 0, subis: 0, or: 0, vision: 0, objectifs: 0,
            tourelles: 0, niveau: 1, serie: 0, xp: 0, posees: 0, detruites: 0, controle: 0, soins: 0, boucliers: 0, cc: 0);
        var equipe = new NotesDeLaGame.TotauxDEquipe(Kills: 30, Degats: 60000, Or: null, DegatsSubis: 60000);

        foreach (var role in new[] { Role.Top, Role.Jungle, Role.Mid, Role.Adc, Role.Support })
        {
            var haut = NoteDePerformance.Calculer(parfait, RoleJoue.Determiner(role), equipe, TrenteMinutes, Objectifs(4, 2, 1, 3), nul)!;
            var bas = NoteDePerformance.Calculer(nul, RoleJoue.Determiner(role), equipe with { Kills = 1 }, TrenteMinutes, Objectifs(0, 0, 0, 0), parfait)!;
            Assert.Equal(110, haut.Categories.Sum(c => c.Points), 1);
            Assert.Equal(-10, bas.Categories.Sum(c => c.Points), 1);
            Assert.Equal(100, haut.Note);
            Assert.Equal(0, bas.Note);
            Assert.All(haut.Categories, c => Assert.Equal(LettreDImpact.SPlus, c.Lettre));
            Assert.All(bas.Categories, c => Assert.Equal(LettreDImpact.D, c.Lettre));
        }
    }

    [Fact]
    public void Sur_un_jeu_de_games_type_la_note_moyenne_est_proche_de_50()
    {
        // Trois games de 30 minutes, cinq rôles de chaque côté : le côté bleu fait 25 % de mieux que la ligne
        // type de son rôle, puis autant, puis 20 % de moins ; le rouge l'inverse, et prend les objectifs restants.
        var types = new Dictionary<Role, StatsDuParticipant>
        {
            [Role.Top] = Complet(kills: 4, deaths: 5, assists: 6, minions: 216, degats: 24700, subis: 27000, or: 12700, vision: 13, objectifs: 11000, tourelles: 1, xp: 14000),
            [Role.Jungle] = Complet(kills: 5, deaths: 5, assists: 9, minions: 15, neutres: 160, degats: 15500, subis: 30000, or: 13800, vision: 30, objectifs: 18600, tourelles: 0, dragons: 2, barons: 1, xp: 12500),
            [Role.Mid] = Complet(kills: 6, deaths: 5, assists: 7, minions: 184, degats: 18150, subis: 18000, or: 15840, vision: 25, objectifs: 7440, tourelles: 1, xp: 14500),
            [Role.Adc] = Complet(kills: 7, deaths: 5, assists: 7, minions: 228, degats: 18600, subis: 15000, or: 14700, vision: 10, objectifs: 3600, tourelles: 2, xp: 12500),
            [Role.Support] = Complet(kills: 1, deaths: 6, assists: 12, minions: 20, degats: 5600, subis: 16000, or: 10000, vision: 60, objectifs: 870, tourelles: 0, xp: 10000)
        };
        static int Fois(int v, double f) => (int)Math.Round(v * f);
        static StatsDuParticipant Echelle(StatsDuParticipant s, double f) => s with
        {
            Kills = Fois(s.Kills!.Value, f), Deaths = Fois(s.Deaths!.Value, 1 / f), Assists = Fois(s.Assists!.Value, f),
            MinionsKilled = Fois(s.MinionsKilled!.Value, f), NeutralMinionsKilled = Fois(s.NeutralMinionsKilled!.Value, f),
            DamageToChampions = Fois(s.DamageToChampions!.Value, f), GoldEarned = Fois(s.GoldEarned!.Value, f),
            VisionScore = Fois(s.VisionScore!.Value, f), DamageToObjectives = Fois(s.DamageToObjectives!.Value, f),
            ChampExperience = Fois(s.ChampExperience!.Value, f)
        };

        var notes = new List<int>();
        foreach (var (f, bleus, rouges) in new[] { (1.25, Objectifs(3, 1, 1, 3), Objectifs(1, 0, 0, 0)), (1.0, Objectifs(2, 1, 0, 0), Objectifs(2, 0, 1, 3)), (0.8, Objectifs(1, 0, 0, 0), Objectifs(3, 1, 1, 3)) })
        {
            var bleu = types.ToDictionary(t => t.Key, t => Echelle(t.Value, f));
            var rouge = types.ToDictionary(t => t.Key, t => Echelle(t.Value, 1 / f));
            NotesDeLaGame.TotauxDEquipe Totaux(Dictionary<Role, StatsDuParticipant> e) => new(
                e.Values.Sum(s => s.Kills), e.Values.Sum(s => s.DamageToChampions), null, e.Values.Sum(s => s.DamageTaken));
            foreach (var role in types.Keys)
            {
                notes.Add(NoteDePerformance.Calculer(bleu[role], RoleJoue.Determiner(role), Totaux(bleu), TrenteMinutes, bleus, rouge[role])!.Note);
                notes.Add(NoteDePerformance.Calculer(rouge[role], RoleJoue.Determiner(role), Totaux(rouge), TrenteMinutes, rouges, bleu[role])!.Note);
            }
        }

        Assert.InRange(notes.Average(), 45, 55);
    }

    [Fact]
    public void Sans_aucune_stat_mesurable_il_n_y_a_pas_de_note()
    {
        var vide = new StatsDuParticipant(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

        Assert.Null(NoteDePerformance.Calculer(vide, RoleJoue.Determiner(Role.Mid), EquipeType, TrenteMinutes));
    }

    [Fact]
    public void Dans_une_game_l_adversaire_direct_est_le_seul_joueur_d_en_face_au_meme_role()
    {
        string Stats(string position, int or) =>
            $$"""{ "kills": 3, "deaths": 3, "assists": 3, "goldEarned": {{or}}, "visionScore": 20, "teamPosition": "{{position}}" }""";
        var game = new CustomGame
        {
            RiotMatchData = """{ "gameDuration": 1800 }""",
            Participants =
            {
                Participant(1, "blue", Stats("MIDDLE", 12000)),
                Participant(2, "red", Stats("MIDDLE", 9000)),
                Participant(3, "blue", Stats("TOP", 10000))
            }
        };
        game.Participants.Single(p => p.PlayerId == 2).ChampionId = "Zed";

        var notes = NotesDeLaGame.Calculer(game);

        Assert.Equal(new AdversaireDirect(2, "Zed"), notes[1]!.Adversaire);
        Assert.Equal(3000, Ligne(notes[1]!, StatDuScore.EcartDOr).Valeur);
        Assert.Equal(-3000, Ligne(notes[2]!, StatDuScore.EcartDOr).Valeur);
        Assert.Null(notes[3]!.Adversaire);
        Assert.DoesNotContain(notes[3]!.Categories, c => c.Categorie == CategorieDuScore.VsAdversaire);
    }

    [Fact]
    public void Dans_une_game_les_objectifs_sont_ceux_de_l_equipe_du_joueur()
    {
        var game = new CustomGame
        {
            RiotMatchData = """{ "gameDuration": 1800, "teams": [ { "teamId": 100, "dragonKills": 4 }, { "teamId": 200, "dragonKills": 0 } ] }""",
            Participants =
            {
                Participant(1, "blue", """{ "kills": 3, "teamPosition": "MIDDLE" }"""),
                Participant(2, "red", """{ "kills": 3, "teamPosition": "MIDDLE" }""")
            }
        };

        var notes = NotesDeLaGame.Calculer(game);

        Assert.Equal(4, Ligne(notes[1]!, StatDuScore.Dragons).Valeur);
        Assert.Equal(0, Ligne(notes[2]!, StatDuScore.Dragons).Valeur);
    }

    private static CustomGameParticipant Participant(int playerId, string side, string? stats) => new()
    {
        PlayerId = playerId, Side = side,
        Player = new Player { Id = playerId, MainRole = "TOP" },
        RiotParticipantData = stats
    };

    [Fact]
    public void Dans_une_game_la_participation_compte_les_kills_du_side_du_joueur_et_l_autorole_remplace_une_position_absente()
    {
        var serie = new BestOfSeries { Players = { new SeriesPlayer { PlayerId = 1, Role = Role.Support } } };
        CustomGameParticipant Joueur(int playerId, string side, int kills) =>
            Participant(playerId, side, $$"""{ "kills": {{kills}}, "deaths": 1, "assists": 2 }""");
        var game = new CustomGame
        {
            Series = serie,
            Participants = { Joueur(1, "blue", 2), Joueur(2, "blue", 6), Joueur(3, "red", 30) }
        };

        var notes = NotesDeLaGame.Calculer(game);

        var support = notes[1]!;
        Assert.Equal(new RoleJoue(Role.Support, SourceDuRole.Composition), new RoleJoue(support.Role, support.SourceDuRole));
        Assert.Equal(0.5, Ligne(support, StatDuScore.ParticipationAuxKills).Valeur); // (2 + 2) / 8
        Assert.Equal(SourceDuRole.RolePrincipal, notes[2]!.SourceDuRole);
        Assert.Equal(Role.Top, notes[2]!.Role);
        Assert.Equal(notes[3]!.Note, NotesDeLaGame.DuJoueur(game, 3)?.Note);
        Assert.Null(NotesDeLaGame.DuJoueur(game, 99));
    }

    [Fact]
    public void Les_parts_de_l_equipe_viennent_des_stats_du_side_et_sont_omises_si_un_coequipier_n_a_pas_de_stats()
    {
        string Stats(int kills) =>
            $$"""{ "kills": {{kills}}, "deaths": 2, "assists": 3, "totalDamageDealtToChampions": 20000, "goldEarned": 15000, "teamPosition": "MIDDLE" }""";
        var complete = new CustomGame
        {
            RiotMatchData = """{ "gameDuration": 1800 }""",
            Participants = { Participant(1, "blue", Stats(4)), Participant(2, "blue", Stats(6)), Participant(3, "red", Stats(8)) }
        };
        var incomplete = new CustomGame
        {
            RiotMatchData = """{ "gameDuration": 1800 }""",
            Participants = { Participant(1, "blue", Stats(4)), Participant(2, "blue", stats: null) }
        };

        Assert.Equal(0.5, Ligne(NotesDeLaGame.Calculer(complete)[1]!, StatDuScore.PartDesDegatsInfliges).Valeur); // 20 000 / 40 000

        var stats = NotesDeLaGame.Calculer(incomplete)[1]!.Categories.SelectMany(c => c.Lignes).Select(l => l.Stat).ToList();
        Assert.DoesNotContain(StatDuScore.PartDesDegatsInfliges, stats); // les dégâts d'un coéquipier manquent
        Assert.Contains(StatDuScore.OrParMinute, stats);                  // l'or du joueur seul suffit au « par minute »
        Assert.Null(NotesDeLaGame.Calculer(incomplete)[2]);               // sans stats, pas de note
    }

    private static CustomGame GameDeDeux(Action<CustomGameParticipant>? corriger = null)
    {
        string Stats(int kills, int degats, int or) =>
            $$"""{ "kills": {{kills}}, "deaths": 2, "assists": 3, "totalDamageDealtToChampions": {{degats}}, "goldEarned": {{or}}, "teamPosition": "MIDDLE" }""";
        var game = new CustomGame
        {
            TeamASide = "blue",
            WinningTeam = Equipes.A,
            RiotMatchData = """{ "gameDuration": 1800 }""",
            Participants =
            {
                Participant(1, "blue", Stats(4, 20000, 15000)),
                Participant(2, "blue", Stats(6, 10000, 10000)),
                Participant(3, "red", Stats(8, 25000, 20000))
            }
        };
        corriger?.Invoke(game.Participants.Single(p => p.PlayerId == 2));
        return game;
    }

    [Fact]
    public void La_note_d_origine_se_calcule_sur_les_stats_d_origine_du_joueur_et_de_toute_son_equipe()
    {
        var sansCorrection = NotesDeLaGame.Calculer(GameDeDeux());
        var corrigee = GameDeDeux(p => p.Corrections.Add(new CorrectionDeStat { Champ = ChampCorrigeable.Kills, Valeur = "20" }));

        var notes = NotesDeLaGame.Calculer(corrigee);

        Assert.Equal(sansCorrection[2]!.Note, notes[2]!.NoteOrigine);
        Assert.Equal(sansCorrection[1]!.Note, notes[1]!.NoteOrigine); // le coéquipier corrigé change les totaux de l'Équipe
        Assert.NotEqual(sansCorrection[1]!.Note, notes[1]!.Note);
    }

    [Fact]
    public void Une_correction_de_champion_ou_de_note_ne_change_pas_la_note_d_origine()
    {
        var game = GameDeDeux(p => p.Corrections.Add(new CorrectionDeStat { Champ = ChampCorrigeable.Note, Valeur = "99" }));
        var sansCorrection = NotesDeLaGame.Calculer(GameDeDeux());

        var notes = NotesDeLaGame.Calculer(game);

        Assert.Equal(99, notes[2]!.Note);
        Assert.Equal(sansCorrection[2]!.Note, notes[2]!.NoteOrigine);
        Assert.Equal(sansCorrection[1]!.Note, notes[1]!.NoteOrigine);
    }

    [Fact]
    public void La_page_de_la_game_n_affiche_pas_de_part_sur_un_total_d_equipe_incomplet()
    {
        var game = GameDeDeux();
        game.Participants.Add(Participant(4, "blue", stats: null)); // un coéquipier sans stats : les totaux de dégâts et d'or sont partiels

        var details = LectureDeLaGame.Calculer(game)[1].Details;

        Assert.Null(details.PartDesDegats);
        Assert.Null(details.PartDeLOr);
        Assert.Equal(0.4, details.PartDesKills); // les kills connus : 4 / 10, comme pour la note
    }

    [Fact]
    public void Le_role_note_est_la_position_de_la_partie_sinon_le_role_declare_sinon_celui_de_la_composition_sinon_le_role_principal()
    {
        Assert.Equal(new RoleJoue(Role.Jungle, SourceDuRole.Partie), RoleJoue.Determiner(Role.Jungle, Role.Support, Role.Top, Role.Mid));
        Assert.Equal(new RoleJoue(Role.Support, SourceDuRole.Declare), RoleJoue.Determiner(null, Role.Support, Role.Top, Role.Mid));
        Assert.Equal(new RoleJoue(Role.Top, SourceDuRole.Composition), RoleJoue.Determiner(null, null, Role.Top, Role.Mid));
        Assert.Equal(new RoleJoue(Role.Mid, SourceDuRole.RolePrincipal), RoleJoue.Determiner(null, null, null, Role.Mid));
        Assert.Equal(new RoleJoue(null, SourceDuRole.Inconnue), RoleJoue.Determiner(null, null, null, null));
    }
}
