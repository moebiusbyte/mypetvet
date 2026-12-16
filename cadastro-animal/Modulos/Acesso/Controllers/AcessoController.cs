using CadastroAnimal.Core;
using CadastroAnimal.Integracoes.ClinicaWeb;
using CadastroAnimal.Modulos.Acesso.Contratos;
using CadastroAnimal.Modulos.Acesso.Services;
using Microsoft.AspNetCore.Mvc;

namespace CadastroAnimal.Modulos.Acesso.Controllers;

// Autorizações e pedidos de acesso (ADR-007). Controller fino: identifica quem chama,
// repassa ao service e traduz os erros em HTTP.
[ApiController]
public class AcessoController(AcessoService acesso) : ControllerBase
{
    // ---------- tutor vigente ----------

    [HttpGet("pets/{petId:guid}/autorizacoes")]
    public Task<IActionResult> Autorizacoes(Guid petId) =>
        ExecutarOk(ator => acesso.ListarAutorizacoesAsync(petId, ator));

    [HttpPost("pets/{petId:guid}/autorizacoes")]
    public Task<IActionResult> Conceder(Guid petId, ConcederRequest req) =>
        ExecutarOk(ator => acesso.ConcederAsync(petId, ator, req));

    [HttpPost("pets/{petId:guid}/autorizacoes/{id:guid}/revogar")]
    public Task<IActionResult> Revogar(Guid petId, Guid id) =>
        ExecutarOk(ator => acesso.RevogarAsync(petId, id, ator));

    [HttpGet("pets/{petId:guid}/pedidos")]
    public Task<IActionResult> PedidosDoPet(Guid petId) =>
        ExecutarOk(ator => acesso.ListarPedidosDoPetAsync(petId, ator));

    [HttpPost("pets/{petId:guid}/pedidos/{id:guid}/aprovar")]
    public Task<IActionResult> Aprovar(Guid petId, Guid id, AprovarPedidoRequest? req) =>
        ExecutarOk(ator => acesso.AprovarAsync(petId, id, ator, req?.PrazoDias));

    [HttpPost("pets/{petId:guid}/pedidos/{id:guid}/recusar")]
    public Task<IActionResult> Recusar(Guid petId, Guid id) =>
        ExecutarOk(ator => acesso.RecusarAsync(petId, id, ator));

    // ---------- clínica ----------

    // 201 quando cria; 200 quando já havia um pedido pendente desta clínica.
    [HttpPost("pets/{petId:guid}/pedidos")]
    public Task<IActionResult> Pedir(Guid petId) =>
        Executar(async ator =>
        {
            var (pedido, criado) = await acesso.PedirAsync(petId, ator);
            return criado ? StatusCode(201, pedido) : (IActionResult)Ok(pedido);
        });

    [HttpPost("pets/{petId:guid}/pedidos/{id:guid}/cancelar")]
    public Task<IActionResult> Cancelar(Guid petId, Guid id) =>
        ExecutarOk(ator => acesso.CancelarAsync(petId, id, ator));

    // ---------- os dois ----------

    // Tutor: pedidos dos seus pets. Clínica: os próprios pedidos. ?situacao=pendente filtra.
    [HttpGet("pedidos")]
    public Task<IActionResult> Pedidos([FromQuery] string? situacao) =>
        ExecutarOk(ator => acesso.ListarPedidosAsync(ator, situacao));

    private Task<IActionResult> ExecutarOk<T>(Func<Ator, Task<T>> acao) =>
        Executar(async ator => (IActionResult)Ok(await acao(ator)));

    private async Task<IActionResult> Executar(Func<Ator, Task<IActionResult>> acao)
    {
        var ator = Ator.DaRequisicao(Request);
        if (ator is null) return Unauthorized(Problema("Informe X-Ator-Tipo e X-Ator-Id."));
        try
        {
            return await acao(ator);
        }
        catch (AcessoNaoEncontradoException e) { return NotFound(Problema(e.Message)); }
        catch (AcessoProibidoException e) { return StatusCode(403, Problema(e.Message)); }
        catch (AcessoConflitoException e) { return Conflict(Problema(e.Message)); }
        catch (Exception e) when (e is ClinicaInvalidaException or PrazoInvalidoException)
        {
            return UnprocessableEntity(Problema(e.Message));
        }
        catch (ClinicaWebIndisponivelException e) { return StatusCode(503, Problema(e.Message)); }
    }

    private static ProblemDetails Problema(string detalhe) => new() { Detail = detalhe };
}
