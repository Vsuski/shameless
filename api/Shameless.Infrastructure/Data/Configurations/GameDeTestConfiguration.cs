using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shameless.Application.Companion;
using Shameless.Application.Entities;

namespace Shameless.Infrastructure.Data.Configurations;

/// <summary>Les games de test de l'Administration.</summary>
public sealed class GameDeTestConfiguration : IEntityTypeConfiguration<GameDeTest>
{
    public void Configure(EntityTypeBuilder<GameDeTest> entity)
    {
        entity.ToTable("games_de_test");
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Id).UseIdentityByDefaultColumn();
        entity.Property(e => e.CodeCompanion).HasMaxLength(64).IsRequired();
        entity.HasIndex(e => e.CodeCompanion).IsUnique();
        entity.Property(e => e.LienPublic).HasMaxLength(64);
        entity.HasIndex(e => e.LienPublic).IsUnique();
        entity.Property(e => e.LanceeLe).HasColumnType("timestamp without time zone");
        entity.Property(e => e.AbandonneeLe).HasColumnType("timestamp without time zone");
        entity.Property(e => e.RecueLe).HasColumnType("timestamp without time zone");
        entity.Property(e => e.RiotMatchId).HasMaxLength(RapportDeGame.LongueurMaxRiotMatchId);
        // json et non jsonb : le brut reste tel que reçu, et n'est jamais interrogé en SQL.
        entity.Property(e => e.Rapport).HasColumnType("json");
        entity.Property(e => e.Replay).HasColumnType("json");
        entity.HasOne(e => e.Player).WithMany().HasForeignKey(e => e.PlayerId).OnDelete(DeleteBehavior.Cascade);
    }
}
