using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shameless.Infrastructure.Data;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>Le passage au cost game par game (ADR 0035) garde de quoi revenir en arrière.</summary>
public class CostGameParGameMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _connectionString = new NpgsqlConnectionStringBuilder(factory.ConnectionString)
    {
        Database = $"mig_{Guid.NewGuid():N}"
    }.ConnectionString;

    private AppDbContext _db = null!;

    public async ValueTask InitializeAsync()
    {
        _db = factory.CreateDbContext(_connectionString);
        var previous = Avant();
        await _db.GetService<IMigrator>().MigrateAsync(previous, Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task La_migration_sauvegarde_les_costs_et_marque_tous_les_joueurs()
    {
        await _db.Database.ExecuteSqlAsync($"""
            INSERT INTO players (prenom, riot_id, puuid, current_cost, is_placement, retire_le)
            VALUES ('Fini', 'Fini#EUW', 'p1', 3.7, false, NULL), ('Retire', 'Retire#EUW', 'p2', 3.0, true, now());
            INSERT INTO player_monthly_costs (player_id, month, final_cost, cost_de_depart, source_du_cost_de_depart, note_moyenne, base_mmr, winrate_adjustment, games_played, wins)
            SELECT id, DATE '2026-03-01', 3.7, 2.5, 'RangSoloQ', 61.5, 0, 0, 6, 4 FROM players WHERE prenom = 'Fini';
            """, Ct);

        await _db.GetService<IMigrator>().MigrateAsync(cancellationToken: Ct);

        // Rien ne bouge avant le rejeu de l'API.
        Assert.Equal([("Fini", 3.7m, true), ("Retire", 3.0m, true)], (await _db.Players.AsNoTracking().OrderBy(p => p.Prenom).ToListAsync(Ct))
            .Select(p => (p.Prenom, p.CurrentCost, p.CostARejouer)));

        // Puis tout change, et on revient en arrière.
        await _db.Database.ExecuteSqlAsync($"""
            UPDATE players SET current_cost = 4.44, is_placement = NOT is_placement;
            UPDATE player_monthly_costs SET final_cost = 4.44, cost_de_depart = 2.48;
            INSERT INTO player_monthly_costs (player_id, month, final_cost, base_mmr, winrate_adjustment, games_played, wins)
            SELECT id, DATE '2026-04-01', 4.5, 0, 0, 1, 1 FROM players;
            """, Ct);
        await _db.GetService<IMigrator>().MigrateAsync(Avant(), Ct);

        Assert.Equal(["Fini 3.7 false", "Retire 3.0 true"], await TextesAsync("SELECT prenom || ' ' || current_cost || ' ' || is_placement AS \"Value\" FROM players ORDER BY prenom"));
        Assert.Equal(["2026-03-01 3.7 2.5 RangSoloQ 61.5 6 4"], await TextesAsync(
            "SELECT concat_ws(' ', month, final_cost, cost_de_depart, source_du_cost_de_depart, note_moyenne, games_played, wins) AS \"Value\" FROM player_monthly_costs"));
    }

    private string Avant() => _db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_CostGameParGame")).Last();

    private Task<List<string>> TextesAsync(string sql) => _db.Database.SqlQueryRaw<string>(sql).ToListAsync(Ct);
}
