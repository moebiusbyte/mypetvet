namespace CadastroAnimal.Modulos.Tutores.Models;

// Cadastro do tutor (ADR-003). A clínica pode cadastrar; o tutor pode atualizar seus dados depois.
public class Tutor
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = "";
    public string Cpf { get; set; } = "";          // só dígitos, único
    public string? Telefone { get; set; }           // só dígitos
    public string? Email { get; set; }
    public DateTimeOffset CriadoEm { get; set; }

    // Quem originou o cadastro: "tutor" ou "clinica", e o id de quem fez.
    public string OrigemTipo { get; set; } = "";
    public string OrigemId { get; set; } = "";
}
