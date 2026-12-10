using Microsoft.Extensions.Options;
using TutorWeb.Areas.Pets.Models;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Pets.Services;

// Regras do módulo Pets no Tutor. Traduz o formulário para o contrato do
// Cadastro Animal e busca na Clínica Web as clínicas que podem ser autorizadas.
public class PetsService(CadastroAnimalClient cadastro, ClinicaWebClient clinicas, IOptions<DemoOptions> demo)
{
    private string TutorId => demo.Value.TutorId;

    // Preenche o combo de clínicas. Se a Clínica Web estiver fora, o formulário
    // continua funcionando, só sem poder autorizar clínicas naquele momento.
    public async Task PreencherClinicasAsync(NovoPetViewModel form)
    {
        try
        {
            form.ClinicasDisponiveis = await clinicas.ListarAtivasAsync();
            form.AvisoClinicas = null;
        }
        catch (ClinicaWebIndisponivelException e)
        {
            form.ClinicasDisponiveis = [];
            form.AvisoClinicas = e.Message;
        }
    }

    public Task<PetResponse> CadastrarAsync(NovoPetViewModel f) =>
        cadastro.CriarPetAsync(new CriarPetRequest(
            f.Nome, f.Especie, f.Raca, f.DataNascimento, f.Microchip, f.ClinicasAutorizadas), TutorId);

    public Task<PetResponse?> ConsultarAsync(Guid id) => cadastro.ConsultarPetAsync(id, TutorId);
}
