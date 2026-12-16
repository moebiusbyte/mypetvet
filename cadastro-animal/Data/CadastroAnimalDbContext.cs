using CadastroAnimal.Modulos.Acesso.Models;
using CadastroAnimal.Modulos.Pets.Models;
using CadastroAnimal.Modulos.Tutela.Models;
using CadastroAnimal.Modulos.Tutores.Models;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Data;

// Todas as tabelas desta aplicação ficam no schema "cadastro_animal" (ADR-001, decisão 4).
public class CadastroAnimalDbContext(DbContextOptions<CadastroAnimalDbContext> options) : DbContext(options)
{
    public const string Schema = "cadastro_animal";

    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<Tutor> Tutores => Set<Tutor>();
    public DbSet<VinculoTutela> VinculosTutela => Set<VinculoTutela>();
    public DbSet<AutorizacaoAcesso> AutorizacoesAcesso => Set<AutorizacaoAcesso>();
    public DbSet<PedidoAcesso> PedidosAcesso => Set<PedidoAcesso>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<Pet>(e =>
        {
            e.ToTable("pets");
            e.HasKey(p => p.Id);
            e.Property(p => p.Id).HasColumnName("id");
            e.Property(p => p.Nome).HasColumnName("nome").HasMaxLength(100).IsRequired();
            e.Property(p => p.Especie).HasColumnName("especie").HasMaxLength(50).IsRequired();
            e.Property(p => p.Raca).HasColumnName("raca").HasMaxLength(100);
            e.Property(p => p.DataNascimento).HasColumnName("data_nascimento");
            e.Property(p => p.Microchip).HasColumnName("microchip").HasMaxLength(30);
            e.Property(p => p.CriadoEm).HasColumnName("criado_em");
            e.Property(p => p.OrigemTipo).HasColumnName("origem_tipo").HasMaxLength(20).IsRequired();
            e.Property(p => p.OrigemId).HasColumnName("origem_id").HasMaxLength(100).IsRequired();
            // Um microchip identifica no máximo um pet; pets sem chip ficam de fora do índice.
            e.HasIndex(p => p.Microchip).IsUnique().HasFilter("microchip IS NOT NULL");
        });

        b.Entity<Tutor>(e =>
        {
            e.ToTable("tutores");
            e.HasKey(t => t.Id);
            e.Property(t => t.Id).HasColumnName("id");
            e.Property(t => t.Nome).HasColumnName("nome").HasMaxLength(150).IsRequired();
            e.Property(t => t.Cpf).HasColumnName("cpf").HasMaxLength(11).IsRequired();
            e.Property(t => t.Telefone).HasColumnName("telefone").HasMaxLength(11);
            e.Property(t => t.Email).HasColumnName("email").HasMaxLength(200);
            e.Property(t => t.CriadoEm).HasColumnName("criado_em");
            e.Property(t => t.OrigemTipo).HasColumnName("origem_tipo").HasMaxLength(20).IsRequired();
            e.Property(t => t.OrigemId).HasColumnName("origem_id").HasMaxLength(100).IsRequired();
            e.HasIndex(t => t.Cpf).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("ck_tutores_contato", "telefone IS NOT NULL OR email IS NOT NULL"));
        });

        b.Entity<VinculoTutela>(e =>
        {
            e.ToTable("vinculos_tutela");
            e.HasKey(v => v.Id);
            e.Property(v => v.Id).HasColumnName("id");
            e.Property(v => v.PetId).HasColumnName("pet_id");
            e.Property(v => v.TutorId).HasColumnName("tutor_id");
            e.Property(v => v.Inicio).HasColumnName("inicio");
            e.Property(v => v.Fim).HasColumnName("fim");
            e.HasOne<Pet>().WithMany().HasForeignKey(v => v.PetId);
            // Restrict: excluir um tutor nunca apaga o histórico de tutela.
            e.HasOne<Tutor>().WithMany().HasForeignKey(v => v.TutorId).OnDelete(DeleteBehavior.Restrict);
            // Regra "um tutor vigente por pet" garantida também pelo banco.
            e.HasIndex(v => v.PetId).IsUnique().HasFilter("fim IS NULL");
        });

        b.Entity<AutorizacaoAcesso>(e =>
        {
            e.ToTable("autorizacoes_acesso");
            e.HasKey(a => a.Id);
            e.Property(a => a.Id).HasColumnName("id");
            e.Property(a => a.PetId).HasColumnName("pet_id");
            e.Property(a => a.ClinicaId).HasColumnName("clinica_id").HasMaxLength(100).IsRequired();
            e.Property(a => a.ConcedidaPor).HasColumnName("concedida_por").HasMaxLength(100).IsRequired();
            e.Property(a => a.ConcedidaEm).HasColumnName("concedida_em");
            e.Property(a => a.ExpiraEm).HasColumnName("expira_em");
            e.Property(a => a.RevogadaEm).HasColumnName("revogada_em");
            e.Property(a => a.RevogadaPor).HasColumnName("revogada_por").HasMaxLength(100);
            e.HasOne<Pet>().WithMany().HasForeignKey(a => a.PetId);
            // Uma autorização não encerrada por clínica e pet. A vencida continua aberta até
            // o tutor autorizar de novo, quando é encerrada com revogada_em = expira_em.
            e.HasIndex(a => new { a.PetId, a.ClinicaId }).IsUnique().HasFilter("revogada_em IS NULL");
            e.ToTable(t => t.HasCheckConstraint("ck_autorizacoes_revogacao",
                "(revogada_em IS NULL) = (revogada_por IS NULL)"));
        });

        // Pedidos de acesso das clínicas ao tutor (ADR-007).
        b.Entity<PedidoAcesso>(e =>
        {
            e.ToTable("pedidos_acesso");
            e.HasKey(p => p.Id);
            e.Property(p => p.Id).HasColumnName("id");
            e.Property(p => p.PetId).HasColumnName("pet_id");
            e.Property(p => p.ClinicaId).HasColumnName("clinica_id").HasMaxLength(100).IsRequired();
            e.Property(p => p.PedidoEm).HasColumnName("pedido_em");
            e.Property(p => p.Situacao).HasColumnName("situacao").HasMaxLength(20).IsRequired();
            e.Property(p => p.RespondidoEm).HasColumnName("respondido_em");
            e.Property(p => p.RespondidoPor).HasColumnName("respondido_por").HasMaxLength(100);
            e.HasOne<Pet>().WithMany().HasForeignKey(p => p.PetId).OnDelete(DeleteBehavior.Restrict);
            // Só um pedido pendente por clínica e pet.
            e.HasIndex(p => new { p.PetId, p.ClinicaId }).IsUnique().HasFilter("situacao = 'pendente'");
            e.HasIndex(p => p.ClinicaId);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_pedidos_acesso_situacao",
                    "situacao IN ('pendente', 'aprovado', 'recusado', 'cancelado')");
                t.HasCheckConstraint("ck_pedidos_acesso_resposta",
                    "(situacao = 'pendente') = (respondido_em IS NULL)");
            });
        });
    }
}
