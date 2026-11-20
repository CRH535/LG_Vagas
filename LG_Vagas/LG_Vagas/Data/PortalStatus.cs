namespace LG_Vagas.Data;

public static class PortalStatus
{
    public static IEnumerable<string> OpcoesCandidatura(string atual) =>
        new[] { "Recebida", "Em análise", "Aprovada", "Recusada" }.Where(status => PodeAlterarCandidatura(atual, status));

    public static IEnumerable<string> OpcoesSolicitacao(string atual) =>
        new[] { "Recebida", "Em atendimento", "Concluída", "Recusada" }.Where(status => PodeAlterarServico(atual, status));

    public static string VagaTela(string value) => value switch { "draft" => "Rascunho", "published" => "Ativa", "paused" => "Pausada", "closed" => "Encerrada", "cancelled" => "Cancelada", _ => value };
    public static string AnuncioTela(string value) => value switch { "draft" => "Rascunho", "published" => "Ativo", "paused" => "Pausado", "closed" => "Encerrado", _ => value };
    public static string CandidaturaBanco(string value) => value switch { "Recebida" => "submitted", "Em análise" => "under_review", "Aprovada" => "approved", "Recusada" => "rejected", "Cancelada" => "cancelled", _ => value };
    public static string CandidaturaTela(string value) => value switch { "submitted" => "Recebida", "under_review" => "Em análise", "approved" => "Aprovada", "rejected" => "Recusada", "cancelled" => "Cancelada", _ => value };
    public static string ServicoBanco(string value) => value switch { "Recebida" => "requested", "Em atendimento" => "in_progress", "Concluída" => "completed", "Recusada" => "rejected", "Cancelada" => "cancelled", _ => value };
    public static string ServicoTela(string value) => value switch { "requested" => "Recebida", "in_progress" => "Em atendimento", "completed" => "Concluída", "rejected" => "Recusada", "cancelled" => "Cancelada", _ => value };
    public static bool PodeAlterarCandidatura(string before, string after) => before == after || (before, after) switch
    { ("Recebida", "Em análise" or "Recusada" or "Cancelada") => true, ("Em análise", "Aprovada" or "Recusada" or "Cancelada") => true, _ => false };
    public static bool PodeAlterarServico(string before, string after) => before == after || (before, after) switch
    { ("Recebida", "Em atendimento" or "Recusada" or "Cancelada") => true, ("Em atendimento", "Concluída" or "Cancelada") => true, _ => false };
}
