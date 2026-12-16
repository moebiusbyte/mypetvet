using CadastroAnimal.Core;
using CadastroAnimal.Data;
using CadastroAnimal.Integracoes.ClinicaWeb;
using CadastroAnimal.Modulos.Acesso.Contratos;
using CadastroAnimal.Modulos.Acesso.Models;
using CadastroAnimal.Modulos.Tutela.Services;
using Microsoft.EntityFrameworkCore;

namespace CadastroAnimal.Modulos.Acesso.Services;

public class ClinicaInvalidaException(string clinicaId)
    : Exception($"Clínica {clinicaId} não existe ou não está ativa.");

// Erros do módulo Acesso que o controller traduz em HTTP.
public class AcessoNaoEncontradoException(string mensagem) : Exception(mensagem);
public class AcessoProibidoException(string mensagem) : Exception(mensagem);
public class AcessoConflitoException(string mensagem) : Exception(mensagem);
public class PrazoInvalidoException()
    : Exception("Prazo inválido: use sem prazo, 7, 30 ou 90 dias.");

// Service público do módulo Acesso: autorizações dadas pelo tutor às clínicas e
// pedidos de acesso feitos pelas clínicas (ADR-007). Fala com Tutela só pelo service dela.
public class AcessoService(
    CadastroAnimalDbContext db, ClinicaWebClient clinicas, TutelaService tutela, TimeProvider relogio)
{
    public static readonly int[] PrazosPermitidos = [7, 30, 90];

    // Confere na Clínica Web (dona do cadastro de clínicas, ADR-002) que cada
    // clínica existe e está ativa. Chamar antes de Conceder.
    public async Task ValidarClinicasAsync(IEnumerable<string> clinicaIds)
    {
        foreach (var id in clinicaIds)
        {
            var clinica = await clinicas.ObterAsync(id);
            if (clinica is null || clinica.Situacao != "ativa")
                throw new ClinicaInvalidaException(id);
        }
    }

    // Usado no cadastro do pet. Só adiciona ao contexto; o SaveChanges fica com quem orquestra a operação.
    public void Conceder(Guid petId, string clinicaId, string tutorId, DateTimeOffset agora) =>
        db.AutorizacoesAcesso.Add(NovaAutorizacao(petId, clinicaId, tutorId, agora, null));

    // Vigente = não revogada e dentro do prazo. Conferido em toda consulta (ADR-007, decisão 2).
    public Task<bool> ClinicaPodeConsultarAsync(Guid petId, string clinicaId)
    {
        var agora = relogio.GetUtcNow();
        return db.AutorizacoesAcesso.AnyAsync(a =>
            a.PetId == petId && a.ClinicaId == clinicaId && a.RevogadaEm == null
            && (a.ExpiraEm == null || a.ExpiraEm > agora));
    }

    // ---------- tutor vigente ----------

    public async Task<List<AutorizacaoResponse>> ListarAutorizacoesAsync(Guid petId, Ator ator)
    {
        await ExigirTutorVigenteAsync(petId, ator);
        var agora = relogio.GetUtcNow();
        var lista = await db.AutorizacoesAcesso.AsNoTracking()
            .Where(a => a.PetId == petId).OrderByDescending(a => a.ConcedidaEm).ToListAsync();
        return lista.Select(a => ParaResposta(a, agora)).ToList();
    }

    // Autoriza (ou renova) uma clínica. Se ela tiver um pedido pendente, o pedido fica aprovado.
    public async Task<AutorizacaoResponse> ConcederAsync(Guid petId, Ator ator, ConcederRequest req)
    {
        await ExigirTutorVigenteAsync(petId, ator);
        ValidarPrazo(req.PrazoDias);
        var clinicaId = req.ClinicaId.Trim();
        await ValidarClinicasAsync([clinicaId]);
        return await ConcederTutorAsync(petId, clinicaId, ator.Id, req.PrazoDias);
    }

    public async Task<AutorizacaoResponse> RevogarAsync(Guid petId, Guid autorizacaoId, Ator ator)
    {
        await ExigirTutorVigenteAsync(petId, ator);
        var agora = relogio.GetUtcNow();
        var a = await db.AutorizacoesAcesso.SingleOrDefaultAsync(x => x.Id == autorizacaoId && x.PetId == petId)
            ?? throw new AcessoNaoEncontradoException("Autorização não encontrada.");
        if (!a.VigenteEm(agora))
            throw new AcessoConflitoException("Esta autorização já não está vigente.");
        a.RevogadaEm = agora;
        a.RevogadaPor = ator.Id;
        await db.SaveChangesAsync();
        return ParaResposta(a, agora);
    }

    public async Task<List<PedidoResponse>> ListarPedidosDoPetAsync(Guid petId, Ator ator)
    {
        await ExigirTutorVigenteAsync(petId, ator);
        var lista = await db.PedidosAcesso.AsNoTracking()
            .Where(p => p.PetId == petId).OrderByDescending(p => p.PedidoEm).ToListAsync();
        return lista.Select(ParaResposta).ToList();
    }

    public async Task<AutorizacaoResponse> AprovarAsync(Guid petId, Guid pedidoId, Ator ator, int? prazoDias)
    {
        await ExigirTutorVigenteAsync(petId, ator);
        ValidarPrazo(prazoDias);
        var pedido = await PedidoPendenteAsync(petId, pedidoId);
        // A clínica pode ter sido desativada depois de pedir.
        await ValidarClinicasAsync([pedido.ClinicaId]);
        return await ConcederTutorAsync(petId, pedido.ClinicaId, ator.Id, prazoDias);
    }

    public async Task<PedidoResponse> RecusarAsync(Guid petId, Guid pedidoId, Ator ator)
    {
        await ExigirTutorVigenteAsync(petId, ator);
        var pedido = await PedidoPendenteAsync(petId, pedidoId);
        Responder(pedido, PedidoAcesso.Recusado, ator.Id);
        await db.SaveChangesAsync();
        return ParaResposta(pedido);
    }

    // ---------- clínica ----------

    // A clínica pede acesso pelo ID (o mesmo que a busca por microchip devolve).
    // Pedir de novo enquanto houver um pendente devolve o mesmo pedido.
    public async Task<(PedidoResponse Pedido, bool Criado)> PedirAsync(Guid petId, Ator ator)
    {
        if (!ator.EhClinica) throw new AcessoProibidoException("Só clínicas pedem acesso.");
        await ValidarClinicasAsync([ator.Id]);
        if (await tutela.TutorVigenteAsync(petId) is null)
            throw new AcessoNaoEncontradoException("Pet não encontrado.");
        if (await ClinicaPodeConsultarAsync(petId, ator.Id))
            throw new AcessoConflitoException("Esta clínica já tem acesso ao pet.");

        var existente = await db.PedidosAcesso.AsNoTracking().SingleOrDefaultAsync(p =>
            p.PetId == petId && p.ClinicaId == ator.Id && p.Situacao == PedidoAcesso.Pendente);
        if (existente is not null) return (ParaResposta(existente), false);

        var pedido = new PedidoAcesso
        {
            Id = Guid.CreateVersion7(),
            PetId = petId,
            ClinicaId = ator.Id,
            PedidoEm = relogio.GetUtcNow(),
        };
        db.PedidosAcesso.Add(pedido);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is Npgsql.PostgresException
            { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
        {
            // Dois pedidos simultâneos da mesma clínica: fica o que entrou primeiro.
            db.ChangeTracker.Clear();
            var outro = await db.PedidosAcesso.AsNoTracking().SingleAsync(p =>
                p.PetId == petId && p.ClinicaId == ator.Id && p.Situacao == PedidoAcesso.Pendente);
            return (ParaResposta(outro), false);
        }
        return (ParaResposta(pedido), true);
    }

    public async Task<PedidoResponse> CancelarAsync(Guid petId, Guid pedidoId, Ator ator)
    {
        if (!ator.EhClinica) throw new AcessoProibidoException("Só a clínica que pediu pode cancelar.");
        var pedido = await PedidoPendenteAsync(petId, pedidoId);
        if (pedido.ClinicaId != ator.Id)
            throw new AcessoNaoEncontradoException("Pedido não encontrado.");
        Responder(pedido, PedidoAcesso.Cancelado, ator.Id);
        await db.SaveChangesAsync();
        return ParaResposta(pedido);
    }

    // Tutor: pedidos dos pets de que é o tutor vigente. Clínica: os próprios pedidos.
    public async Task<List<PedidoResponse>> ListarPedidosAsync(Ator ator, string? situacao)
    {
        var consulta = db.PedidosAcesso.AsNoTracking();
        if (ator.EhTutor)
        {
            if (!Guid.TryParse(ator.Id, out var tutorId)) return [];
            var pets = await tutela.PetsDoTutorAsync(tutorId);
            consulta = consulta.Where(p => pets.Contains(p.PetId));
        }
        else
        {
            consulta = consulta.Where(p => p.ClinicaId == ator.Id);
        }
        if (!string.IsNullOrWhiteSpace(situacao)) consulta = consulta.Where(p => p.Situacao == situacao);
        var lista = await consulta.OrderByDescending(p => p.PedidoEm).ToListAsync();
        return lista.Select(ParaResposta).ToList();
    }

    // ---------- interno ----------

    private async Task ExigirTutorVigenteAsync(Guid petId, Ator ator)
    {
        var vigente = await tutela.TutorVigenteAsync(petId)
            ?? throw new AcessoNaoEncontradoException("Pet não encontrado.");
        if (!ator.EhTutor || ator.Id != vigente.ToString())
            throw new AcessoProibidoException("Só o tutor vigente gerencia o acesso a este pet.");
    }

    private static void ValidarPrazo(int? dias)
    {
        if (dias is not null && !PrazosPermitidos.Contains(dias.Value)) throw new PrazoInvalidoException();
    }

    private async Task<PedidoAcesso> PedidoPendenteAsync(Guid petId, Guid pedidoId)
    {
        var pedido = await db.PedidosAcesso.SingleOrDefaultAsync(p => p.Id == pedidoId && p.PetId == petId)
            ?? throw new AcessoNaoEncontradoException("Pedido não encontrado.");
        if (pedido.Situacao != PedidoAcesso.Pendente)
            throw new AcessoConflitoException($"Este pedido já foi {pedido.Situacao}.");
        return pedido;
    }

    private void Responder(PedidoAcesso pedido, string situacao, string quem)
    {
        pedido.Situacao = situacao;
        pedido.RespondidoEm = relogio.GetUtcNow();
        pedido.RespondidoPor = quem;
    }

    // Autorizar de novo encerra a autorização anterior da mesma clínica (renovação ou
    // vencida) e cria outra, para cada período de acesso ficar numa linha com as suas datas.
    // Duas gravações na mesma transação: o índice único de vigentes exige encerrar antes de criar.
    private async Task<AutorizacaoResponse> ConcederTutorAsync(Guid petId, string clinicaId, string tutorId, int? prazoDias)
    {
        var agora = relogio.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync();

        var anterior = await db.AutorizacoesAcesso.SingleOrDefaultAsync(a =>
            a.PetId == petId && a.ClinicaId == clinicaId && a.RevogadaEm == null);
        if (anterior is not null)
        {
            if (anterior.VigenteEm(agora))
            {
                anterior.RevogadaEm = agora;
                anterior.RevogadaPor = AutorizacaoAcesso.EncerradaPorRenovacao;
            }
            else
            {
                anterior.RevogadaEm = anterior.ExpiraEm;
                anterior.RevogadaPor = AutorizacaoAcesso.EncerradaPorVencimento;
            }
            await db.SaveChangesAsync();
        }

        var nova = NovaAutorizacao(petId, clinicaId, tutorId, agora, prazoDias is null ? null : agora.AddDays(prazoDias.Value));
        db.AutorizacoesAcesso.Add(nova);

        var pendente = await db.PedidosAcesso.SingleOrDefaultAsync(p =>
            p.PetId == petId && p.ClinicaId == clinicaId && p.Situacao == PedidoAcesso.Pendente);
        if (pendente is not null) Responder(pendente, PedidoAcesso.Aprovado, tutorId);

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return ParaResposta(nova, agora);
    }

    private static AutorizacaoAcesso NovaAutorizacao(
        Guid petId, string clinicaId, string concedidaPor, DateTimeOffset agora, DateTimeOffset? expiraEm) => new()
    {
        Id = Guid.CreateVersion7(),
        PetId = petId,
        ClinicaId = clinicaId,
        ConcedidaPor = concedidaPor,
        ConcedidaEm = agora,
        ExpiraEm = expiraEm,
    };

    private static AutorizacaoResponse ParaResposta(AutorizacaoAcesso a, DateTimeOffset agora) =>
        new(a.Id, a.PetId, a.ClinicaId, a.ConcedidaPor, a.ConcedidaEm, a.ExpiraEm, a.RevogadaEm, a.RevogadaPor,
            a.SituacaoEm(agora));

    private static PedidoResponse ParaResposta(PedidoAcesso p) =>
        new(p.Id, p.PetId, p.ClinicaId, p.PedidoEm, p.Situacao, p.RespondidoEm, p.RespondidoPor);
}
