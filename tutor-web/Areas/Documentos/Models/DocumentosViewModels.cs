using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace TutorWeb.Areas.Documentos.Models;

// Uma linha da lista: documento do tutor ou de uma clínica (ADR-006, decisão 1).
public record LinhaDocumento(
    Guid Id, DateOnly Data, string Tipo, string Descricao, string NomeArquivo, int Tamanho,
    bool DaClinica, string Origem, bool Compartilhado, bool PodeAlterar)
{
    public string TipoRotulo => DocumentoTutor.Tipos.GetValueOrDefault(Tipo, Tipo);
    public string TamanhoRotulo => $"{Math.Max(1, (int)Math.Round(Tamanho / 1024.0))} KB";
}

public class DocumentosPetViewModel
{
    public Guid PetId { get; init; }
    public string PetNome { get; init; } = "";
    public List<LinhaDocumento> DoTutor { get; init; } = [];
    public List<LinhaDocumento> DasClinicas { get; init; } = [];
    public string? AvisoClinica { get; init; }   // Clínica Web fora: só os documentos do tutor aparecem
}

public class NovoDocumentoViewModel
{
    [Required(ErrorMessage = "Escolha o tipo do documento.")]
    public string? Tipo { get; set; }

    [DataType(DataType.Date)]
    public DateOnly? Data { get; set; }

    [Display(Name = "Descrição"), StringLength(300, ErrorMessage = "Descrição com até 300 caracteres.")]
    public string? Descricao { get; set; }

    public IFormFile? Arquivo { get; set; }

    [Display(Name = "Compartilhar com as clínicas autorizadas")]
    public bool Compartilhado { get; set; }

    [BindNever] public string PetNome { get; set; } = "";
}

// Contrato JSON de GET /api/pets/{id}/documentos, lido pela Clínica Web: só os compartilhados.
public record DocumentoCompartilhado(
    Guid Id, string Tipo, DateOnly Data, string Descricao, string NomeArquivo, string ContentType, int Tamanho,
    DateTimeOffset CriadoEm);
