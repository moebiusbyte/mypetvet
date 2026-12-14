using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TutorWeb.Areas.Saude.Models;
using TutorWeb.Areas.Saude.Services;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Saude.Controllers;

// Telas de vacinas, vermífugos e medicamentos do pet (ADR-005).
// Rotas: /saude/{petId}, /saude/{petId}/novo?tipo=vacina, /saude/{petId}/remover/{id}
[Area("Saude")]
public class SaudeController(SaudeService saude, TutorAtual tutorAtual) : Controller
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
            var vm = await saude.CarregarAsync(petId, TutorId);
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

    // GET com campos opcionais: "Adicionar aos meus medicamentos" chega com o formulário preenchido.
    [HttpGet]
    public async Task<IActionResult> Novo(Guid petId, NovoRegistroViewModel form)
    {
        ModelState.Clear();   // GET não valida: só preenche
        try
        {
            await saude.AjustarTipoPeloCatalogoAsync(form);
            form.Data ??= DateOnly.FromDateTime(DateTime.Today);
            if (!await saude.PrepararFormularioAsync(petId, TutorId, form)) return NotFound();
            return View(form);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    [HttpPost, ValidateAntiForgeryToken, ActionName("Novo")]
    public async Task<IActionResult> NovoPost(Guid petId, NovoRegistroViewModel form)
    {
        try
        {
            if (!await saude.PrepararFormularioAsync(petId, TutorId, form)) return NotFound();
            if (ModelState.IsValid && await saude.RegistrarAsync(petId, TutorId, form, ModelState))
                return RedirectToAction(nameof(Index), new { petId, salvo = true });
            return View("Novo", form);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remover(Guid petId, Guid id)
    {
        if (!await saude.RemoverAsync(petId, TutorId, id)) return NotFound();
        return RedirectToAction(nameof(Index), new { petId });
    }
}
