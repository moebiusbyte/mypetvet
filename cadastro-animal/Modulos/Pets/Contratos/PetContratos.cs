using System.ComponentModel.DataAnnotations;

namespace CadastroAnimal.Modulos.Pets.Contratos;

// Contratos JSON da API: fazem o papel da "View" neste serviço sem telas.

public record CriarPetRequest(
    [Required, StringLength(100, MinimumLength = 1)] string Nome,
    [Required, StringLength(50, MinimumLength = 1)] string Especie,
    [StringLength(100)] string? Raca,
    DateOnly? DataNascimento,
    [StringLength(30)] string? Microchip,
    // Clínicas que o tutor autoriza a consultar o cadastro já na criação.
    List<string>? ClinicasAutorizadas);

public record PetResponse(
    Guid Id,
    string Nome,
    string Especie,
    string? Raca,
    DateOnly? DataNascimento,
    string? Microchip,
    DateTimeOffset CriadoEm,
    string? TutorVigenteId);
