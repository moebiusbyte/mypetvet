using CadastroAnimal.Data;
using CadastroAnimal.Integracoes.ClinicaWeb;
using CadastroAnimal.Modulos.Acesso.Models;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Modulos.Acesso.Services;

public class ClinicaInvalidaException(string clinicaId)
    : Exception($"Clínica {clinicaId} não existe ou não está ativa.");

// Service público do módulo Acesso: concessões dadas pelo tutor às clínicas.
public class AcessoService(CadastroAnimalDbContext db, ClinicaWebClient clinicas)
{
    // Confere na Clínica Web (dona do cadastro de clínicas, ADR-002) que cada
    // clínica existe e está ativa. Chamar antes de Conceder.
    public async Task ValidarClinicasAsync(IEnumerable<string> clinicaIds)
    {
        foreach (var id in clinicaIds)
        {
            var clinica = await clinicas.ObterAsync(id);
            if (clinica is null || clinica.Situacao != "ativa")
                throw new ClinicaInvalidaException(id);
        }
    }

    // Só adiciona ao contexto; o SaveChanges fica com quem orquestra a operação.
    public void Conceder(Guid petId, string clinicaId, string tutorId, DateTimeOffset agora) =>
        db.AutorizacoesAcesso.Add(new AutorizacaoAcesso
        {
            Id = Guid.CreateVersion7(),
            PetId = petId,
            ClinicaId = clinicaId,
            ConcedidaPor = tutorId,
            ConcedidaEm = agora,
        });

    public Task<bool> ClinicaPodeConsultarAsync(Guid petId, string clinicaId) =>
        db.AutorizacoesAcesso.AnyAsync(a =>
            a.PetId == petId && a.ClinicaId == clinicaId && a.RevogadaEm == null);
}
