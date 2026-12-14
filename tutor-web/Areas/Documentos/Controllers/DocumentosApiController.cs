using Microsoft.AspNetCore.Mvc;
using TutorWeb.Areas.Documentos.Models;
using TutorWeb.Areas.Documentos.Services;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Documentos.Controllers;

// API lida pela Clínica Web: documentos que o tutor compartilhou (ADR-006, decisão 4).
// A clínica envia a identidade de teste (X-Ator-Tipo: clinica, X-Ator-Id); o Tutor confere
// no Cadastro Animal se ela tem acesso ao pet. 404 para pet inexistente, sem acesso ou não
// compartilhado: não revela a existência do pet nem do documento.
[ApiController]
[Route("api/pets/{petId:guid}/documentos")]
public class DocumentosApiController(DocumentosService documentos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DocumentoCompartilhado>>> Listar(
        Guid petId, [FromHeader(Name = "X-Ator-Tipo")] string? tipo, [FromHeader(Name = "X-Ator-Id")] string? id)
    {
        if (tipo != "clinica" || string.IsNullOrWhiteSpace(id)) return NotFound();
        try
        {
            return await documentos.CompartilhadosParaClinicaAsync(petId, id) is { } lista ? lista : NotFound();
        }
        catch (CadastroAnimalException)
        {
            return StatusCode(503);
        }
    }

    [HttpGet("{documentoId:guid}/arquivo")]
    public async Task<IActionResult> Arquivo(
        Guid petId, Guid documentoId,
        [FromHeader(Name = "X-Ator-Tipo")] string? tipo, [FromHeader(Name = "X-Ator-Id")] string? id)
    {
        if (tipo != "clinica" || string.IsNullOrWhiteSpace(id)) return NotFound();
        try
        {
            var arquivo = await documentos.ArquivoParaClinicaAsync(petId, id, documentoId);
            if (arquivo is null) return NotFound();
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(arquivo.Conteudo, arquivo.ContentType, arquivo.Nome);
        }
        catch (CadastroAnimalException)
        {
            return StatusCode(503);
        }
    }
}
