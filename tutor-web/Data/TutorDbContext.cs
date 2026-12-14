using Microsoft.EntityFrameworkCore;
using TutorWeb.Areas.Saude.Models;

namespace TutorWeb.Data;

// Banco do Tutor Web: todas as tabelas no schema "tutor" (ADR-001, decisão 4).
// Cada Area só escreve nas próprias tabelas.
public class TutorDbContext(DbContextOptions<TutorDbContext> options) : DbContext(options)
{
    public const string Schema = "tutor";

    public DbSet<RegistroSaude> RegistrosSaude => Set<RegistroSaude>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema(Schema);

        b.Entity<RegistroSaude>(e =>
        {
            e.ToTable("registros_saude", t =>
            {
                t.HasCheckConstraint("ck_registros_saude_tipo", "tipo IN ('vacina', 'vermifugo', 'medicamento')");
                t.HasCheckConstraint("ck_registros_saude_fim", "data_fim IS NULL OR data_fim >= data");
            });
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).HasColumnName("id");
            e.Property(r => r.PetId).HasColumnName("pet_id");
            e.Property(r => r.TutorId).HasColumnName("tutor_id");
            e.Property(r => r.Tipo).HasColumnName("tipo").HasMaxLength(15);
            e.Property(r => r.CatalogoItemId).HasColumnName("catalogo_item_id");
            e.Property(r => r.Nome).HasColumnName("nome").HasMaxLength(200);
            e.Property(r => r.Data).HasColumnName("data");
            e.Property(r => r.Dose).HasColumnName("dose").HasMaxLength(100);
            e.Property(r => r.Frequencia).HasColumnName("frequencia").HasMaxLength(100);
            e.Property(r => r.DataFim).HasColumnName("data_fim");
            e.Property(r => r.Local).HasColumnName("local").HasMaxLength(150);
            e.Property(r => r.Lote).HasColumnName("lote").HasMaxLength(50);
            e.Property(r => r.ProximaDose).HasColumnName("proxima_dose");
            e.Property(r => r.Observacoes).HasColumnName("observacoes").HasMaxLength(1000);
            e.Property(r => r.OrigemAtendimentoId).HasColumnName("origem_atendimento_id");
            e.Property(r => r.CriadoEm).HasColumnName("criado_em");
            e.Property(r => r.RemovidoEm).HasColumnName("removido_em");
            e.HasIndex(r => r.PetId);
        });
    }
}
