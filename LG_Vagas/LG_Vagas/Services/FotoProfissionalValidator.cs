namespace LG_Vagas.Services;

public static class FotoProfissionalValidator
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public static bool TipoValido(string tipo) => tipo is "avatar" or "capa" or "sobre";

    public static async Task<(byte[] Conteudo, string ContentType)> LerAsync(IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length < 32 || arquivo.Length > MaxBytes)
            throw new InvalidDataException("Escolha uma imagem JPG, PNG ou WebP de até 2 MiB.");

        await using var input = arquivo.OpenReadStream();
        using var output = new MemoryStream();
        await input.CopyToAsync(output, ct);
        var bytes = output.ToArray();
        if (bytes.Length < 32 || bytes.Length > MaxBytes)
            throw new InvalidDataException("Escolha uma imagem JPG, PNG ou WebP de até 2 MiB.");

        var tipo = bytes.AsSpan(0, 3).SequenceEqual(new byte[] { 0xff, 0xd8, 0xff }) &&
                   bytes.AsSpan(bytes.Length - 2).SequenceEqual(new byte[] { 0xff, 0xd9 }) ? "image/jpeg" :
            bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "image/png" :
            bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) ? "image/webp" : null;
        if (tipo is null || !string.Equals(tipo, arquivo.ContentType, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("O arquivo deve ser uma imagem JPG, PNG ou WebP válida.");
        return (bytes, tipo);
    }
}
