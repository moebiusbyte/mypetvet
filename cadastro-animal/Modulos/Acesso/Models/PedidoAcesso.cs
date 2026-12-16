namespace CadastroAnimal.Modulos.Acesso.Models;

// Pedido de acesso feito pela clínica ao tutor (ADR-007, decisão 1).
// Nunca é apagado: aprovar, recusar ou cancelar só muda a situação e preenche a resposta.
public class PedidoAcesso
{
    public const string Pendente = "pendente";
    public const string Aprovado = "aprovado";
    public const string Recusado = "recusado";
    public const string Cancelado = "cancelado";

    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public string ClinicaId { get; set; } = "";
    public DateTimeOffset PedidoEm { get; set; }
    public string Situacao { get; set; } = Pendente;
    public DateTimeOffset? RespondidoEm { get; set; }
    // ID do tutor que aprovou ou recusou, ou da clínica que cancelou.
    public string? RespondidoPor { get; set; }
}
