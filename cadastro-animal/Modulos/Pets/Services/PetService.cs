using CadastroAnimal.Core;
using CadastroAnimal.Data;
using CadastroAnimal.Modulos.Acesso.Services;
using CadastroAnimal.Modulos.Pets.Contratos;
using CadastroAnimal.Modulos.Pets.Models;
using CadastroAnimal.Modulos.Tutela.Services;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Modulos.Pets.Services;

public abstract record ResultadoConsulta
{
    public record Ok(PetResponse Pet) : ResultadoConsulta;
    public record NaoEncontrado : ResultadoConsulta;
    public record Negado : ResultadoConsulta;
}

public class MicrochipDuplicadoException(string microchip)
    : Exception($"Já existe um pet com o microchip {microchip}.");

// Regras de negócio do cadastro. Fala com Tutela e Acesso só pelos services deles.
public class PetService(CadastroAnimalDbContext db, TutelaService tutela, AcessoService acesso, TimeProvider relogio)
{
    // Cadastro feito pelo tutor: cria o pet, o vínculo de tutela vigente e as
    // autorizações pedidas, tudo numa única gravação.
    public async Task<PetResponse> CriarPeloTutorAsync(CriarPetRequest req, Ator tutor)
    {
        var microchip = string.IsNullOrWhiteSpace(req.Microchip) ? null : req.Microchip.Trim();
        if (microchip is not null && await db.Pets.AnyAsync(p => p.Microchip == microchip))
            throw new MicrochipDuplicadoException(microchip);

        var clinicasAutorizadas = (req.ClinicasAutorizadas ?? [])
            .Select(c => c.Trim()).Where(c => c != "").Distinct().ToList();
        // Valida antes de gravar qualquer coisa: se uma clínica falhar, nada é criado.
        await acesso.ValidarClinicasAsync(clinicasAutorizadas);

        var agora = relogio.GetUtcNow();
        var pet = new Pet
        {
            Id = Guid.CreateVersion7(),
            Nome = req.Nome.Trim(),
            Especie = req.Especie.Trim(),
            Raca = string.IsNullOrWhiteSpace(req.Raca) ? null : req.Raca.Trim(),
            DataNascimento = req.DataNascimento,
            Microchip = microchip,
            CriadoEm = agora,
            OrigemTipo = Ator.Tutor,
            OrigemId = tutor.Id,
        };
        db.Pets.Add(pet);
        tutela.IniciarVinculo(pet.Id, tutor.Id, agora);
        foreach (var clinicaId in clinicasAutorizadas)
            acesso.Conceder(pet.Id, clinicaId, tutor.Id, agora);

        await db.SaveChangesAsync();
        return ParaResposta(pet, tutor.Id);
    }

    // Consulta: o tutor vigente sempre vê; a clínica só com autorização vigente.
    public async Task<ResultadoConsulta> ConsultarAsync(Guid petId, Ator ator)
    {
        var pet = await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId);
        if (pet is null) return new ResultadoConsulta.NaoEncontrado();

        var tutorVigente = await tutela.TutorVigenteAsync(petId);
        var permitido = ator.EhTutor
            ? ator.Id == tutorVigente
            : await acesso.ClinicaPodeConsultarAsync(petId, ator.Id);

        return permitido
            ? new ResultadoConsulta.Ok(ParaResposta(pet, tutorVigente))
            : new ResultadoConsulta.Negado();
    }

    private static PetResponse ParaResposta(Pet p, string? tutorVigente) =>
        new(p.Id, p.Nome, p.Especie, p.Raca, p.DataNascimento, p.Microchip, p.CriadoEm, tutorVigente);
}
