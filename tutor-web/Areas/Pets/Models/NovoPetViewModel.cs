using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Pets.Models;

// Dados do formulário "Cadastrar pet".
public class NovoPetViewModel
{
    [Required(ErrorMessage = "Informe o nome."), StringLength(100)]
    public string Nome { get; set; } = "";

    [Required(ErrorMessage = "Informe a espécie."), StringLength(50)]
    public string Especie { get; set; } = "";

    [StringLength(100)]
    public string? Raca { get; set; }

    [Display(Name = "Data de nascimento"), DataType(DataType.Date)]
    public DateOnly? DataNascimento { get; set; }

    [StringLength(30)]
    public string? Microchip { get; set; }

    // Combo com uma clínica (ADR-003, decisão 4). Vazio = nenhuma.
    [Display(Name = "Clínica autorizada a consultar")]
    public string? ClinicaAutorizada { get; set; }

    // Preenchidos pelo service a partir da Clínica Web (não vêm do formulário).
    [BindNever]
    public List<ClinicaResumo> ClinicasDisponiveis { get; set; } = [];

    [BindNever]
    public string? AvisoClinicas { get; set; }
}
