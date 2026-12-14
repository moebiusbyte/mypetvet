using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Saude.Models;

// Uma linha da carteira de saúde: registro do tutor ou vacina aplicada pela clínica.
public record LinhaSaude(
    DateOnly Data, string Nome, string Origem, bool DaClinica, string? Detalhe, DateOnly? ProximaDose,
    Guid? RegistroId, bool PodeRemover);

// Uma das tabelas da página Saúde (partial _TabelaSaude).
public record TabelaSaude(Guid PetId, string Id, string Titulo, List<LinhaSaude> Linhas, bool ComProximaDose, string Vazio);

// Página "Saúde" do pet: as duas origens juntas (ADR-005, decisão 1).
public class SaudePetViewModel
{
    public Guid PetId { get; init; }
    public string PetNome { get; init; } = "";
    public List<LinhaSaude> Vacinas { get; init; } = [];
    public List<LinhaSaude> Vermifugos { get; init; } = [];
    public List<LinhaSaude> MedicamentosEmUso { get; init; } = [];
    public List<LinhaSaude> MedicamentosAnteriores { get; init; } = [];
    public string? AvisoClinica { get; init; }   // Clínica Web fora: só os registros do tutor aparecem
}

// Formulário "Registrar vacina / vermífugo / medicamento".
public class NovoRegistroViewModel
{
    public string Tipo { get; set; } = "vacina";

    [Display(Name = "Item do catálogo")]
    public Guid? CatalogoItemId { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? Data { get; set; }

    [StringLength(100)] public string? Dose { get; set; }
    [StringLength(100), Display(Name = "Frequência")] public string? Frequencia { get; set; }
    [DataType(DataType.Date), Display(Name = "Data de fim")] public DateOnly? DataFim { get; set; }
    [StringLength(150)] public string? Local { get; set; }
    [StringLength(50)] public string? Lote { get; set; }
    [DataType(DataType.Date), Display(Name = "Próxima dose")] public DateOnly? ProximaDose { get; set; }
    [StringLength(1000), Display(Name = "Observações")] public string? Observacoes { get; set; }

    // Vindo de "Adicionar aos meus medicamentos" na receita (ADR-005, decisão 3).
    public Guid? OrigemAtendimentoId { get; set; }

    [BindNever] public string PetNome { get; set; } = "";
    [BindNever] public List<ItemCatalogo> Opcoes { get; set; } = [];
    [BindNever] public string? AvisoCatalogo { get; set; }

    public string TipoRotulo => RegistroSaude.Tipos.GetValueOrDefault(Tipo, Tipo);
}

// Contrato JSON de GET /api/pets/{id}/registros-saude, lido pela Clínica Web.
public record RegistroSaudeResumo(
    Guid Id, string Tipo, Guid CatalogoItemId, string Nome, DateOnly Data, string? Dose, string? Frequencia,
    DateOnly? DataFim, string? Local, string? Lote, DateOnly? ProximaDose, string? Observacoes,
    DateTimeOffset CriadoEm);
