using Microsoft.EntityFrameworkCore;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;
using Shameless.Infrastructure.Data;

namespace Shameless.Infrastructure.Repositories;

public class GainDeCostRepository(AppDbContext db) : IGainDeCostRepository
{
    public Task<List<GainDeCost>> GetByPlayerAsync(int playerId) =>
        db.GainsDeCost.AsNoTracking().Where(g => g.PlayerId == playerId).OrderBy(g => g.Numero).ToListAsync();

    public async Task RemplacerAsync(int playerId, IReadOnlyCollection<GainDeCost> gains)
    {
        await db.GainsDeCost.Where(g => g.PlayerId == playerId).ExecuteDeleteAsync();
        db.GainsDeCost.AddRange(gains);
        await db.SaveChangesAsync();
        // Le prochain rejeu du même contexte ajoute de nouveaux objets aux mêmes clés.
        foreach (var gain in gains) db.Entry(gain).State = EntityState.Detached;
    }

    public Task<List<int>> GetJoueursARejouerAsync() =>
        db.Players.Where(p => p.CostARejouer).OrderBy(p => p.Id).Select(p => p.Id).ToListAsync();

    public async Task<Player?> EnVerrouillantAsync(int playerId, Func<Player, Task> action)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM players WHERE id = {playerId} FOR UPDATE");
        if (await db.Players.FindAsync(playerId) is not { } player) return null;

        await db.Entry(player).ReloadAsync();
        await action(player);
        await transaction.CommitAsync();
        return player;
    }
}
