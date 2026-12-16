namespace CadastroAnimal.Modulos.Acesso.Models;

// Concessão de acesso de uma clínica ao cadastro de um pet, dada pelo tutor.
// Vigente = RevogadaEm nulo e (ExpiraEm nulo ou no futuro). Revogar preenche a data, não apaga a linha.
public class AutorizacaoAcesso
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public string ClinicaId { get; set; } = "";
    public string ConcedidaPor { get; set; } = "";
    public DateTimeOffset ConcedidaEm { get; set; }
    // Prazo opcional escolhido pelo tutor (ADR-007, decisão 2). Nulo = sem prazo.
    public DateTimeOffset? ExpiraEm { get; set; }
    public DateTimeOffset? RevogadaEm { get; set; }
    // Quem ou o que encerrou: o ID do tutor, "renovacao" (o tutor autorizou de novo)
    // ou "vencimento" (estava vencida quando o tutor autorizou de novo).
    public string? RevogadaPor { get; set; }

    public const string EncerradaPorRenovacao = "renovacao";
    public const string EncerradaPorVencimento = "vencimento";

    public bool VigenteEm(DateTimeOffset agora) => RevogadaEm is null && (ExpiraEm is null || ExpiraEm > agora);

    public string SituacaoEm(DateTimeOffset agora) =>
        RevogadaEm is not null ? RevogadaPor switch
        {
            EncerradaPorVencimento => "vencida",
            EncerradaPorRenovacao => "renovada",
            _ => "revogada",
        }
        : ExpiraEm is not null && ExpiraEm <= agora ? "vencida"
        : "vigente";
}
