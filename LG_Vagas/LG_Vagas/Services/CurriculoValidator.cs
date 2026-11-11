using System.Text;

namespace LG_Vagas.Services;

public static class CurriculoValidator
{
    public const int MaxBytes = 2 * 1024 * 1024;

    public static async Task<byte[]> LerPdfAsync(IFormFile? arquivo, CancellationToken cancellationToken)
    {
        if (arquivo is null || arquivo.Length < 16 || arquivo.Length > MaxBytes ||
            !Path.GetExtension(arquivo.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
            !arquivo.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Envie um PDF de até 2 MiB.");

        await using var input = arquivo.OpenReadStream();
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (output.Length + read > MaxBytes)
                throw new InvalidDataException("O PDF excede o limite de 2 MiB.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        var bytes = output.ToArray();
        if (bytes.Length < 16 || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8) ||
            !Encoding.ASCII.GetString(bytes.AsSpan(Math.Max(0, bytes.Length - 1024))).TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal))
            throw new InvalidDataException("O arquivo não tem a estrutura básica de um PDF.");
        // Cabeçalho/terminador não substituem antivírus ou sanitização de conteúdo ativo.
        return bytes;
    }
}
