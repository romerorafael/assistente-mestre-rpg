using AssistenteMestre.Api.Features.Biblioteca;
using AssistenteMestre.Api.Features.Campanhas;
using AssistenteMestre.Api.Features.Contas;
using AssistenteMestre.Api.Features.Preparacao;
using AssistenteMestre.Api.Features.RegrasDaCasa;
using AssistenteMestre.Api.Features.Sessoes;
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
    public DbSet<ElementoDaHistoria> ElementosDaHistoria => Set<ElementoDaHistoria>();
    public DbSet<Conversa> Conversas => Set<Conversa>();
    public DbSet<MensagemDaConversa> Mensagens => Set<MensagemDaConversa>();
    public DbSet<FonteDaMensagem> FontesDasMensagens => Set<FonteDaMensagem>();
    public DbSet<Proposta> Propostas => Set<Proposta>();
    public DbSet<Sessao> Sessoes => Set<Sessao>();
    public DbSet<PresencaNaSessao> PresencasNasSessoes => Set<PresencaNaSessao>();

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
            livro.Property(l => l.AvisoDoOcr).HasMaxLength(Livro.TamanhoMaximoErro);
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

        builder.Entity<ElementoDaHistoria>(elemento =>
        {
            elemento.ToTable("elementos_da_historia");
            elemento.HasKey(e => e.Id);
            elemento.HasOne<Campanha>().WithMany().HasForeignKey(e => e.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            elemento.Property(e => e.Nome).HasMaxLength(ElementoDaHistoria.TamanhoMaximoNome);
            elemento.Property(e => e.Descricao).HasMaxLength(ElementoDaHistoria.TamanhoMaximoDescricao);
            elemento.Property(e => e.Ficha).HasMaxLength(ElementoDaHistoria.TamanhoMaximoFicha);
            // Texto, como a situação do livro: legível no banco e imune a reordenar o enum.
            elemento.Property(e => e.Tipo).HasConversion<string>().HasMaxLength(20);
            elemento.Property(e => e.Situacao).HasConversion<string>().HasMaxLength(20);
            elemento.Property(e => e.Versao).IsRowVersion();
            elemento.HasIndex(e => e.CampanhaId);
        });

        builder.Entity<Sessao>(sessao =>
        {
            sessao.ToTable("sessoes");
            sessao.HasKey(s => s.Id);
            sessao.HasOne<Campanha>().WithMany().HasForeignKey(s => s.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            sessao.Property(s => s.Plano).HasMaxLength(Sessao.TamanhoMaximoPlano);
            sessao.Property(s => s.Resumo).HasMaxLength(Sessao.TamanhoMaximoResumo);
            sessao.Property(s => s.Versao).IsRowVersion();
            sessao.HasIndex(s => new { s.CampanhaId, s.Data });
        });

        builder.Entity<PresencaNaSessao>(presenca =>
        {
            presenca.ToTable("presencas_nas_sessoes");
            presenca.HasKey(p => new { p.SessaoId, p.PersonagemId });
            presenca.HasOne<Sessao>().WithMany().HasForeignKey(p => p.SessaoId).OnDelete(DeleteBehavior.Cascade);
            // Excluir o personagem tira-o das sessões; a sessão continua.
            presenca.HasOne<Personagem>().WithMany().HasForeignKey(p => p.PersonagemId).OnDelete(DeleteBehavior.Cascade);
            presenca.HasIndex(p => p.PersonagemId);
        });

        builder.Entity<Conversa>(conversa =>
        {
            conversa.ToTable("conversas");
            conversa.HasKey(c => c.Id);
            conversa.HasOne<Campanha>().WithMany().HasForeignKey(c => c.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            conversa.Property(c => c.Titulo).HasMaxLength(Conversa.TamanhoMaximoTitulo);
            // Texto, como o tipo do elemento. As conversas que já existiam viram de preparação na migration.
            conversa.Property(c => c.Modo).HasConversion<string>().HasMaxLength(20);
            // Excluir a sessão exclui a conversa da Mesa dela, com as mensagens.
            conversa.HasOne<Sessao>().WithMany().HasForeignKey(c => c.SessaoId).OnDelete(DeleteBehavior.Cascade);
            conversa.HasIndex(c => c.SessaoId).IsUnique();
            conversa.HasIndex(c => new { c.CampanhaId, c.AtualizadaEm });
        });

        builder.Entity<MensagemDaConversa>(mensagem =>
        {
            mensagem.ToTable("mensagens");
            mensagem.HasKey(m => m.Id);
            mensagem.HasOne<Conversa>().WithMany().HasForeignKey(m => m.ConversaId).OnDelete(DeleteBehavior.Cascade);
            mensagem.Property(m => m.Texto).HasMaxLength(MensagemDaConversa.TamanhoMaximoTexto);
            mensagem.Property(m => m.Opcoes).HasColumnType("jsonb");
            // O detalhe sai junto com as opções de onde veio.
            mensagem.HasOne<MensagemDaConversa>().WithMany().HasForeignKey(m => m.DetalheDe).OnDelete(DeleteBehavior.Cascade);
            mensagem.Property(m => m.Papel).HasConversion<string>().HasMaxLength(20);
            mensagem.Property(m => m.Situacao).HasConversion<string>().HasMaxLength(20);
            // O id é UUID v7 (ordenado pelo tempo): a ordem da conversa sai do índice.
            mensagem.HasIndex(m => new { m.ConversaId, m.Id });
        });

        builder.Entity<FonteDaMensagem>(fonte =>
        {
            fonte.ToTable("fontes_das_mensagens");
            fonte.HasKey(f => new { f.MensagemId, f.Numero });
            fonte.HasOne<MensagemDaConversa>().WithMany().HasForeignKey(f => f.MensagemId).OnDelete(DeleteBehavior.Cascade);
            // Excluir o livro mantém a citação (título e página copiados) sem o texto: regra 12.
            fonte.HasOne<Livro>().WithMany().HasForeignKey(f => f.LivroId).OnDelete(DeleteBehavior.SetNull);
            fonte.Property(f => f.Livro).HasMaxLength(Livro.TamanhoMaximoTitulo);
            fonte.Property(f => f.PaginaImpressa).HasMaxLength(PaginaDoLivro.TamanhoMaximoNumeroImpresso);
            fonte.HasIndex(f => f.LivroId);
        });

        builder.Entity<Proposta>(proposta =>
        {
            proposta.ToTable("propostas");
            proposta.HasKey(p => p.Id);
            proposta.HasOne<Campanha>().WithMany().HasForeignKey(p => p.CampanhaId).OnDelete(DeleteBehavior.Cascade);
            // Excluir a conversa ou o elemento criado não apaga a proposta: ela é o registro da decisão.
            proposta.HasOne<Conversa>().WithMany().HasForeignKey(p => p.ConversaId).OnDelete(DeleteBehavior.SetNull);
            proposta.HasOne<ElementoDaHistoria>().WithMany().HasForeignKey(p => p.ElementoId).OnDelete(DeleteBehavior.SetNull);
            proposta.HasOne<Sessao>().WithMany().HasForeignKey(p => p.SessaoId).OnDelete(DeleteBehavior.SetNull);
            proposta.Ignore(p => p.CriaElemento);
            proposta.Ignore(p => p.AlteraElemento);
            proposta.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(30);
            proposta.Property(p => p.TipoDoElemento).HasConversion<string>().HasMaxLength(20);
            proposta.Property(p => p.Situacao).HasConversion<string>().HasMaxLength(20);
            proposta.Property(p => p.Nome).HasMaxLength(Proposta.TamanhoMaximoNome);
            proposta.Property(p => p.Texto).HasMaxLength(Proposta.TamanhoMaximoTexto);
            proposta.Property(p => p.Versao).IsRowVersion();
            proposta.HasIndex(p => new { p.CampanhaId, p.Situacao });
            proposta.HasIndex(p => p.ConversaId);
            proposta.HasIndex(p => p.SessaoId);
            proposta.HasIndex(p => p.ElementoId);
        });
    }
}
