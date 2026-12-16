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

// Contrato de GET /api/pets/{id}/documentos na Clínica Web (ADR-006): documentos enviados pelas clínicas.
public record DocumentoClinica(
    Guid Id, Guid ClinicaId, string ClinicaNome, string Tipo, DateOnly Data, string Descricao,
    string NomeArquivo, string ContentType, int Tamanho, DateTimeOffset CriadoEm);

// Arquivo baixado de outra aplicação, para repassar ao navegador.
public record ArquivoBaixado(string ContentType, string Nome, byte[] Conteudo);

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

    // Todas as clínicas, inclusive inativas: nomes na lista de autorizações (ADR-007).
    public async Task<List<ClinicaResumo>> ListarTodasAsync()
    {
        try
        {
            return await http.GetFromJsonAsync<List<ClinicaResumo>>("api/clinicas") ?? [];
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

    // Documentos enviados pelas clínicas (ADR-006). A Clínica Web confere no Cadastro Animal
    // que este tutor é o tutor vigente; se não for, responde 404 e aqui vira lista vazia.
    public async Task<List<DocumentoClinica>> DocumentosAsync(Guid petId, Guid tutorId)
    {
        const string fora = "Os documentos das clínicas estão indisponíveis no momento.";
        try
        {
            using var resp = await http.SendAsync(ComoTutor(HttpMethod.Get, $"api/pets/{petId}/documentos", tutorId));
            if (resp.StatusCode == HttpStatusCode.NotFound) return [];
            if (!resp.IsSuccessStatusCode) throw new ClinicaWebIndisponivelException(fora);
            return await resp.Content.ReadFromJsonAsync<List<DocumentoClinica>>() ?? [];
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new ClinicaWebIndisponivelException(fora);
        }
    }

    // Arquivo de um documento da clínica. Null se não existir ou se o tutor não tiver acesso.
    public async Task<ArquivoBaixado?> BaixarDocumentoAsync(Guid petId, Guid documentoId, Guid tutorId)
    {
        const string fora = "O documento está indisponível no momento. Tente novamente em instantes.";
        try
        {
            using var resp = await http.SendAsync(
                ComoTutor(HttpMethod.Get, $"api/pets/{petId}/documentos/{documentoId}/arquivo", tutorId));
            if (resp.StatusCode == HttpStatusCode.NotFound) return null;
            if (!resp.IsSuccessStatusCode) throw new ClinicaWebIndisponivelException(fora);
            var cabecalho = resp.Content.Headers;
            var nome = cabecalho.ContentDisposition?.FileNameStar ?? cabecalho.ContentDisposition?.FileName?.Trim('"') ?? "arquivo";
            return new ArquivoBaixado(cabecalho.ContentType?.MediaType ?? "application/octet-stream", nome,
                await resp.Content.ReadAsByteArrayAsync());
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new ClinicaWebIndisponivelException(fora);
        }
    }

    // Identidade de teste (ADR-003), a mesma enviada ao Cadastro Animal.
    private static HttpRequestMessage ComoTutor(HttpMethod metodo, string caminho, Guid tutorId)
    {
        var msg = new HttpRequestMessage(metodo, caminho);
        msg.Headers.Add("X-Ator-Tipo", "tutor");
        msg.Headers.Add("X-Ator-Id", tutorId.ToString());
        return msg;
    }
}
