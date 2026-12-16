using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TutorWeb.Areas.Acesso.Services;
using TutorWeb.Areas.Pets.Models;
using TutorWeb.Areas.Pets.Services;
using TutorWeb.Core;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Pets.Controllers;

[Area("Pets")]
public class PetsController(PetsService pets, AcessoService acesso, TutorAtual tutorAtual) : Controller
{
    private Guid TutorId => tutorAtual.Id!.Value;

    // Sem tutor escolhido em "Agindo como", volta para o início.
    public override void OnActionExecuting(ActionExecutingContext ctx)
    {
        if (tutorAtual.Id is null)
            ctx.Result = RedirectToAction("Index", "Home", new { area = "" });
    }

    // GET /pets — meus pets, inclusive os cadastrados por uma clínica.
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        try
        {
            var meus = await pets.MeusPetsAsync(TutorId);
            // Pedidos de acesso das clínicas aguardando o tutor (ADR-007): sem notificações, o aviso fica aqui.
            ViewData["Pendentes"] = await acesso.PendentesPorPetAsync(TutorId);
            return View(meus);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }

    // GET /pets/novo
    [HttpGet]
    public async Task<IActionResult> Novo()
    {
        var form = new NovoPetViewModel();
        await pets.PreencherClinicasAsync(form);
        return View(form);
    }

    // POST /pets/novo
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Novo(NovoPetViewModel form)
    {
        await pets.PreencherClinicasAsync(form);
        if (!ModelState.IsValid) return View(form);

        try
        {
            var criado = await pets.CadastrarAsync(form, TutorId);
            return RedirectToAction(nameof(Detalhe), new { id = criado.Id, novo = true });
        }
        catch (CadastroAnimalException e)
        {
            ModelState.AddModelError("", e.Message);
            return View(form);
        }
    }

    // GET /pets/detalhe/{id}
    [HttpGet]
    public async Task<IActionResult> Detalhe(Guid id, bool novo = false)
    {
        try
        {
            var pet = await pets.ConsultarAsync(id, TutorId);
            if (pet is null) return NotFound();
            ViewData["Novo"] = novo;
            ViewData["PedidosPendentes"] = (await acesso.PendentesPorPetAsync(TutorId)).GetValueOrDefault(id);
            (ViewData["Historico"], ViewData["AvisoHistorico"]) = await pets.HistoricoAsync(id, TutorId);
            return View(pet);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }
}
