namespace TutorWeb.Areas.Saude.Models;

// Registro de saúde feito pelo tutor (ADR-005, decisão 1): vacina, vermífugo ou medicamento
// dado fora da clínica. As vacinas aplicadas pela clínica ficam no prontuário da Clínica Web.
public class RegistroSaude
{
    public static readonly Dictionary<string, string> Tipos = new()
    {
        ["vacina"] = "Vacina",
        ["vermifugo"] = "Vermífugo",
        ["medicamento"] = "Medicamento",
    };

    public Guid Id { get; set; }
    public Guid PetId { get; set; }          // pertence ao Cadastro Animal: sem chave estrangeira
    public Guid TutorId { get; set; }        // quem registrou
    public string Tipo { get; set; } = "";

    // Item do catálogo da Clínica Web (ADR-005, decisões 4 a 6) e o nome como era no registro.
    public Guid CatalogoItemId { get; set; }
    public string Nome { get; set; } = "";

    public DateOnly Data { get; set; }       // aplicação (vacina, vermífugo) ou início (medicamento)
    public string? Dose { get; set; }        // vermífugo e medicamento
    public string? Frequencia { get; set; }  // medicamento
    public DateOnly? DataFim { get; set; }   // medicamento; vazio = em uso
    public string? Local { get; set; }       // vacina: campanha, pet shop...
    public string? Lote { get; set; }        // vacina
    public DateOnly? ProximaDose { get; set; } // vacina e vermífugo; só informativa (sem lembrete no MVP)
    public string? Observacoes { get; set; }

    // Preenchido quando o tutor adiciona um medicamento a partir da receita (ADR-005, decisão 3).
    public Guid? OrigemAtendimentoId { get; set; }

    public DateTimeOffset CriadoEm { get; set; }
    // Remover não apaga: o registro fica guardado e some das listas.
    public DateTimeOffset? RemovidoEm { get; set; }

    public string TipoRotulo => Tipos.GetValueOrDefault(Tipo, Tipo);
    public bool EmUso(DateOnly hoje) => Tipo == "medicamento" && (DataFim is null || DataFim >= hoje);
}
