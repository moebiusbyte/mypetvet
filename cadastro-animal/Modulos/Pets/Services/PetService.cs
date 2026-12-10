using CadastroAnimal.Core;
using CadastroAnimal.Data;
using CadastroAnimal.Modulos.Acesso.Services;
using CadastroAnimal.Modulos.Pets.Contratos;
using CadastroAnimal.Modulos.Pets.Models;
using CadastroAnimal.Modulos.Tutela.Services;
using CadastroAnimal.Modulos.Tutores.Services;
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

public class TutorInvalidoException()
    : Exception("Tutor não encontrado.");

// Regras de negócio do cadastro. Fala com Tutela, Tutores e Acesso só pelos services deles.
public class PetService(
    CadastroAnimalDbContext db, TutelaService tutela, TutorService tutores, AcessoService acesso, TimeProvider relogio)
{
    // Marca das autorizações dadas automaticamente à clínica que cadastrou o pet (ADR-003, decisão 2).
    public const string ConcessaoAutomatica = "automatica:cadastro-pela-clinica";

    // Cadastro feito pelo tutor: pet + tutela vigente + clínicas que ele autorizar.
    public async Task<PetResponse> CriarPeloTutorAsync(CriarPetRequest req, Ator tutor)
    {
        var tutorId = await TutorExistenteAsync(tutor.Id);
        var clinicas = (req.ClinicasAutorizadas ?? [])
            .Select(c => c.Trim()).Where(c => c != "").Distinct().ToList();
        // Valida antes de gravar qualquer coisa: se uma clínica falhar, nada é criado.
        await acesso.ValidarClinicasAsync(clinicas);

        return await CriarAsync(req, tutorId, tutor, clinicas.Select(c => (c, tutor.Id)));
    }

    // Cadastro feito pela clínica (ADR-003): o tutor vem no pedido e a própria
    // clínica recebe acesso automático ao pet.
    public async Task<PetResponse> CriarPelaClinicaAsync(CriarPetRequest req, Ator clinica)
    {
        await acesso.ValidarClinicasAsync([clinica.Id]);
        var tutorId = await TutorExistenteAsync(req.TutorId?.ToString());

        return await CriarAsync(req, tutorId, clinica, [(clinica.Id, ConcessaoAutomatica)]);
    }

    // Busca pelo microchip antes de cadastrar (ADR-003, decisão 3).
    public async Task<PetEncontrado?> BuscarPorMicrochipAsync(string microchip)
    {
        var chip = microchip.Trim();
        var id = await db.Pets.Where(p => p.Microchip == chip).Select(p => (Guid?)p.Id).SingleOrDefaultAsync();
        return id is null ? null : new PetEncontrado(id.Value);
    }

    // "Meus pets": pets dos quais o tutor é o tutor vigente.
    public async Task<List<PetResponse>> ListarDoTutorAsync(Ator tutor)
    {
        if (!Guid.TryParse(tutor.Id, out var tutorId)) return [];
        var ids = await tutela.PetsDoTutorAsync(tutorId);
        var nome = (await tutores.ObterAsync(tutorId))?.Nome;
        var pets = await db.Pets.AsNoTracking().Where(p => ids.Contains(p.Id)).OrderBy(p => p.Nome).ToListAsync();
        return pets.Select(p => ParaResposta(p, tutorId, nome)).ToList();
    }

    // Consulta: o tutor vigente sempre vê; a clínica só com autorização vigente.
    public async Task<ResultadoConsulta> ConsultarAsync(Guid petId, Ator ator)
    {
        var pet = await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId);
        if (pet is null) return new ResultadoConsulta.NaoEncontrado();

        var tutorVigente = await tutela.TutorVigenteAsync(petId);
        var permitido = ator.EhTutor
            ? tutorVigente is not null && ator.Id == tutorVigente.ToString()
            : await acesso.ClinicaPodeConsultarAsync(petId, ator.Id);
        if (!permitido) return new ResultadoConsulta.Negado();

        var nome = tutorVigente is null ? null : (await tutores.ObterAsync(tutorVigente.Value))?.Nome;
        return new ResultadoConsulta.Ok(ParaResposta(pet, tutorVigente, nome));
    }

    // Parte comum dos dois cadastros: tudo numa única gravação (pet, tutela e autorizações).
    private async Task<PetResponse> CriarAsync(
        CriarPetRequest req, Guid tutorId, Ator origem, IEnumerable<(string ClinicaId, string ConcedidaPor)> autorizacoes)
    {
        var microchip = string.IsNullOrWhiteSpace(req.Microchip) ? null : req.Microchip.Trim();
        if (microchip is not null && await db.Pets.AnyAsync(p => p.Microchip == microchip))
            throw new MicrochipDuplicadoException(microchip);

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
            OrigemTipo = origem.Tipo,
            OrigemId = origem.Id,
        };
        db.Pets.Add(pet);
        tutela.IniciarVinculo(pet.Id, tutorId, agora);
        foreach (var (clinicaId, concedidaPor) in autorizacoes)
            acesso.Conceder(pet.Id, clinicaId, concedidaPor, agora);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_pets_microchip" })
        {
            // Outro cadastro com o mesmo microchip entrou entre a checagem e a gravação.
            throw new MicrochipDuplicadoException(microchip!);
        }

        var nome = (await tutores.ObterAsync(tutorId))?.Nome;
        return ParaResposta(pet, tutorId, nome);
    }

    private async Task<Guid> TutorExistenteAsync(string? id)
    {
        if (!Guid.TryParse(id, out var tutorId) || await tutores.ObterAsync(tutorId) is null)
            throw new TutorInvalidoException();
        return tutorId;
    }

    private static PetResponse ParaResposta(Pet p, Guid? tutorId, string? tutorNome) =>
        new(p.Id, p.Nome, p.Especie, p.Raca, p.DataNascimento, p.Microchip, p.CriadoEm, tutorId, tutorNome);
}
