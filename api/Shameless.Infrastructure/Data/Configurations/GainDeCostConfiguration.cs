using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shameless.Application.Entities;

namespace Shameless.Infrastructure.Data.Configurations;

/// <summary>Le gain de cost de chaque Game notée d'un Joueur (ADR 0035).</summary>
public sealed class GainDeCostConfiguration : IEntityTypeConfiguration<GainDeCost>
{
    public void Configure(EntityTypeBuilder<GainDeCost> entity)
    {
        entity.ToTable("gains_de_cost");
        entity.HasKey(e => new { e.PlayerId, e.GameId });
        entity.Property(e => e.CostAvant).HasPrecision(4, 2);
        entity.Property(e => e.CostApres).HasPrecision(4, 2);
        entity.Property(e => e.GainSansBonus).HasPrecision(4, 2);
        entity.Property(e => e.Multiplicateur).HasPrecision(3, 2);
        entity.Ignore(e => e.Gain);
        entity.Ignore(e => e.NumeroDePlacement);
        entity.HasOne(e => e.Player).WithMany().HasForeignKey(e => e.PlayerId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne(e => e.Game).WithMany().HasForeignKey(e => e.GameId).OnDelete(DeleteBehavior.Cascade);
    }
}
