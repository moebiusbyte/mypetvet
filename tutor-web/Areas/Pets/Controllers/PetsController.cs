using Microsoft.AspNetCore.Mvc;
using TutorWeb.Areas.Pets.Models;
using TutorWeb.Areas.Pets.Services;
using TutorWeb.Integracoes.CadastroAnimal;

namespace TutorWeb.Areas.Pets.Controllers;

[Area("Pets")]
public class PetsController(PetsService pets) : Controller
{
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
            var criado = await pets.CadastrarAsync(form);
            return RedirectToAction(nameof(Detalhe), new { id = criado.Id });
        }
        catch (CadastroAnimalException e)
        {
            ModelState.AddModelError("", e.Message);
            return View(form);
        }
    }

    // GET /pets/detalhe/{id}
    [HttpGet]
    public async Task<IActionResult> Detalhe(Guid id)
    {
        try
        {
            var pet = await pets.ConsultarAsync(id);
            return pet is null ? NotFound() : View(pet);
        }
        catch (CadastroAnimalException e)
        {
            ViewData["Erro"] = e.Message;
            return View("Indisponivel");
        }
    }
}
