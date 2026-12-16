using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Acesso.Models;

// Telas de "Clínicas com acesso" (ADR-007).

public record LinhaAutorizacao(
    Guid Id, string ClinicaNome, string Origem, DateTimeOffset ConcedidaEm, DateTimeOffset? ExpiraEm,
    DateTimeOffset? EncerradaEm, string Situacao)
{
    public string SituacaoRotulo => Situacao switch
    {
        "vigente" => "Vigente",
        "vencida" => "Vencida",
        "renovada" => "Renovada",
        _ => "Revogada",
    };
}

public record LinhaPedido(Guid Id, string ClinicaNome, DateTimeOffset PedidoEm, string Situacao, DateTimeOffset? RespondidoEm)
{
    public string SituacaoRotulo => Situacao switch
    {
        "pendente" => "Aguardando você",
        "aprovado" => "Aprovado",
        "recusado" => "Recusado",
        _ => "Cancelado pela clínica",
    };
}

public class AcessoPetViewModel
{
    public Guid PetId { get; init; }
    public string PetNome { get; init; } = "";
    public List<LinhaPedido> Pendentes { get; init; } = [];
    public List<LinhaAutorizacao> Vigentes { get; init; } = [];
    // Vencidas, revogadas, renovadas e pedidos já respondidos: o histórico do acesso.
    public List<LinhaAutorizacao> Encerradas { get; init; } = [];
    public List<LinhaPedido> PedidosRespondidos { get; init; } = [];
    // Clínicas ativas. As que já têm acesso podem ser autorizadas de novo (renovação).
    public List<ClinicaResumo> ClinicasParaAutorizar { get; init; } = [];
    public HashSet<string> ComAcesso { get; init; } = [];
    // Clínica Web fora: os nomes aparecem como ID e não dá para escolher uma clínica nova.
    public string? AvisoClinicas { get; init; }

    // Prazos do ADR-007, decisão 2.
    public static readonly (int? Dias, string Rotulo)[] Prazos =
        [(null, "Sem prazo"), (7, "7 dias"), (30, "30 dias"), (90, "90 dias")];
}
