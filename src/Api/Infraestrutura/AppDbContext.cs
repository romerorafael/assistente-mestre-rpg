using AssistenteMestre.Api.Features.Contas;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AssistenteMestre.Api.Infraestrutura;

/// <summary>
/// Contexto único do monólito (ADR 0001). Cada fatia adiciona as próprias tabelas aqui.
/// IdentityUserContext não cria tabelas de papéis, que o sistema não usa.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<Usuario, Guid>(options)
{
    public DbSet<Convite> Convites => Set<Convite>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Usuario>().ToTable("usuarios");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("usuario_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("usuario_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("usuario_tokens");

        builder.Entity<Convite>(convite =>
        {
            convite.ToTable("convites");
            convite.HasKey(c => c.Id);
            convite.Property(c => c.Email).HasMaxLength(Convite.TamanhoMaximoEmail);
            convite.Property(c => c.TokenHash).HasMaxLength(64);
            convite.HasIndex(c => c.TokenHash).IsUnique();
        });
    }
}
