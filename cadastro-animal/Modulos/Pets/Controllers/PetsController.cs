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
public class PetsController(PetService pets) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PetResponse>> Criar(CriarPetRequest req)
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return Unauthorized(Problema("Informe X-Ator-Tipo e X-Ator-Id."));
        if (!ator.EhTutor) return StatusCode(403, Problema("Nesta entrega só o tutor cadastra pets."));

        try
        {
            var criado = await pets.CriarPeloTutorAsync(req, ator);
            return CreatedAtAction(nameof(Consultar), new { id = criado.Id }, criado);
        }
        catch (MicrochipDuplicadoException e)
        {
            return Conflict(Problema(e.Message));
        }
        catch (ClinicaInvalidaException e)
        {
            return UnprocessableEntity(Problema(e.Message));
        }
        catch (ClinicaWebIndisponivelException e)
        {
            return StatusCode(503, Problema(e.Message));
        }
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
