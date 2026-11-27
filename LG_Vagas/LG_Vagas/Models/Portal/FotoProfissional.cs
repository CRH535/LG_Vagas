namespace LG_Vagas.Models.Portal;

public sealed class FotoProfissional
{
    public string UsuarioId { get; set; } = "";
    public string Tipo { get; set; } = "";
    public byte[] Conteudo { get; set; } = [];
    public string ContentType { get; set; } = "";
    public DateTime AtualizadoEmUtc { get; set; }
}
