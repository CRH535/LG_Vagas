namespace LG_Vagas.Models.Portal;

public sealed record CandidaturaApresentacao(string Grupo, string Rotulo, string Nota)
{
    public static CandidaturaApresentacao De(string status) => status switch
    {
        "Recebida" => new("andamento", "Recebida", "Sua candidatura foi recebida e aguarda avaliação."),
        "Em análise" => new("andamento", "Em análise", "Sua candidatura está em análise."),
        "selected" => new("andamento", "Selecionada", "Sua candidatura foi selecionada para a próxima etapa."),
        "interview" => new("andamento", "Entrevista", "Sua candidatura está na etapa de entrevista."),
        "Aprovada" => new("aprovadas", "Aprovada", "Sua candidatura foi aprovada."),
        "Recusada" => new("recusadas", "Não aprovada", "Sua candidatura não foi aprovada para esta vaga."),
        "Cancelada" => new("canceladas", "Cancelada", "A candidatura foi cancelada e permanece no seu histórico."),
        _ => new("outros", status, "Confira o status atual da sua candidatura.")
    };
}
