using System.ComponentModel.DataAnnotations;

namespace CadastroAnimal.Modulos.Pets.Contratos;

// Contratos JSON da API: fazem o papel da "View" neste serviço sem telas.

public record CriarPetRequest(
    [Required, StringLength(100, MinimumLength = 1)] string Nome,
    [Required, StringLength(50, MinimumLength = 1)] string Especie,
    [StringLength(100)] string? Raca,
    DateOnly? DataNascimento,
    [StringLength(30)] string? Microchip,
    // Cadastro pelo tutor: clínicas que ele autoriza já na criação.
    List<string>? ClinicasAutorizadas,
    // Cadastro pela clínica: tutor vigente do pet (obrigatório nesse caso, ADR-003).
    Guid? TutorId);

public record PetResponse(
    Guid Id,
    string Nome,
    string Especie,
    string? Raca,
    DateOnly? DataNascimento,
    string? Microchip,
    DateTimeOffset CriadoEm,
    Guid? TutorVigenteId,
    string? TutorVigenteNome);

// Resposta da busca por microchip: só confirma que o pet existe e qual o ID,
// para a clínica pedir autorização ao tutor. Os dados do pet continuam protegidos.
public record PetEncontrado(Guid Id);
