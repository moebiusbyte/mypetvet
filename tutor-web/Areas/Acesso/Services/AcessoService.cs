using TutorWeb.Areas.Acesso.Models;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Acesso.Services;

// Regras da Area Acesso (ADR-007). Quem decide tudo é o Cadastro Animal, dono das
// autorizações: aqui só se monta a tela e se repassam as ações do tutor vigente.
public class AcessoService(CadastroAnimalClient cadastro, ClinicaWebClient clinicas)
{
    // Marca das autorizações automáticas do ADR-003 (ver PetService no Cadastro Animal).
    private const string ConcessaoAutomatica = "automatica:cadastro-pela-clinica";

    // Null se o pet não existir ou o tutor não for o tutor vigente.
    public async Task<AcessoPetViewModel?> CarregarAsync(Guid petId, Guid tutorId)
    {
        var pet = await cadastro.ConsultarPetAsync(petId, tutorId);
        if (pet is null) return null;

        var autorizacoes = await cadastro.AutorizacoesAsync(petId, tutorId);
        var pedidos = await cadastro.PedidosDoPetAsync(petId, tutorId);

        List<ClinicaResumo> todas = [];
        string? aviso = null;
        try
        {
            todas = await clinicas.ListarTodasAsync();
        }
        catch (ClinicaWebIndisponivelException e)
        {
            aviso = e.Message + " Os nomes das clínicas aparecem como ID e não é possível autorizar uma clínica nova agora.";
        }
        var nomes = todas.ToDictionary(c => c.Id.ToString(), c => c.NomeFantasia);
        string Nome(string id) => nomes.GetValueOrDefault(id, id);

        LinhaAutorizacao Linha(Autorizacao a) => new(
            a.Id, Nome(a.ClinicaId),
            a.ConcedidaPor == ConcessaoAutomatica ? "A clínica cadastrou o pet" : a.ConcedidaPor == tutorId.ToString() ? "Você" : "Outro tutor ou teste",
            a.ConcedidaEm, a.ExpiraEm, a.RevogadaEm ?? (a.Situacao == "vencida" ? a.ExpiraEm : null), a.Situacao);
        LinhaPedido LinhaP(PedidoAcesso p) => new(p.Id, Nome(p.ClinicaId), p.PedidoEm, p.Situacao, p.RespondidoEm);

        var vigentes = autorizacoes.Where(a => a.Situacao == "vigente").ToList();
        var comAcesso = vigentes.Select(a => a.ClinicaId).ToHashSet();
        return new AcessoPetViewModel
        {
            PetId = petId,
            PetNome = pet.Nome,
            Pendentes = pedidos.Where(p => p.Situacao == "pendente").Select(LinhaP).ToList(),
            PedidosRespondidos = pedidos.Where(p => p.Situacao != "pendente").Select(LinhaP).ToList(),
            Vigentes = vigentes.Select(Linha).ToList(),
            Encerradas = autorizacoes.Where(a => a.Situacao != "vigente").Select(Linha).ToList(),
            ClinicasParaAutorizar = todas
                .Where(c => c.Situacao == "ativa")
                .OrderBy(c => comAcesso.Contains(c.Id.ToString())).ThenBy(c => c.NomeFantasia).ToList(),
            ComAcesso = comAcesso,
            AvisoClinicas = aviso,
        };
    }

    public Task AutorizarAsync(Guid petId, string clinicaId, int? prazoDias, Guid tutorId) =>
        cadastro.AutorizarAsync(petId, clinicaId, prazoDias, tutorId);

    public Task RevogarAsync(Guid petId, Guid autorizacaoId, Guid tutorId) =>
        cadastro.RevogarAsync(petId, autorizacaoId, tutorId);

    public Task AprovarAsync(Guid petId, Guid pedidoId, int? prazoDias, Guid tutorId) =>
        cadastro.AprovarAsync(petId, pedidoId, prazoDias, tutorId);

    public Task RecusarAsync(Guid petId, Guid pedidoId, Guid tutorId) =>
        cadastro.RecusarAsync(petId, pedidoId, tutorId);

    // Quantos pedidos pendentes cada pet tem (aviso na lista de pets e na página do pet).
    // Se o Cadastro Animal falhar aqui, a página continua sem o aviso.
    public async Task<Dictionary<Guid, int>> PendentesPorPetAsync(Guid tutorId)
    {
        try
        {
            return (await cadastro.PedidosPendentesAsync(tutorId))
                .GroupBy(p => p.PetId).ToDictionary(g => g.Key, g => g.Count());
        }
        catch (CadastroAnimalException)
        {
            return [];
        }
    }
}
