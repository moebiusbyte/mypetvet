using System.Net;
using System.Net.Http.Json;

namespace TutorWeb.Integracoes.ClinicaWeb;

// Contrato de GET /api/clinicas na Clínica Web (ADR-002).
public record ClinicaResumo(Guid Id, string NomeFantasia, string Cidade, string Uf, string Situacao)
{
    public string Rotulo => $"{NomeFantasia} · {Cidade}/{Uf}";
}

// Contrato de GET /api/pets/{id}/historico na Clínica Web (ADR-004).
public record ItemReceitaHistorico(
    Guid? CatalogoItemId, string Medicamento, string Dose, string? Via, string Frequencia, string? Duracao,
    string? Observacoes);

public record VacinaAplicadaHistorico(Guid CatalogoItemId, string Vacina, string? Lote, DateOnly? ProximaDose);

public record ReceitaHistorico(DateTimeOffset EmitidaEm, int Versao, List<ItemReceitaHistorico> Itens);

public record AtendimentoHistorico(
    Guid Id, DateOnly Data, Guid ClinicaId, string ClinicaNome, string VeterinarioNome, string VeterinarioCrmv,
    string Motivo, string? Anamnese, decimal? PesoKg, decimal? TemperaturaC, string? Diagnostico, string? Conduta,
    int Versao, DateTimeOffset AtualizadoEm, ReceitaHistorico? Receita, List<VacinaAplicadaHistorico> Vacinas);

// Contrato de GET /api/catalogo na Clínica Web (ADR-005). Tipo: vacina | vermifugo | medicamento.
public record ItemCatalogo(Guid Id, string Tipo, string Nome, string Situacao);

public class ClinicaWebIndisponivelException(string mensagem) : Exception(mensagem);

// Cliente HTTP da Clínica Web. Timeout configurado no Program.cs.
public class ClinicaWebClient(HttpClient http)
{
    public async Task<List<ClinicaResumo>> ListarAtivasAsync()
    {
        try
        {
            return await http.GetFromJsonAsync<List<ClinicaResumo>>("api/clinicas?situacao=ativa") ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException("A lista de clínicas está indisponível no momento.");
        }
    }

    // Catálogo único da plataforma (ADR-005): itens ativos de um tipo, para o combo.
    public async Task<List<ItemCatalogo>> ListarCatalogoAsync(string tipo)
    {
        try
        {
            return await http.GetFromJsonAsync<List<ItemCatalogo>>(
                $"api/catalogo?tipo={Uri.EscapeDataString(tipo)}&situacao=ativo") ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException("O catálogo de vacinas e medicamentos está indisponível no momento.");
        }
    }

    // Um item do catálogo, para conferir antes de gravar. Null se não existir.
    public async Task<ItemCatalogo?> ObterItemCatalogoAsync(Guid id)
    {
        try
        {
            using var resp = await http.GetAsync($"api/catalogo/{id}");
            if (resp.StatusCode == HttpStatusCode.NotFound) return null;
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<ItemCatalogo>();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException("O catálogo de vacinas e medicamentos está indisponível no momento.");
        }
    }

    // Histórico clínico consolidado do pet. A Clínica Web confirma no Cadastro Animal
    // que este tutor é o tutor vigente; se não for, responde 404 e aqui vira lista vazia.
    public async Task<List<AtendimentoHistorico>> HistoricoAsync(Guid petId, Guid tutorId)
    {
        const string fora = "O histórico clínico está indisponível no momento.";
        using var msg = new HttpRequestMessage(HttpMethod.Get, $"api/pets/{petId}/historico");
        // Identidade de teste (ADR-003), a mesma enviada ao Cadastro Animal.
        msg.Headers.Add("X-Ator-Tipo", "tutor");
        msg.Headers.Add("X-Ator-Id", tutorId.ToString());
        try
        {
            using var resp = await http.SendAsync(msg);
            if (resp.StatusCode == HttpStatusCode.NotFound) return [];
            if (!resp.IsSuccessStatusCode) throw new ClinicaWebIndisponivelException(fora);
            return await resp.Content.ReadFromJsonAsync<List<AtendimentoHistorico>>() ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException(fora);
        }
    }
}
