using AssistenteMestre.Api.Features.Biblioteca;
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
    public DbSet<Livro> Livros => Set<Livro>();
    public DbSet<PaginaDoLivro> Paginas => Set<PaginaDoLivro>();
    public DbSet<Trecho> Trechos => Set<Trecho>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Extensão de vetores (ADR 0004), já presente na imagem pgvector do Docker.
        builder.HasPostgresExtension("vector");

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

        builder.Entity<Livro>(livro =>
        {
            livro.ToTable("livros");
            livro.HasKey(l => l.Id);
            // Excluir a conta exclui os livros (o arquivo em disco é tratado à parte).
            livro.HasOne<Usuario>().WithMany().HasForeignKey(l => l.MestreId).OnDelete(DeleteBehavior.Cascade);
            livro.Property(l => l.Titulo).HasMaxLength(Livro.TamanhoMaximoTitulo);
            livro.Property(l => l.Sistema).HasMaxLength(Livro.TamanhoMaximoSistema);
            livro.Property(l => l.Edicao).HasMaxLength(Livro.TamanhoMaximoEdicao);
            livro.Property(l => l.Idioma).HasMaxLength(Livro.TamanhoMaximoIdioma);
            livro.Property(l => l.NomeArquivo).HasMaxLength(Livro.TamanhoMaximoNomeArquivo);
            livro.Property(l => l.Erro).HasMaxLength(Livro.TamanhoMaximoErro);
            livro.Property(l => l.ErroDaIndexacao).HasMaxLength(Livro.TamanhoMaximoErro);
            livro.Property(l => l.ModeloDosVetores).HasMaxLength(Livro.TamanhoMaximoModelo);
            // Texto em vez de número: a consulta da fila fica legível, e reordenar o enum não corrompe dados.
            livro.Property(l => l.Situacao).HasConversion<string>().HasMaxLength(20);
            livro.HasIndex(l => new { l.MestreId, l.EnviadoEm });
            livro.HasIndex(l => new { l.Situacao, l.EnviadoEm });
        });

        builder.Entity<PaginaDoLivro>(pagina =>
        {
            pagina.ToTable("paginas");
            pagina.HasKey(p => new { p.LivroId, p.Numero });
            pagina.HasOne<Livro>().WithMany().HasForeignKey(p => p.LivroId).OnDelete(DeleteBehavior.Cascade);
            pagina.Property(p => p.NumeroImpresso).HasMaxLength(PaginaDoLivro.TamanhoMaximoNumeroImpresso);
        });

        builder.Entity<Trecho>(trecho =>
        {
            trecho.ToTable("trechos");
            // A chave também é o desempate fixo da busca: mesma pergunta, mesma ordem.
            trecho.HasKey(t => new { t.LivroId, t.Pagina, t.Ordem });
            trecho.HasOne<Livro>().WithMany().HasForeignKey(t => t.LivroId).OnDelete(DeleteBehavior.Cascade);
            trecho.Property(t => t.Dicionario).HasMaxLength(30);
            // Sem dimensão fixa: trocar o modelo de vetores não exige mudar a tabela. Sem
            // índice vetorial: a comparação exata bastou para este volume na fatia 0.
            trecho.Property(t => t.Vetor).HasColumnType("vector");
        });
    }
}
