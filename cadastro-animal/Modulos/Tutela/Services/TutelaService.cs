using CadastroAnimal.Data;
using CadastroAnimal.Modulos.Tutela.Models;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Modulos.Tutela.Services;

// Service público do módulo Tutela. Outros módulos usam estes métodos, nunca a tabela direto.
public class TutelaService(CadastroAnimalDbContext db)
{
    // Só adiciona ao contexto; quem orquestra a operação chama SaveChanges uma vez,
    // para que pet + vínculo + autorização sejam gravados juntos (atomicidade).
    public void IniciarVinculo(Guid petId, Guid tutorId, DateTimeOffset agora) =>
        db.VinculosTutela.Add(new VinculoTutela
        {
            Id = Guid.CreateVersion7(),
            PetId = petId,
            TutorId = tutorId,
            Inicio = agora,
        });

    public Task<Guid?> TutorVigenteAsync(Guid petId) =>
        db.VinculosTutela
            .Where(v => v.PetId == petId && v.Fim == null)
            .Select(v => (Guid?)v.TutorId)
            .SingleOrDefaultAsync();

    // Pets dos quais o tutor é o tutor vigente.
    public Task<List<Guid>> PetsDoTutorAsync(Guid tutorId) =>
        db.VinculosTutela
            .Where(v => v.TutorId == tutorId && v.Fim == null)
            .Select(v => v.PetId)
            .ToListAsync();
}
