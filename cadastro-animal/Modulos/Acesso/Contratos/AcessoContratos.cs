using System.ComponentModel.DataAnnotations;

namespace CadastroAnimal.Modulos.Acesso.Contratos;

// Contratos JSON do módulo Acesso (ADR-007).

// PrazoDias: nulo (sem prazo), 7, 30 ou 90.
public record ConcederRequest([Required, StringLength(100, MinimumLength = 1)] string ClinicaId, int? PrazoDias);

public record AprovarPedidoRequest(int? PrazoDias);

// Situacao: vigente, vencida, revogada ou renovada (substituída por uma nova autorização).
public record AutorizacaoResponse(
    Guid Id, Guid PetId, string ClinicaId, string ConcedidaPor, DateTimeOffset ConcedidaEm,
    DateTimeOffset? ExpiraEm, DateTimeOffset? RevogadaEm, string? RevogadaPor, string Situacao);

// Situacao: pendente, aprovado, recusado ou cancelado.
public record PedidoResponse(
    Guid Id, Guid PetId, string ClinicaId, DateTimeOffset PedidoEm, string Situacao,
    DateTimeOffset? RespondidoEm, string? RespondidoPor);
