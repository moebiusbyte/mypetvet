using CadastroAnimal.Modulos.Acesso.Models;
using CadastroAnimal.Modulos.Pets.Models;
using CadastroAnimal.Modulos.Tutela.Models;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Data;

// Todas as tabelas desta aplicação ficam no schema "cadastro_animal" (ADR-001, decisão 4).
public class CadastroAnimalDbContext(DbContextOptions<CadastroAnimalDbContext> options) : DbContext(options)
{
    public const string Schema = "cadastro_animal";

    public DbSet<Pet> Pets => Set<Pet>();
    public DbSet<VinculoTutela> VinculosTutela => Set<VinculoTutela>();
    public DbSet<AutorizacaoAcesso> AutorizacoesAcesso => Set<AutorizacaoAcesso>();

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

        b.Entity<VinculoTutela>(e =>
        {
            e.ToTable("vinculos_tutela");
            e.HasKey(v => v.Id);
            e.Property(v => v.Id).HasColumnName("id");
            e.Property(v => v.PetId).HasColumnName("pet_id");
            e.Property(v => v.TutorId).HasColumnName("tutor_id").HasMaxLength(100).IsRequired();
            e.Property(v => v.Inicio).HasColumnName("inicio");
            e.Property(v => v.Fim).HasColumnName("fim");
            e.HasOne<Pet>().WithMany().HasForeignKey(v => v.PetId);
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
            e.Property(a => a.RevogadaEm).HasColumnName("revogada_em");
            e.HasOne<Pet>().WithMany().HasForeignKey(a => a.PetId);
            e.HasIndex(a => new { a.PetId, a.ClinicaId }).IsUnique().HasFilter("revogada_em IS NULL");
        });
    }
}
