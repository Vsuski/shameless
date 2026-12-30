using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shameless.Infrastructure.Data;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>Un placement déjà fini reste à l'ancienne règle (ADR 0034) ; aucun cost ne change pendant la migration.</summary>
public class PlacementMigrationTests(ApiFactory factory) : IAsyncLifetime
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
        var previous = _db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_PlacementSurCinqGames")).Last();
        await _db.GetService<IMigrator>().MigrateAsync(previous, Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Seuls_les_placements_finis_gardent_l_ancienne_regle()
    {
        await _db.Database.ExecuteSqlAsync($"""
            INSERT INTO players (prenom, riot_id, puuid, current_cost, is_placement)
            VALUES ('Fini', 'Fini#EUW', 'p1', 3.7, false), ('EnCours', 'EnCours#EUW', 'p2', 2.0, true)
            """, Ct);

        var migration = _db.Database.GetMigrations().Single(m => m.EndsWith("_PlacementSurCinqGames"));
        await _db.GetService<IMigrator>().MigrateAsync(migration, Ct);

        Assert.Equal(
            [("EnCours", 2.0m, false), ("Fini", 3.7m, true)],
            (await _db.Players.AsNoTracking().OrderBy(p => p.Prenom).ToListAsync(Ct)).Select(p => (p.Prenom, p.CurrentCost, p.PlacementAncienneRegle)));
    }

    [Fact]
    public async Task Ensuite_tous_sauf_les_joueurs_retires_attendent_le_recalcul_du_demarrage()
    {
        await _db.Database.ExecuteSqlAsync($"""
            INSERT INTO players (prenom, riot_id, puuid, current_cost, is_placement, retire_le)
            VALUES ('Fini', 'Fini#EUW', 'p1', 3.7, false, NULL), ('Retire', 'Retire#EUW', 'p2', 3.0, false, now())
            """, Ct);

        await _db.GetService<IMigrator>().MigrateAsync(cancellationToken: Ct);

        Assert.Equal(
            [("Fini", true, false), ("Retire", false, true)],
            (await _db.Players.AsNoTracking().OrderBy(p => p.Prenom).ToListAsync(Ct)).Select(p => (p.Prenom, p.IsPlacement, p.PlacementAncienneRegle)));
    }
}
