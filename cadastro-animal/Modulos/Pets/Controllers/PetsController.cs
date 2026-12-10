using CadastroAnimal.Core;
using CadastroAnimal.Integracoes.ClinicaWeb;
using CadastroAnimal.Modulos.Acesso.Services;
using CadastroAnimal.Modulos.Pets.Contratos;
using CadastroAnimal.Modulos.Pets.Services;
using Microsoft.AspNetCore.Mvc;

namespace CadastroAnimal.Modulos.Pets.Controllers;

// Controller fino: identifica quem chama, repassa ao service e traduz o resultado em HTTP.
[ApiController]
[Route("pets")]
public class PetsController(PetService pets, AcessoService acesso) : ControllerBase
{
    // POST /pets — tutor ou clínica cadastram. A regra muda conforme quem chama.
    [HttpPost]
    public async Task<ActionResult<PetResponse>> Criar(CriarPetRequest req)
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return Unauthorized(Problema("Informe X-Ator-Tipo e X-Ator-Id."));

        try
        {
            var criado = ator.EhTutor
                ? await pets.CriarPeloTutorAsync(req, ator)
                : await pets.CriarPelaClinicaAsync(req, ator);
            return CreatedAtAction(nameof(Consultar), new { id = criado.Id }, criado);
        }
        catch (MicrochipDuplicadoException e)
        {
            return Conflict(Problema(e.Message));
        }
        catch (Exception e) when (e is ClinicaInvalidaException or TutorInvalidoException)
        {
            return UnprocessableEntity(Problema(e.Message));
        }
        catch (ClinicaWebIndisponivelException e)
        {
            return StatusCode(503, Problema(e.Message));
        }
    }

    // GET /pets?microchip=... — a clínica confere se o pet já existe antes de cadastrar (ADR-003).
    [HttpGet]
    public async Task<ActionResult<PetEncontrado>> BuscarPorMicrochip([FromQuery] string microchip)
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return Unauthorized(Problema("Informe X-Ator-Tipo e X-Ator-Id."));
        if (!ator.EhClinica) return StatusCode(403, Problema("Só clínicas usam a busca por microchip."));
        try
        {
            await acesso.ValidarClinicasAsync([ator.Id]);
        }
        catch (ClinicaInvalidaException e) { return StatusCode(403, Problema(e.Message)); }
        catch (ClinicaWebIndisponivelException e) { return StatusCode(503, Problema(e.Message)); }

        var achado = await pets.BuscarPorMicrochipAsync(microchip);
        return achado is null ? NotFound(Problema("Nenhum pet com esse microchip.")) : Ok(achado);
    }

    // GET /pets/meus — pets do tutor que está chamando.
    [HttpGet("meus")]
    public async Task<ActionResult<List<PetResponse>>> Meus()
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return Unauthorized(Problema("Informe X-Ator-Tipo e X-Ator-Id."));
        if (!ator.EhTutor) return StatusCode(403, Problema("Só tutores têm \"meus pets\"."));
        return await pets.ListarDoTutorAsync(ator);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PetResponse>> Consultar(Guid id)
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return Unauthorized(Problema("Informe X-Ator-Tipo e X-Ator-Id."));

        return await pets.ConsultarAsync(id, ator) switch
        {
            ResultadoConsulta.Ok ok => Ok(ok.Pet),
            ResultadoConsulta.Negado => StatusCode(403, Problema("Sem autorização para consultar este pet.")),
            _ => NotFound(Problema("Pet não encontrado.")),
        };
    }

    private static ProblemDetails Problema(string detalhe) => new() { Detail = detalhe };
}
