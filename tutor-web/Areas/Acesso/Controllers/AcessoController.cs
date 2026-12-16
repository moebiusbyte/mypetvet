using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TutorWeb.Areas.Acesso.Services;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Acesso.Controllers;

// Clínicas com acesso ao pet e pedidos de acesso (ADR-007).
// Rotas: /acesso/{petId}, e os POSTs /acesso/{petId}/autorizar, /revogar/{id}, /aprovar/{id}, /recusar/{id}.
[Area("Acesso")]
public class AcessoController(AcessoService acesso, TutorAtual tutorAtual) : Controller
{
    private Guid TutorId => tutorAtual.Id!.Value;

    public override void OnActionExecuting(ActionExecutingContext ctx)
    {
        if (tutorAtual.Id is null)
            ctx.Result = RedirectToAction("Index", "Home", new { area = "" });
    }

    [HttpGet]
    public async Task<IActionResult> Index(Guid petId)
    {
        try
        {
            var vm = await acesso.CarregarAsync(petId, TutorId);
            return vm is null ? NotFound() : View(vm);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Autorizar(Guid petId, string clinicaId, int? prazoDias) =>
        Agir(petId, () => acesso.AutorizarAsync(petId, clinicaId ?? "", prazoDias, TutorId), "Clínica autorizada.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Revogar(Guid petId, Guid id) =>
        Agir(petId, () => acesso.RevogarAsync(petId, id, TutorId), "Acesso revogado. A clínica não abre mais o prontuário deste pet.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Aprovar(Guid petId, Guid id, int? prazoDias) =>
        Agir(petId, () => acesso.AprovarAsync(petId, id, prazoDias, TutorId), "Pedido aprovado: a clínica já tem acesso.");

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Recusar(Guid petId, Guid id) =>
        Agir(petId, () => acesso.RecusarAsync(petId, id, TutorId), "Pedido recusado.");

    // Toda ação volta para a lista, com a mensagem de sucesso ou o motivo da recusa.
    private async Task<IActionResult> Agir(Guid petId, Func<Task> acao, string sucesso)
    {
        try
        {
            await acao();
            TempData["Ok"] = sucesso;
        }
        catch (CadastroAnimalException e)
        {
            TempData["Erro"] = e.Message;
        }
        return RedirectToAction(nameof(Index), new { petId });
    }
}
