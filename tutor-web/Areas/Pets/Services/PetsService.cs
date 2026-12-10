using Microsoft.Extensions.Options;
using TutorWeb.Areas.Pets.Models;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Pets.Services;

// Regras do módulo Pets no Tutor. Hoje só traduz o formulário para o contrato
// do Cadastro Animal; regras do próprio Tutor (lembretes, vacinas) entram aqui depois.
public class PetsService(CadastroAnimalClient cadastro, IOptions<DemoOptions> demo)
{
    private string TutorId => demo.Value.TutorId;

    public IReadOnlyList<ClinicaDemo> ClinicasDisponiveis => demo.Value.Clinicas;

    public Task<PetResponse> CadastrarAsync(NovoPetViewModel f) =>
        cadastro.CriarPetAsync(new CriarPetRequest(
            f.Nome, f.Especie, f.Raca, f.DataNascimento, f.Microchip, f.ClinicasAutorizadas), TutorId);

    public Task<PetResponse?> ConsultarAsync(Guid id) => cadastro.ConsultarPetAsync(id, TutorId);
}
