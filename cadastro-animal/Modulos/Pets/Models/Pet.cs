namespace CadastroAnimal.Modulos.Pets.Models;

// Identidade canônica do animal. O Id interno MyPetVet não depende de nome,
// tutor ou clínica; o microchip é o identificador externo quando existir.
public class Pet
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = "";
    public string Especie { get; set; } = "";
    public string? Raca { get; set; }
    public DateOnly? DataNascimento { get; set; }
    public string? Microchip { get; set; }
    public DateTimeOffset CriadoEm { get; set; }

    // Quem originou o cadastro: "tutor" ou "clinica" (o tutor é o responsável primário).
    public string OrigemTipo { get; set; } = "";
    public string OrigemId { get; set; } = "";
}
