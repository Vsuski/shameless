using Microsoft.EntityFrameworkCore;
using Shameless.Application.Entities;
using Shameless.Application.Interfaces;

namespace Shameless.Infrastructure.Data.Repositories;

public sealed class GameDeTestRepository(AppDbContext db) : IGameDeTestRepository
{
    public Task<List<GameDeTest>> ListerAsync() =>
        db.GamesDeTest.Include(t => t.Player).OrderByDescending(t => t.Id).ToListAsync();

    public Task<GameDeTest?> GetAsync(int id) =>
        db.GamesDeTest.Include(t => t.Player).SingleOrDefaultAsync(t => t.Id == id);

    public Task<GameDeTest?> GetByCodeAsync(string code) =>
        db.GamesDeTest.Include(t => t.Player).SingleOrDefaultAsync(t => t.CodeCompanion == code);

    public Task<GameDeTest?> GetByLienPublicAsync(string lien) =>
        db.GamesDeTest.Include(t => t.Player).SingleOrDefaultAsync(t => t.LienPublic == lien);

    public Task<string?> GetCodeEnAttenteDuJoueurAsync(int playerId) =>
        db.GamesDeTest.Where(t => t.PlayerId == playerId && t.RecueLe == null && t.AbandonneeLe == null)
            .OrderByDescending(t => t.Id).Select(t => (string?)t.CodeCompanion).FirstOrDefaultAsync();

    public async Task LancerAsync(GameDeTest test, DateTime maintenant)
    {
        await db.GamesDeTest.Where(t => t.RecueLe == null && t.AbandonneeLe == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.AbandonneeLe, maintenant));
        db.GamesDeTest.Add(test);
        await db.SaveChangesAsync();
    }

    public Task<bool> TrySaveChangesAsync() => db.TrySaveChangesAsync();
}
