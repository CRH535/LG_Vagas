using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.EntityFrameworkCore;

namespace LG_Vagas.Aplicacao;

public sealed partial class GestaoPortal
{
    public Task<List<Candidatura>> CandidaturasAsync() =>
        db.Candidaturas.IgnoreQueryFilters().AsNoTracking().Include(item => item.Vaga)
            .Where(item => item.CandidatoId == UsuarioId).OrderByDescending(item => item.CriadaEmUtc).ToListAsync(Ct);

    public async Task<Vaga> VagaParaCandidaturaAsync(Guid id)
    {
        var vaga = await ObterVagaAsync(id);
        if (vaga.Demonstracao || !vaga.Ativa || vaga.AutorId == UsuarioId)
            throw new FalhaPortal(400, "Esta vaga não aceita candidaturas.");
        if (await db.Candidaturas.AnyAsync(c => c.CandidatoId == UsuarioId && c.VagaId == id, Ct))
            throw new FalhaPortal(409, "Você já se candidatou a esta vaga.");
        return vaga;
    }

    public async Task<Guid> CandidatarAsync(Guid id, string? mensagem, IFormFile? curriculo = null)
    {
        await VagaParaCandidaturaAsync(id);
        if ((mensagem?.Length ?? 0) > 1000) throw new FalhaPortal(400, "A mensagem deve ter no máximo 1000 caracteres.");
        byte[]? conteudo = null;
        if (curriculo is not null)
        {
            try { conteudo = await CurriculoValidator.LerPdfAsync(curriculo, Ct); }
            catch (InvalidDataException ex) { throw new FalhaPortal(400, ex.Message); }
        }
        var candidatura = new Candidatura { VagaId = id, CandidatoId = UsuarioId, Mensagem = Limpar(mensagem) };
        db.Candidaturas.Add(candidatura);
        if (conteudo is not null)
            db.CurriculosCandidaturas.Add(new CurriculoCandidatura { CandidaturaId = candidatura.Id, Candidatura = candidatura, Conteudo = conteudo });
        if (!await GravarSemDuplicarAsync()) throw new FalhaPortal(409, "A candidatura já foi registrada.");
        return candidatura.Id;
    }

    public async Task<byte[]?> CurriculoCandidaturaAsync(Guid id)
    {
        var candidatura = await db.Candidaturas.AsNoTracking().Include(item => item.Vaga)
            .FirstOrDefaultAsync(item => item.Id == id, Ct);
        if (candidatura is null) return null;
        if (candidatura.CandidatoId != UsuarioId) ExigirGestor(candidatura.Vaga.AutorId);
        return await db.CurriculosCandidaturas.AsNoTracking()
            .Where(item => item.CandidaturaId == id).Select(item => item.Conteudo).FirstOrDefaultAsync(Ct);
    }

    public async Task<GerenciarVagaViewModel> GerenciarVagaAsync(Guid id)
    {
        var vaga = await ObterVagaAsync(id);
        ExigirGestor(vaga.AutorId);
        var candidaturas = await db.Candidaturas.AsNoTracking().Where(item => item.VagaId == id)
            .OrderByDescending(item => item.CriadaEmUtc).ToListAsync(Ct);
        return new()
        {
            Vaga = vaga, Candidaturas = candidaturas,
            Candidatos = await NomesAsync(candidaturas.Select(item => item.CandidatoId)),
            CandidaturasComCurriculo = (await db.CurriculosCandidaturas.AsNoTracking()
                .Where(item => item.Candidatura.VagaId == id)
                .Select(item => item.CandidaturaId).ToListAsync(Ct)).ToHashSet()
        };
    }

    public async Task<Guid> AtualizarCandidaturaAsync(Guid id, string status)
    {
        if (status is not ("Recebida" or "Em análise" or "Aprovada" or "Recusada"))
            throw new FalhaPortal(400, "Status inválido.");
        var candidatura = await db.Candidaturas.AsNoTracking().Include(item => item.Vaga)
            .FirstOrDefaultAsync(item => item.Id == id, Ct) ?? throw new FalhaPortal(404, "Candidatura não encontrada.");
        ExigirGestor(candidatura.Vaga.AutorId);
        await SalvarStatusCandidaturaAsync(candidatura, status, "Transição de status inválida.");
        return candidatura.VagaId;
    }

    public async Task CancelarCandidaturaAsync(Guid id)
    {
        var candidatura = await db.Candidaturas.AsNoTracking().SingleOrDefaultAsync(item =>
            item.Id == id && item.CandidatoId == UsuarioId, Ct) ?? throw new FalhaPortal(404, "Candidatura não encontrada.");
        await SalvarStatusCandidaturaAsync(candidatura, "Cancelada", "Esta candidatura já foi finalizada.");
    }

    private async Task SalvarStatusCandidaturaAsync(Candidatura candidatura, string status, string mensagem)
    {
        if (!PortalStatus.PodeAlterarCandidatura(candidatura.Status, status))
            throw new FalhaPortal(409, mensagem, statusMvc: 400);
        if (status == candidatura.Status) return;
        var atualizadas = await db.Candidaturas.Where(item => item.Id == candidatura.Id && item.Status == candidatura.Status)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, status), Ct);
        if (atualizadas == 0) throw new FalhaPortal(409, "O status desta candidatura mudou. Atualize a página.");
    }

    public async Task<Servico> ServicoParaSolicitacaoAsync(Guid id)
    {
        var servico = await ObterServicoAsync(id);
        if (!servico.Ativo || servico.Demonstracao || servico.AutorId == UsuarioId)
            throw new FalhaPortal(400, "Serviço indisponível.");
        return servico;
    }

    public async Task<Guid> SolicitarServicoAsync(Guid id, SolicitarServicoForm dados)
    {
        var servico = await ServicoParaSolicitacaoAsync(id);
        if (await db.SolicitacoesServicos.AnyAsync(item => item.ServicoId == id && item.SolicitanteId == UsuarioId, Ct))
            throw new FalhaPortal(409, "Você já solicitou este serviço.");
        var pedido = new SolicitacaoServico
        {
            ServicoId = id, PrestadorId = servico.AutorId, SolicitanteId = UsuarioId, Mensagem = Limpar(dados.Mensagem)
        };
        db.SolicitacoesServicos.Add(pedido);
        if (!await GravarSemDuplicarAsync()) throw new FalhaPortal(409, "Solicitação já registrada.");
        return pedido.Id;
    }

    public async Task<MinhasSolicitacoesViewModel> SolicitacoesAsync()
    {
        var historico = db.SolicitacoesServicos.IgnoreQueryFilters().AsNoTracking().Include(item => item.Servico);
        var enviadas = await historico.Where(item => item.SolicitanteId == UsuarioId).OrderByDescending(item => item.Id).ToListAsync(Ct);
        var recebidas = await historico.Where(item => item.Servico.AutorId == UsuarioId).OrderByDescending(item => item.Id).ToListAsync(Ct);
        return new()
        {
            Enviadas = enviadas, Recebidas = recebidas,
            Clientes = await NomesAsync(recebidas.Select(item => item.SolicitanteId))
        };
    }

    public async Task AtualizarSolicitacaoAsync(Guid id, string status)
    {
        if (status is not ("Recebida" or "Em atendimento" or "Concluída" or "Recusada"))
            throw new FalhaPortal(400, "Status inválido.");
        var pedido = await db.SolicitacoesServicos.AsNoTracking().Include(item => item.Servico)
            .FirstOrDefaultAsync(item => item.Id == id, Ct) ?? throw new FalhaPortal(404, "Solicitação não encontrada.");
        ExigirGestor(pedido.Servico.AutorId);
        if (!PortalStatus.PodeAlterarServico(pedido.Status, status))
            throw new FalhaPortal(409, "Transição de status inválida.", statusMvc: 400);
        if (status == pedido.Status) return;
        var atualizadas = await db.SolicitacoesServicos.Where(item => item.Id == id && item.Status == pedido.Status)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, status), Ct);
        if (atualizadas == 0) throw new FalhaPortal(409, "O status desta solicitação mudou. Atualize a página.");
    }

    private async Task<Dictionary<string, string>> NomesAsync(IEnumerable<string> ids)
    {
        var contasVisiveis = await contas.FindByIdsAsync(ids);
        return ids.Distinct().ToDictionary(id => id, id => contasVisiveis.TryGetValue(id, out var conta)
            ? $"{conta.NomeCompleto} · {conta.Email}"
            : "Conta indisponível");
    }
}
