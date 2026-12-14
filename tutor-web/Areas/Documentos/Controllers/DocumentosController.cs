using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TutorWeb.Areas.Documentos.Models;
using TutorWeb.Areas.Documentos.Services;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;
using TutorWeb.Integracoes.ClinicaWeb;

namespace TutorWeb.Areas.Documentos.Controllers;

// Telas de exames e documentos do pet (ADR-006).
// Rotas: /documentos/{petId}, /documentos/{petId}/novo, /documentos/{petId}/arquivo/{id},
// /documentos/{petId}/arquivoclinica/{id}, /documentos/{petId}/compartilhar/{id}, /documentos/{petId}/remover/{id}
[Area("Documentos")]
public class DocumentosController(DocumentosService documentos, TutorAtual tutorAtual) : Controller
{
    private Guid TutorId => tutorAtual.Id!.Value;

    public override void OnActionExecuting(ActionExecutingContext ctx)
    {
        if (tutorAtual.Id is null)
            ctx.Result = RedirectToAction("Index", "Home", new { area = "" });
    }

    [HttpGet]
    public async Task<IActionResult> Index(Guid petId, bool salvo = false)
    {
        try
        {
            var vm = await documentos.CarregarAsync(petId, TutorId);
            if (vm is null) return NotFound();
            ViewData["Salvo"] = salvo;
            return View(vm);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    [HttpGet]
    public async Task<IActionResult> Novo(Guid petId)
    {
        try
        {
            var nome = await documentos.NomeDoPetAsync(petId, TutorId);
            if (nome is null) return NotFound();
            return View(new NovoDocumentoViewModel { PetNome = nome, Data = DateOnly.FromDateTime(DateTime.Today) });
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    // O limite de 10 MB é conferido no service; este limite só evita ler pedidos muito maiores.
    [HttpPost, ValidateAntiForgeryToken, ActionName("Novo"), RequestSizeLimit(DocumentosService.TamanhoMaximo + 1024 * 1024)]
    public async Task<IActionResult> NovoPost(Guid petId, NovoDocumentoViewModel form)
    {
        try
        {
            var nome = await documentos.NomeDoPetAsync(petId, TutorId);
            if (nome is null) return NotFound();
            form.PetNome = nome;
            if (await documentos.EnviarAsync(petId, TutorId, form, ModelState) && ModelState.IsValid)
                return RedirectToAction(nameof(Index), new { petId, salvo = true });
            return View("Novo", form);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    // Documento do tutor.
    [HttpGet]
    public async Task<IActionResult> Arquivo(Guid petId, Guid id)
    {
        try
        {
            var arquivo = await documentos.ArquivoParaTutorAsync(petId, TutorId, id);
            return arquivo is null ? NotFound() : Baixar(arquivo);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    // Documento de uma clínica: vem da Clínica Web, que confere o acesso do tutor.
    [HttpGet]
    public async Task<IActionResult> ArquivoClinica(Guid petId, Guid id)
    {
        try
        {
            var arquivo = await documentos.ArquivoDaClinicaAsync(petId, TutorId, id);
            return arquivo is null ? NotFound() : Baixar(arquivo);
        }
        catch (ClinicaWebIndisponivelException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Compartilhar(Guid petId, Guid id, bool compartilhado)
    {
        if (!await documentos.AlterarCompartilhamentoAsync(petId, TutorId, id, compartilhado)) return NotFound();
        return RedirectToAction(nameof(Index), new { petId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remover(Guid petId, Guid id)
    {
        if (!await documentos.RemoverAsync(petId, TutorId, id)) return NotFound();
        return RedirectToAction(nameof(Index), new { petId });
    }

    // Sempre como anexo, com o tipo conferido no envio: o navegador não executa o arquivo na página.
    private FileContentResult Baixar(ArquivoBaixado a)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(a.Conteudo, a.ContentType, a.Nome);
    }
}
