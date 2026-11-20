using LG_Vagas.Data;
using LG_Vagas.Models.Portal;
using LG_Vagas.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LG_Vagas.Aplicacao;

public sealed partial class GestaoPortal
{
    private readonly PortalDbContext db;
    private readonly SupabaseAccounts contas;
    private readonly IHttpContextAccessor contexto;

    public GestaoPortal(PortalDbContext db, SupabaseAccounts contas, IHttpContextAccessor contexto)
    {
        this.db = db;
        this.contas = contas;
        this.contexto = contexto;
    }

    private HttpContext Requisicao => contexto.HttpContext!;
    private string UsuarioId => contas.GetUserId(Requisicao.User)!;
    private bool Administrador => Requisicao.User.IsInRole("Administrador");
    private CancellationToken Ct => Requisicao.RequestAborted;

    public async Task<bool> PodePublicarAsync(string tipo) =>
        Administrador || await db.Permissoes.AnyAsync(p => p.UsuarioId == UsuarioId && p.Tipo == tipo && p.Status == "Aprovada", Ct);

    private void ExigirGestor(string autor)
    {
        if (autor != UsuarioId && !Administrador) throw new FalhaPortal(403, "Você não pode gerenciar este anúncio.");
    }

    public async Task<MeusAnunciosViewModel> MeusAnunciosAsync() => new()
    {
        Vagas = await db.Vagas.AsNoTracking().Where(vaga => vaga.AutorId == UsuarioId).OrderByDescending(vaga => vaga.Id).ToListAsync(Ct),
        Servicos = await db.Servicos.AsNoTracking().Where(servico => servico.AutorId == UsuarioId).OrderByDescending(servico => servico.Id).ToListAsync(Ct)
    };

    public Task<PermissaoPublicacao?> PermissaoAsync(string tipo) => db.Permissoes.AsNoTracking()
        .FirstOrDefaultAsync(p => p.UsuarioId == UsuarioId && p.Tipo == tipo, Ct);

    public async Task<Guid?> SolicitarPermissaoAsync(SolicitarPermissaoForm dados)
    {
        if (dados.Tipo is not ("Vaga" or "Servico")) throw new FalhaPortal(400, "Tipo inválido.");
        var pedido = await db.Permissoes.FirstOrDefaultAsync(p => p.UsuarioId == UsuarioId && p.Tipo == dados.Tipo, Ct);
        if (pedido?.Status is "Pendente" or "Aprovada") return null;
        if (pedido is null)
        {
            pedido = new PermissaoPublicacao { UsuarioId = UsuarioId, Tipo = dados.Tipo };
            db.Permissoes.Add(pedido);
        }
        pedido.Justificativa = Limpar(dados.Justificativa);
        pedido.Status = "Pendente";
        pedido.CriadaEmUtc = DateTime.UtcNow;
        pedido.AvaliadaEmUtc = null;
        pedido.AvaliadorId = null;
        pedido.Observacao = null;
        return await GravarSemDuplicarAsync() ? pedido.Id : null;
    }

    public async Task<Guid> PublicarVagaAsync(PublicarVagaForm dados)
    {
        if (!await PodePublicarAsync("Vaga")) throw new FalhaPortal(403, "Permissão de publicação de vagas necessária.");
        var vaga = new Vaga { AutorId = UsuarioId };
        Preencher(vaga, dados);
        var empresa = new Empresa { Nome = vaga.Empresa, NomeFantasia = vaga.Empresa, ProprietarioId = UsuarioId };
        db.Empresas.Add(empresa);
        vaga.EmpresaId = empresa.Id;
        db.Vagas.Add(vaga);
        await db.SaveChangesAsync(Ct);
        return vaga.Id;
    }

    public async Task<Guid> PublicarServicoAsync(PublicarServicoForm dados)
    {
        if (!await PodePublicarAsync("Servico")) throw new FalhaPortal(403, "Permissão de publicação de serviços necessária.");
        var conta = await contas.GetUserAsync(Requisicao.User);
        var servico = new Servico { AutorId = UsuarioId, Profissional = conta!.NomeCompleto };
        Preencher(servico, dados);
        db.Servicos.Add(servico);
        await db.SaveChangesAsync(Ct);
        return servico.Id;
    }

    private async Task<Vaga> ObterVagaAsync(Guid id, bool rastrear = false)
    {
        var query = rastrear ? db.Vagas.AsQueryable() : db.Vagas.AsNoTracking();
        return await query.FirstOrDefaultAsync(vaga => vaga.Id == id, Ct)
            ?? throw new FalhaPortal(404, "Vaga não encontrada.");
    }

    private async Task<Servico> ObterServicoAsync(Guid id, bool rastrear = false)
    {
        var query = rastrear ? db.Servicos.AsQueryable() : db.Servicos.AsNoTracking();
        return await query.FirstOrDefaultAsync(servico => servico.Id == id, Ct)
            ?? throw new FalhaPortal(404, "Serviço não encontrado.");
    }

    public async Task<PublicarVagaForm> EdicaoVagaAsync(Guid id)
    {
        var vaga = await ObterVagaAsync(id);
        ExigirGestor(vaga.AutorId);
        return new()
        {
            Titulo = vaga.Titulo, Empresa = vaga.Empresa, Cidade = vaga.Cidade ?? "", Modalidade = vaga.Modalidade,
            TipoContrato = vaga.TipoContrato, FaixaSalarial = vaga.FaixaSalarial, Descricao = vaga.Descricao, Requisitos = vaga.Requisitos
        };
    }

    public async Task<PublicarServicoForm> EdicaoServicoAsync(Guid id)
    {
        var servico = await ObterServicoAsync(id);
        ExigirGestor(servico.AutorId);
        return new()
        {
            Titulo = servico.Titulo, Categoria = servico.Categoria, Cidade = servico.Cidade ?? "",
            Descricao = servico.Descricao, PrecoIndicativo = servico.PrecoIndicativo
        };
    }

    public async Task EditarVagaAsync(Guid id, PublicarVagaForm dados)
    {
        var vaga = await ObterVagaAsync(id, rastrear: true);
        ExigirGestor(vaga.AutorId);
        Preencher(vaga, dados);
        var empresa = await db.Empresas.SingleAsync(item => item.Id == vaga.EmpresaId, Ct);
        empresa.Nome = vaga.Empresa;
        empresa.NomeFantasia = vaga.Empresa;
        await db.SaveChangesAsync(Ct);
    }

    public async Task EditarServicoAsync(Guid id, PublicarServicoForm dados)
    {
        var servico = await ObterServicoAsync(id, rastrear: true);
        ExigirGestor(servico.AutorId);
        Preencher(servico, dados);
        await db.SaveChangesAsync(Ct);
    }

    public async Task<bool> DefinirStatusVagaAsync(Guid id, bool? ativa)
    {
        var vaga = await ObterVagaAsync(id);
        ExigirGestor(vaga.AutorId);
        if (vaga.Status is "closed" or "cancelled") throw new FalhaPortal(409, "Esta vaga foi encerrada definitivamente.");
        var publicar = ativa ?? !vaga.Ativa;
        var destino = publicar ? "published" : "paused";
        if (ativa.HasValue && vaga.Status == destino) return publicar;
        var query = db.Vagas.Where(x => x.Id == id && x.Status == vaga.Status);
        if (!Administrador)
            query = query.Where(x => !x.BloqueadaPelaModeracao && (x.Status == "published" ||
                db.Permissoes.Any(p => p.UsuarioId == UsuarioId && p.Tipo == "Vaga" && p.Status == "Aprovada")));
        if (await query.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, destino)
            .SetProperty(x => x.BloqueadaPelaModeracao, false), Ct) == 0)
            throw new FalhaPortal(403, "A vaga não pode mudar de estado com as permissões atuais.");
        return publicar;
    }

    public async Task<bool> DefinirStatusServicoAsync(Guid id, bool? ativo)
    {
        var servico = await ObterServicoAsync(id);
        ExigirGestor(servico.AutorId);
        if (servico.Status == "closed") throw new FalhaPortal(409, "Este serviço foi encerrado definitivamente.");
        var publicar = ativo ?? !servico.Ativo;
        var destino = publicar ? "published" : "paused";
        if (ativo.HasValue && servico.Status == destino) return publicar;
        var query = db.Servicos.Where(x => x.Id == id && x.Status == servico.Status);
        if (!Administrador)
            query = query.Where(x => !x.BloqueadoPelaModeracao && (x.Status == "published" ||
                db.Permissoes.Any(p => p.UsuarioId == UsuarioId && p.Tipo == "Servico" && p.Status == "Aprovada")));
        if (await query.ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, destino)
            .SetProperty(x => x.BloqueadoPelaModeracao, false), Ct) == 0)
            throw new FalhaPortal(403, "O serviço não pode mudar de estado com as permissões atuais.");
        return publicar;
    }

    public async Task RetirarVagaAsync(Guid id)
    {
        ExigirGestor((await ObterVagaAsync(id)).AutorId);
        await PortalDeletionService.ExcluirVagaAsync(db, id);
    }

    public async Task RetirarServicoAsync(Guid id)
    {
        ExigirGestor((await ObterServicoAsync(id)).AutorId);
        await PortalDeletionService.ExcluirServicoAsync(db, id);
    }

    private async Task<bool> GravarSemDuplicarAsync()
    {
        try { await db.SaveChangesAsync(Ct); return true; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return false; }
    }

    private static void Preencher(Vaga vaga, PublicarVagaForm dados)
    {
        if (!JobOptions.Modalidades.Contains(dados.Modalidade) || !JobOptions.Contratos.Contains(dados.TipoContrato))
            throw new FalhaPortal(400, "Escolha uma modalidade e um tipo de contrato válidos.");
        vaga.Titulo = Limpar(dados.Titulo);
        vaga.Empresa = Limpar(dados.Empresa);
        vaga.Cidade = Limpar(dados.Cidade);
        vaga.Modalidade = dados.Modalidade;
        vaga.TipoContrato = dados.TipoContrato;
        vaga.FaixaSalarial = Limpar(dados.FaixaSalarial);
        vaga.Descricao = Limpar(dados.Descricao);
        vaga.Requisitos = Limpar(dados.Requisitos);
    }

    private static void Preencher(Servico servico, PublicarServicoForm dados)
    {
        servico.Titulo = Limpar(dados.Titulo);
        servico.Categoria = Limpar(dados.Categoria);
        servico.Cidade = Limpar(dados.Cidade);
        servico.Descricao = Limpar(dados.Descricao);
        servico.PrecoIndicativo = Limpar(dados.PrecoIndicativo);
    }

    private static string Limpar(string? valor) => (valor ?? "").Trim();
}

public sealed class FalhaPortal(int status, string mensagem, int? statusMvc = null) : Exception(mensagem)
{
    public int Status { get; } = status;
    public int StatusMvc { get; } = statusMvc ?? status;
}
