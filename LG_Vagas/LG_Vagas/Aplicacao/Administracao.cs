using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LG_Vagas.Aplicacao;

public sealed class Administracao(PortalDbContext db, SupabaseAccounts contas, AccountLifecycleClient lifecycle,
    IHttpContextAccessor contexto)
{
    private HttpContext Requisicao => contexto.HttpContext!;
    private string? UsuarioId => contas.GetUserId(Requisicao.User);
    private CancellationToken Ct => Requisicao.RequestAborted;

    public async Task<AdminDashboardViewModel> ResumoAsync()
    {
        var pedidos = await db.Permissoes.AsNoTracking().OrderBy(x => x.Status == "Pendente" ? 0 : 1)
            .ThenByDescending(x => x.CriadaEmUtc).Take(150).ToListAsync(Ct);
        var ids = pedidos.Select(item => item.UsuarioId).Distinct().ToArray();
        var pessoas = await contas.FindByIdsAsync(ids);
        return new()
        {
            Solicitacoes = pedidos,
            Nomes = ids.ToDictionary(id => id, id => pessoas.GetValueOrDefault(id)?.NomeCompleto ?? "Conta indisponível"),
            Usuarios = await db.Perfis.CountAsync(Ct),
            Vagas = await db.Vagas.CountAsync(x => x.Status == "published", Ct),
            Servicos = await db.Servicos.CountAsync(x => x.Status == "published", Ct)
        };
    }

    public async Task AvaliarAsync(Guid id, string decisao, string? observacao)
    {
        if (decisao is not ("Aprovada" or "Recusada")) throw new FalhaPortal(400, "Decisão inválida.");
        if (observacao?.Length > 500) throw new FalhaPortal(400, "Observação excede 500 caracteres.");
        var pedido = await db.Permissoes.FirstOrDefaultAsync(x => x.Id == id, Ct)
            ?? throw new FalhaPortal(404, "Solicitação não encontrada.");
        if (pedido.Tipo is not ("Vaga" or "Servico")) throw new FalhaPortal(400, "Tipo de solicitação inválido.");
        pedido.Status = decisao;
        pedido.Observacao = observacao?.Trim();
        pedido.AvaliadaEmUtc = DateTime.UtcNow;
        pedido.AvaliadorId = UsuarioId;
        await db.SaveChangesAsync(Ct);
    }

    public async Task<(List<Vaga> Vagas, List<Servico> Servicos)> ModeracaoAsync() =>
        (await db.Vagas.AsNoTracking().OrderByDescending(x => x.Id).Take(100).ToListAsync(Ct),
         await db.Servicos.AsNoTracking().OrderByDescending(x => x.Id).Take(100).ToListAsync(Ct));

    public async Task ModerarVagaAsync(Guid id, bool? ativa)
    {
        var vaga = await db.Vagas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, Ct)
            ?? throw new FalhaPortal(404, "Vaga não encontrada.");
        if (vaga.Status is "closed" or "cancelled") throw new FalhaPortal(409, "Esta vaga foi encerrada definitivamente.");
        var publicar = ativa ?? !vaga.Ativa;
        var destino = publicar ? "published" : "paused";
        if (vaga.Status == destino && vaga.BloqueadaPelaModeracao == !publicar) return;
        var alteradas = await db.Vagas.Where(x => x.Id == id && x.Status == vaga.Status &&
            x.BloqueadaPelaModeracao == vaga.BloqueadaPelaModeracao)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, destino)
                .SetProperty(x => x.BloqueadaPelaModeracao, !publicar), Ct);
        if (alteradas == 0) throw new FalhaPortal(409, "O estado da vaga mudou. Atualize a página.");
    }

    public async Task ModerarServicoAsync(Guid id, bool? ativo)
    {
        var servico = await db.Servicos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, Ct)
            ?? throw new FalhaPortal(404, "Serviço não encontrado.");
        if (servico.Status == "closed") throw new FalhaPortal(409, "Este serviço foi encerrado definitivamente.");
        var publicar = ativo ?? !servico.Ativo;
        var destino = publicar ? "published" : "paused";
        if (servico.Status == destino && servico.BloqueadoPelaModeracao == !publicar) return;
        var alterados = await db.Servicos.Where(x => x.Id == id && x.Status == servico.Status &&
            x.BloqueadoPelaModeracao == servico.BloqueadoPelaModeracao)
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, destino)
                .SetProperty(x => x.BloqueadoPelaModeracao, !publicar), Ct);
        if (alterados == 0) throw new FalhaPortal(409, "O estado do serviço mudou. Atualize a página.");
    }

    public Task<(int Vagas, int Servicos)> ExcluirExemplosAsync() => PortalDeletionService.ExcluirExemplosAsync(db);

    public async Task RetirarVagaAsync(Guid id)
    {
        if (!await PortalDeletionService.ExcluirVagaAsync(db, id)) throw new FalhaPortal(404, "Vaga não encontrada.");
    }

    public async Task RetirarServicoAsync(Guid id)
    {
        if (!await PortalDeletionService.ExcluirServicoAsync(db, id)) throw new FalhaPortal(404, "Serviço não encontrado.");
    }

    public async Task<AdminUsuariosViewModel> UsuariosAsync(string? busca, int pagina)
    {
        pagina = Math.Clamp(pagina, 1, 10000);
        busca = busca?.Trim();
        if (busca?.Length > 100) busca = busca[..100];
        var query = db.Perfis.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busca)) query = query.Where(x => x.NomeCompleto.Contains(busca));
        const int porPagina = 20;
        var total = await query.CountAsync(Ct);
        var maxPagina = Math.Max(1, (int)Math.Ceiling(total / (double)porPagina));
        pagina = Math.Min(pagina, maxPagina);
        var linhas = await query.OrderBy(x => x.NomeCompleto).ThenBy(x => x.UsuarioId)
            .Skip((pagina - 1) * porPagina).Take(porPagina).Select(usuario => new AdminUsuarioViewModel
            {
                Id = usuario.UsuarioId,
                Nome = usuario.NomeCompleto,
                Email = "E-mail privado",
                Administrador = usuario.Papel == "administrador",
                Ativa = usuario.EstadoConta == "active" && usuario.ExcluidoEmUtc == null
            }).ToListAsync(Ct);
        var pendentes = await contas.PendingDeletionIdsAsync(linhas.Select(usuario => usuario.Id));
        foreach (var usuario in linhas) usuario.ExclusaoPendente = pendentes.Contains(usuario.Id);
        return new() { Itens = linhas, Busca = busca, Pagina = pagina, TotalPaginas = maxPagina, Total = total, UsuarioAtualId = UsuarioId };
    }

    public async Task AlterarEstadoAsync(Guid id, bool reativar, string? confirmacao)
    {
        if (confirmacao != (reativar ? "REATIVAR" : "DESATIVAR"))
            throw new FalhaPortal(400, "Confirmação necessária.");
        try
        {
            var alteradas = await db.Database.SqlQuery<int>($"select public.admin_set_account_state({id},{reativar}) as \"Value\"")
                .SingleAsync(Ct);
            if (alteradas == 0) throw new FalhaPortal(404, "Conta não encontrada.");
        }
        catch (PostgresException ex) when (ex.SqlState == "55000")
        {
            throw new FalhaPortal(409, "A exclusão permanente já começou. Retome a exclusão; a conta não pode ser reativada.");
        }
    }

    public async Task<AccountDeletionResult> ExcluirPermanentementeAsync(Guid id, string? confirmacao)
    {
        if (confirmacao != "EXCLUIR") throw new FalhaPortal(400, "Digite EXCLUIR para confirmar a exclusão permanente.");
        if (id.ToString() == UsuarioId) throw new FalhaPortal(403, "Esta conta ou operação está protegida.");
        var token = Requisicao.Items["SupabaseAccessToken"] as string;
        if (token is null) throw new FalhaPortal(401, "Sessão inválida.");
        return await lifecycle.DeleteAsync(id, token, Ct);
    }

    public static string MensagemExclusao(string codigo) => codigo switch
    {
        "third_party_relationships" => "Exclusão bloqueada: há registros compartilhados com terceiros. Resolva esses vínculos antes de excluir.",
        "operation_in_progress" => "Uma exclusão desta conta já está em andamento. Aguarde e atualize a lista.",
        "forbidden" => "Esta conta ou operação está protegida.",
        "not_found" => "Conta não encontrada.",
        _ => "A exclusão não foi confirmada. Se ela já começou, a conta permanece bloqueada; atualize a lista e retome a exclusão."
    };
}
