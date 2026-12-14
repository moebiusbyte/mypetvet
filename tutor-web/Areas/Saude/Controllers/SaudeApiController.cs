using Microsoft.AspNetCore.Mvc;
using TutorWeb.Areas.Saude.Models;
using TutorWeb.Areas.Saude.Services;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Saude.Controllers;

// API lida pela Clínica Web: registros de saúde feitos pelo tutor (ADR-005, compartilhamento
// nos dois sentidos). A clínica envia a identidade de teste (X-Ator-Tipo: clinica, X-Ator-Id);
// o Tutor confere no Cadastro Animal se ela tem acesso ao pet.
[ApiController]
[Route("api/pets/{petId:guid}/registros-saude")]
public class SaudeApiController(SaudeService saude) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<RegistroSaudeResumo>>> Listar(
        Guid petId, [FromHeader(Name = "X-Ator-Tipo")] string? tipo, [FromHeader(Name = "X-Ator-Id")] string? id)
    {
        // 404 tanto para pet inexistente quanto para sem acesso: não revela a existência do pet.
        if (tipo != "clinica" || string.IsNullOrWhiteSpace(id)) return NotFound();
        try
        {
            return await saude.RegistrosParaClinicaAsync(petId, id) is { } registros ? registros : NotFound();
        }
        catch (CadastroAnimalException)
        {
            return StatusCode(503);
        }
    }
}
