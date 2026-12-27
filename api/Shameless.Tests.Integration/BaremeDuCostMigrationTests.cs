using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Shameless.Application.Cost;
using Shameless.Infrastructure.Data;
using Shameless.Tests.Integration.Infrastructure;

namespace Shameless.Tests.Integration;

/// <summary>Le barème par division s'applique aux costs qui viennent encore du rang, et à eux seuls.</summary>
public class BaremeDuCostMigrationTests(ApiFactory factory) : IAsyncLifetime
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
        var previous = _db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_BaremeDuCostParDivision")).Last();
        await _db.GetService<IMigrator>().MigrateAsync(previous, Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task Seuls_les_costs_venus_du_rang_changent()
    {
        string?[] tiers = [null, "UNRANKED", "IRON", "BRONZE", "SILVER", "GOLD", "PLATINUM", "EMERALD", "DIAMOND", "MASTER", "GRANDMASTER", "CHALLENGER"];
        foreach (var tier in tiers)
            for (var division = 1; division <= 4; division++)
                await JoueurAsync($"{tier}{division}", tier, division, 4m);
        await JoueurAsync("sans division", "EMERALD", null, 4m);

        var ceMois = await JoueurAsync("ce mois", "EMERALD", 4, 4.3m);
        await MoisAsync(ceMois, 0, 4.3m, 4m, "RangSoloQ");
        var fixe = await JoueurAsync("fixe", "EMERALD", 4, 4m);
        await MoisAsync(fixe, 0, 4m, 4m, "FixeParAdmin");
        var ancien = await JoueurAsync("ancien", "EMERALD", 4, 4.1m);
        await MoisAsync(ancien, 1, 4m, 4m, "RangSoloQ");
        await MoisAsync(ancien, 0, 4.1m, 4m, "MoisPrecedent");
        var moisPasse = await JoueurAsync("mois passe", "EMERALD", 4, 4m);
        await MoisAsync(moisPasse, 1, 4m, 4m, "RangSoloQ");

        await _db.GetService<IMigrator>().MigrateAsync(cancellationToken: Ct);

        var costs = await _db.Players.AsNoTracking().ToDictionaryAsync(p => p.Prenom, p => p.CurrentCost, Ct);
        // La migration et le code appliquent le même barème.
        foreach (var tier in tiers)
            for (var division = 1; division <= 4; division++)
                Assert.Equal(ReglesDuCost.CostDuRang(tier, division), costs[$"{tier}{division}"]);
        Assert.Equal(3m, costs["sans division"]);
        Assert.Equal(3.3m, costs["ce mois"]);
        Assert.Equal((3m, 3.3m), await _db.PlayerMonthlyCosts.Where(m => m.PlayerId == ceMois)
            .Select(m => new ValueTuple<decimal, decimal>(m.CostDeDepart!.Value, m.FinalCost)).SingleAsync(Ct));
        Assert.Equal(4m, costs["fixe"]);
        Assert.Equal(4.1m, costs["ancien"]);
        Assert.Equal(4m, costs["mois passe"]);
    }

    private async Task<int> JoueurAsync(string prenom, string? tier, int? division, decimal cost) =>
        (await _db.Database.SqlQuery<int>($"""
            INSERT INTO players (prenom, riot_id, puuid, rank_tier, rank_division, current_cost)
            VALUES ({prenom}, {prenom + "#EUW"}, {"puuid-" + prenom}, {tier}, {division}, {cost}) RETURNING id AS "Value"
            """).ToListAsync(Ct)).Single();

    private Task MoisAsync(int playerId, int ilYA, decimal final, decimal depart, string source) =>
        _db.Database.ExecuteSqlAsync($"""
            INSERT INTO player_monthly_costs (player_id, month, final_cost, cost_de_depart, source_du_cost_de_depart, base_mmr, winrate_adjustment, games_played, wins)
            VALUES ({playerId}, date_trunc('month', now() AT TIME ZONE 'utc') - make_interval(months => {ilYA}), {final}, {depart}, {source}, 0, 0, 0, 0)
            """, Ct);
}
