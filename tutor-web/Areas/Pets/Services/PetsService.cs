using TutorWeb.Areas.Pets.Models;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Pets.Services;

// Regras do módulo Pets no Tutor. Traduz o formulário para o contrato do
// Cadastro Animal e busca na Clínica Web as clínicas que podem ser autorizadas.
public class PetsService(CadastroAnimalClient cadastro, ClinicaWebClient clinicas)
{
    // Preenche o combo de clínicas. Se a Clínica Web estiver fora, o formulário
    // continua funcionando, só sem poder autorizar uma clínica naquele momento.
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

    // Combo: no máximo uma clínica autorizada na criação (ADR-003, decisão 4).
    public Task<PetResponse> CadastrarAsync(NovoPetViewModel f, Guid tutorId) =>
        cadastro.CriarPetAsync(new CriarPetRequest(
            f.Nome, f.Especie, f.Raca, f.DataNascimento, f.Microchip,
            string.IsNullOrWhiteSpace(f.ClinicaAutorizada) ? [] : [f.ClinicaAutorizada]), tutorId);

    public Task<PetResponse?> ConsultarAsync(Guid id, Guid tutorId) => cadastro.ConsultarPetAsync(id, tutorId);

    public Task<List<PetResponse>> MeusPetsAsync(Guid tutorId) => cadastro.ListarMeusPetsAsync(tutorId);

    // Histórico clínico vindo da Clínica Web (ADR-004). Se ela estiver fora, a página
    // do pet continua abrindo e mostra só o aviso no lugar do histórico.
    public async Task<(List<AtendimentoHistorico> Atendimentos, string? Aviso)> HistoricoAsync(Guid petId, Guid tutorId)
    {
        try
        {
            return (await clinicas.HistoricoAsync(petId, tutorId), null);
        }
        catch (ClinicaWebIndisponivelException e)
        {
            return ([], e.Message);
        }
    }
}
