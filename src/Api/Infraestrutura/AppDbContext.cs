using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Features.RegrasDaCasa;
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
    public DbSet<Campanha> Campanhas => Set<Campanha>();
    public DbSet<LivroDaCampanha> LivrosDasCampanhas => Set<LivroDaCampanha>();
    public DbSet<Jogador> Jogadores => Set<Jogador>();
    public DbSet<Personagem> Personagens => Set<Personagem>();
    public DbSet<RegraDaCasa> RegrasDaCasa => Set<RegraDaCasa>();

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

        builder.Entity<Campanha>(campanha =>
        {
            campanha.ToTable("campanhas");
            campanha.HasKey(c => c.Id);
            campanha.HasOne<Usuario>().WithMany().HasForeignKey(c => c.MestreId).OnDelete(DeleteBehavior.Cascade);
            campanha.Property(c => c.Nome).HasMaxLength(Campanha.TamanhoMaximoNome);
            campanha.Property(c => c.Sistema).HasMaxLength(Campanha.TamanhoMaximoSistema);
            campanha.Property(c => c.Edicao).HasMaxLength(Campanha.TamanhoMaximoEdicao);
            campanha.Property(c => c.Ambientacao).HasMaxLength(Campanha.TamanhoMaximoAmbientacao);
            campanha.Property(c => c.HistoriaTroncal).HasMaxLength(Campanha.TamanhoMaximoHistoriaTroncal);
            campanha.Property(c => c.Anotacoes).HasMaxLength(Campanha.TamanhoMaximoAnotacoes);
            // uint com IsRowVersion: o Npgsql mapeia para a coluna de sistema xmin, que o
            // PostgreSQL atualiza sozinho a cada UPDATE. Não cria coluna nova.
            campanha.Property(c => c.Versao).IsRowVersion();
            campanha.HasIndex(c => new { c.MestreId, c.AtualizadaEm });
        });

        builder.Entity<LivroDaCampanha>(vinculo =>
        {
            vinculo.ToTable("livros_das_campanhas");
            vinculo.HasKey(v => new { v.CampanhaId, v.LivroId });
            vinculo.HasOne<Campanha>().WithMany().HasForeignKey(v => v.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            // Excluir o livro desfaz o vínculo; o aviso ao mestre vem antes, na tela (regra 12).
            vinculo.HasOne<Livro>().WithMany().HasForeignKey(v => v.LivroId).OnDelete(DeleteBehavior.Cascade);
            vinculo.HasIndex(v => v.LivroId);
        });

        builder.Entity<Jogador>(jogador =>
        {
            jogador.ToTable("jogadores");
            jogador.HasKey(j => j.Id);
            jogador.HasOne<Campanha>().WithMany().HasForeignKey(j => j.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            jogador.Property(j => j.Nome).HasMaxLength(Jogador.TamanhoMaximoNome);
            jogador.HasIndex(j => new { j.CampanhaId, j.CriadoEm });
        });

        builder.Entity<Personagem>(personagem =>
        {
            personagem.ToTable("personagens");
            personagem.HasKey(p => p.Id);
            // Dois caminhos de cascade a partir da campanha (direto e pelo jogador): o
            // PostgreSQL aceita; o SQL Server recusaria.
            personagem.HasOne<Campanha>().WithMany().HasForeignKey(p => p.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            personagem.HasOne<Jogador>().WithMany().HasForeignKey(p => p.JogadorId).OnDelete(DeleteBehavior.Cascade);
            personagem.Property(p => p.Nome).HasMaxLength(Personagem.TamanhoMaximoNome);
            personagem.Property(p => p.Ficha).HasMaxLength(Personagem.TamanhoMaximoFicha);
            personagem.Property(p => p.Historia).HasMaxLength(Personagem.TamanhoMaximoHistoria);
            personagem.Property(p => p.Versao).IsRowVersion();
            personagem.HasIndex(p => new { p.CampanhaId, p.CriadoEm });
            personagem.HasIndex(p => p.JogadorId);
        });

        builder.Entity<RegraDaCasa>(regra =>
        {
            regra.ToTable("regras_da_casa");
            regra.HasKey(r => r.Id);
            regra.HasOne<Usuario>().WithMany().HasForeignKey(r => r.MestreId).OnDelete(DeleteBehavior.Cascade);
            // Opcional: sem campanha, a regra vale para a biblioteca inteira.
            regra.HasOne<Campanha>().WithMany().HasForeignKey(r => r.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            regra.Property(r => r.Texto).HasMaxLength(RegraDaCasa.TamanhoMaximoTexto);
            regra.HasIndex(r => new { r.MestreId, r.CampanhaId });
        });
    }
}
