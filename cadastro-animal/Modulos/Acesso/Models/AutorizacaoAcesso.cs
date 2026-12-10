namespace CadastroAnimal.Modulos.Acesso.Models;

// Concessão de acesso de uma clínica ao cadastro de um pet, dada pelo tutor.
// Vigente = RevogadaEm nulo. Revogar preenche a data, não apaga a linha.
public class AutorizacaoAcesso
{
    public Guid Id { get; set; }
    public Guid PetId { get; set; }
    public string ClinicaId { get; set; } = "";
    public string ConcedidaPor { get; set; } = "";
    public DateTimeOffset ConcedidaEm { get; set; }
    public DateTimeOffset? RevogadaEm { get; set; }
}
