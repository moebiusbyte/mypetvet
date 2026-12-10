using CadastroAnimal.Core;
using CadastroAnimal.Integracoes.ClinicaWeb;
using CadastroAnimal.Modulos.Acesso.Services;
using CadastroAnimal.Modulos.Tutores.Contratos;
using CadastroAnimal.Modulos.Tutores.Services;
using Microsoft.AspNetCore.Mvc;

namespace CadastroAnimal.Modulos.Tutores.Controllers;

[ApiController]
[Route("tutores")]
public class TutoresController(TutorService tutores, AcessoService acesso) : ControllerBase
{
    // POST /tutores — a clínica cadastra o tutor (ou reutiliza, se o CPF já existir).
    [HttpPost]
    public async Task<ActionResult<TutorCadastroResponse>> Cadastrar(CriarTutorRequest req)
    {
        var (ator, erro) = await ClinicaAtivaAsync();
        if (erro is not null) return erro;

        try
        {
            var r = await tutores.CadastrarOuReutilizarAsync(req, ator!);
            return r.Criado ? StatusCode(201, r) : Ok(r);
        }
        catch (DadosTutorInvalidosException e)
        {
            return ValidationProblem(new ValidationProblemDetails(
                e.Erros.ToDictionary(kv => kv.Key, kv => new[] { kv.Value })));
        }
    }

    // GET /tutores?cpf=... — a clínica procura o tutor pelo CPF. Devolve só id e nome.
    [HttpGet]
    public async Task<ActionResult<TutorResumo>> BuscarPorCpf([FromQuery] string cpf)
    {
        var (_, erro) = await ClinicaAtivaAsync();
        if (erro is not null) return erro;

        var tutor = await tutores.BuscarPorCpfAsync(cpf);
        return tutor is null ? NotFound(new ProblemDetails { Detail = "Tutor não encontrado." }) : Ok(tutor);
    }

    // Só clínicas ativas (confirmadas na Clínica Web) cadastram e procuram tutores.
    private async Task<(Ator?, ActionResult?)> ClinicaAtivaAsync()
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return (null, Unauthorized(new ProblemDetails { Detail = "Informe X-Ator-Tipo e X-Ator-Id." }));
        if (!ator.EhClinica) return (null, StatusCode(403, new ProblemDetails { Detail = "Só clínicas usam este recurso." }));
        try
        {
            await acesso.ValidarClinicasAsync([ator.Id]);
            return (ator, null);
        }
        catch (ClinicaInvalidaException e)
        {
            return (null, StatusCode(403, new ProblemDetails { Detail = e.Message }));
        }
        catch (ClinicaWebIndisponivelException e)
        {
            return (null, StatusCode(503, new ProblemDetails { Detail = e.Message }));
        }
    }
}
