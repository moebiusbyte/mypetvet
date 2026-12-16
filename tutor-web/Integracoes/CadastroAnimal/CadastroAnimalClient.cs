using System.Net;
using System.Net.Http.Json;

namespace TutorWeb.Integracoes.CadastroAnimal;

// Contratos do serviço Cadastro Animal, como o Tutor Web os enxerga.
public record CriarPetRequest(
    string Nome, string Especie, string? Raca, DateOnly? DataNascimento,
    string? Microchip, List<string> ClinicasAutorizadas);

public record PetResponse(
    Guid Id, string Nome, string Especie, string? Raca, DateOnly? DataNascimento,
    string? Microchip, DateTimeOffset CriadoEm, Guid? TutorVigenteId, string? TutorVigenteNome);

public record TutorResumo(Guid Id, string Nome);

// ADR-007. Situacao da autorização: vigente, vencida, revogada ou renovada.
public record Autorizacao(
    Guid Id, Guid PetId, string ClinicaId, string ConcedidaPor, DateTimeOffset ConcedidaEm,
    DateTimeOffset? ExpiraEm, DateTimeOffset? RevogadaEm, string? RevogadaPor, string Situacao);

// Situacao do pedido: pendente, aprovado, recusado ou cancelado.
public record PedidoAcesso(
    Guid Id, Guid PetId, string ClinicaId, DateTimeOffset PedidoEm, string Situacao,
    DateTimeOffset? RespondidoEm, string? RespondidoPor);

// Erro que a tela consegue mostrar (validação, conflito, serviço fora do ar).
public class CadastroAnimalException(string mensagem) : Exception(mensagem);

// Cliente HTTP do Cadastro Animal. Timeout configurado no Program.cs.
public class CadastroAnimalClient(HttpClient http)
{
    public async Task<PetResponse> CriarPetAsync(CriarPetRequest req, Guid tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "pets") { Content = JsonContent.Create(req) };
        var resp = await EnviarAsync(msg, tutorId);
        if (resp.StatusCode == HttpStatusCode.Conflict)
            throw new CadastroAnimalException("Já existe um pet com esse microchip.");
        if (resp.StatusCode == HttpStatusCode.UnprocessableEntity)
            throw new CadastroAnimalException("A clínica escolhida não existe ou foi desativada. Recarregue a página.");
        if (resp.StatusCode == HttpStatusCode.ServiceUnavailable)
            throw new CadastroAnimalException("Não foi possível validar a clínica agora. Tente novamente em instantes.");
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException($"O Cadastro Animal recusou o pedido ({(int)resp.StatusCode}).");
        return (await resp.Content.ReadFromJsonAsync<PetResponse>())!;
    }

    public async Task<PetResponse?> ConsultarPetAsync(Guid id, Guid tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"pets/{id}");
        var resp = await EnviarAsync(msg, tutorId);
        if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) return null;
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException($"O Cadastro Animal respondeu {(int)resp.StatusCode}.");
        return await resp.Content.ReadFromJsonAsync<PetResponse>();
    }

    // Pets dos quais o tutor é o tutor vigente, inclusive os cadastrados por uma clínica.
    public async Task<List<PetResponse>> ListarMeusPetsAsync(Guid tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, "pets/meus");
        var resp = await EnviarAsync(msg, tutorId);
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException($"O Cadastro Animal respondeu {(int)resp.StatusCode}.");
        return await resp.Content.ReadFromJsonAsync<List<PetResponse>>() ?? [];
    }

    // SOMENTE DESENVOLVIMENTO: tutores para o seletor "Agindo como".
    public async Task<List<TutorResumo>> ListarTutoresDemoAsync()
    {
        try
        {
            return await http.GetFromJsonAsync<List<TutorResumo>>("demo/tutores") ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new CadastroAnimalException("O Cadastro Animal está indisponível. Tente novamente em instantes.");
        }
    }

    // Para a API de registros de saúde (ADR-005): a clínica pode ver este pet?
    // Pergunta ao Cadastro Animal com a identidade da própria clínica.
    public async Task<bool> ClinicaPodeConsultarAsync(Guid petId, string clinicaId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"pets/{petId}");
        var resp = await EnviarAsync(msg, "clinica", clinicaId);
        if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            return false;
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException($"O Cadastro Animal respondeu {(int)resp.StatusCode}.");
        return true;
    }

    // ---------- autorizações e pedidos de acesso (ADR-007) ----------

    public Task<List<Autorizacao>> AutorizacoesAsync(Guid petId, Guid tutorId) =>
        LerAsync<List<Autorizacao>>($"pets/{petId}/autorizacoes", tutorId);

    public Task<List<PedidoAcesso>> PedidosDoPetAsync(Guid petId, Guid tutorId) =>
        LerAsync<List<PedidoAcesso>>($"pets/{petId}/pedidos", tutorId);

    // Pedidos pendentes de todos os pets do tutor (aviso na lista de pets).
    public Task<List<PedidoAcesso>> PedidosPendentesAsync(Guid tutorId) =>
        LerAsync<List<PedidoAcesso>>("pedidos?situacao=pendente", tutorId);

    public Task AutorizarAsync(Guid petId, string clinicaId, int? prazoDias, Guid tutorId) =>
        AgirAsync($"pets/{petId}/autorizacoes", new { clinicaId, prazoDias }, tutorId);

    public Task RevogarAsync(Guid petId, Guid autorizacaoId, Guid tutorId) =>
        AgirAsync($"pets/{petId}/autorizacoes/{autorizacaoId}/revogar", null, tutorId);

    public Task AprovarAsync(Guid petId, Guid pedidoId, int? prazoDias, Guid tutorId) =>
        AgirAsync($"pets/{petId}/pedidos/{pedidoId}/aprovar", new { prazoDias }, tutorId);

    public Task RecusarAsync(Guid petId, Guid pedidoId, Guid tutorId) =>
        AgirAsync($"pets/{petId}/pedidos/{pedidoId}/recusar", null, tutorId);

    private async Task<T> LerAsync<T>(string caminho, Guid tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, caminho);
        var resp = await EnviarAsync(msg, tutorId);
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException(await DetalheAsync(resp));
        return (await resp.Content.ReadFromJsonAsync<T>())!;
    }

    // Ações do tutor: o Cadastro Animal explica a recusa no "detail" (pedido já respondido,
    // clínica desativada, prazo inválido...), e a tela mostra essa mensagem.
    private async Task AgirAsync(string caminho, object? corpo, Guid tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, caminho)
        {
            Content = corpo is null ? null : JsonContent.Create(corpo),
        };
        var resp = await EnviarAsync(msg, tutorId);
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException(await DetalheAsync(resp));
    }

    private static async Task<string> DetalheAsync(HttpResponseMessage resp)
    {
        if (resp.StatusCode == HttpStatusCode.ServiceUnavailable)
            return "Não foi possível validar a clínica agora. Tente novamente em instantes.";
        try
        {
            var problema = await resp.Content.ReadFromJsonAsync<Problema>();
            if (!string.IsNullOrWhiteSpace(problema?.Detail)) return problema.Detail;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or NotSupportedException) { }
        return $"O Cadastro Animal respondeu {(int)resp.StatusCode}.";
    }

    private record Problema(string? Detail);

    private Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage msg, Guid tutorId) =>
        EnviarAsync(msg, "tutor", tutorId.ToString());

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage msg, string atorTipo, string atorId)
    {
        // Identidade de teste (ver cadastro-animal/Core/AtorDeTeste.cs).
        msg.Headers.Add("X-Ator-Tipo", atorTipo);
        msg.Headers.Add("X-Ator-Id", atorId);
        try
        {
            return await http.SendAsync(msg);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new CadastroAnimalException("O Cadastro Animal está indisponível. Tente novamente em instantes.");
        }
    }
}
