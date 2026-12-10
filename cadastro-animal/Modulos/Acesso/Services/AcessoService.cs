using CadastroAnimal.Data;
using CadastroAnimal.Modulos.Acesso.Models;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Modulos.Acesso.Services;

// Service público do módulo Acesso: concessões dadas pelo tutor às clínicas.
public class AcessoService(CadastroAnimalDbContext db)
{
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
