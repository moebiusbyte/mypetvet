using System.Net;
using System.Net.Http.Json;

namespace TutorWeb.Integracoes.CadastroAnimal;

// Contratos do serviço Cadastro Animal, como o Tutor Web os enxerga.
public record CriarPetRequest(
    string Nome, string Especie, string? Raca, DateOnly? DataNascimento,
    string? Microchip, List<string> ClinicasAutorizadas);

public record PetResponse(
    Guid Id, string Nome, string Especie, string? Raca, DateOnly? DataNascimento,
    string? Microchip, DateTimeOffset CriadoEm, string? TutorVigenteId);

// Erro que a tela consegue mostrar (validação, conflito, serviço fora do ar).
public class CadastroAnimalException(string mensagem) : Exception(mensagem);

// Cliente HTTP do Cadastro Animal. Timeout configurado no Program.cs.
public class CadastroAnimalClient(HttpClient http)
{
    public async Task<PetResponse> CriarPetAsync(CriarPetRequest req, string tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Post, "pets") { Content = JsonContent.Create(req) };
        var resp = await EnviarAsync(msg, tutorId);
        if (resp.StatusCode == HttpStatusCode.Conflict)
            throw new CadastroAnimalException("Já existe um pet com esse microchip.");
        if (resp.StatusCode == HttpStatusCode.UnprocessableEntity)
            throw new CadastroAnimalException("Uma das clínicas escolhidas não existe ou foi desativada. Recarregue a página.");
        if (resp.StatusCode == HttpStatusCode.ServiceUnavailable)
            throw new CadastroAnimalException("Não foi possível validar as clínicas agora. Tente novamente em instantes.");
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException($"O Cadastro Animal recusou o pedido ({(int)resp.StatusCode}).");
        return (await resp.Content.ReadFromJsonAsync<PetResponse>())!;
    }

    public async Task<PetResponse?> ConsultarPetAsync(Guid id, string tutorId)
    {
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"pets/{id}");
        var resp = await EnviarAsync(msg, tutorId);
        if (resp.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) return null;
        if (!resp.IsSuccessStatusCode)
            throw new CadastroAnimalException($"O Cadastro Animal respondeu {(int)resp.StatusCode}.");
        return await resp.Content.ReadFromJsonAsync<PetResponse>();
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage msg, string tutorId)
    {
        // Identidade de teste (ver cadastro-animal/Core/AtorDeTeste.cs).
        msg.Headers.Add("X-Ator-Tipo", "tutor");
        msg.Headers.Add("X-Ator-Id", tutorId);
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
