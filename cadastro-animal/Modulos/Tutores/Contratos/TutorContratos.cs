using System.ComponentModel.DataAnnotations;

namespace CadastroAnimal.Modulos.Tutores.Contratos;

public record CriarTutorRequest(
    [Required, StringLength(150, MinimumLength = 1)] string Nome,
    [Required] string Cpf,
    [StringLength(20)] string? Telefone,
    [StringLength(200)] string? Email);

// Resposta mínima: a clínica precisa do id e do nome para seguir com o cadastro do pet.
public record TutorResumo(Guid Id, string Nome);

// Resultado de "cadastrar ou reutilizar": Criado = false quando o CPF já existia.
public record TutorCadastroResponse(Guid Id, string Nome, bool Criado);
