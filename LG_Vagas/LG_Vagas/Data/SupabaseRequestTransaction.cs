using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LG_Vagas.Data;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class UsaTransacaoPortalAttribute : Attribute;

public sealed class SupabaseRequestTransaction(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, PortalDbContext db)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<UsaTransacaoPortalAttribute>() is null &&
            !context.Request.Path.StartsWithSegments("/Portal") && !context.Request.Path.StartsWithSegments("/Admin"))
        { await next(context); return; }
        var token = context.Items["SupabaseAccessToken"] as string;
        var authenticated = context.User.Identity?.IsAuthenticated == true && token is not null;
        var claims = "{}";
        if (authenticated)
        {
            // This token has already been checked by GET /auth/v1/user in cookie validation.
            var payload = token!.Split('.')[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight((payload.Length + 3) / 4 * 4, '=');
            claims = Encoding.UTF8.GetString(Convert.FromBase64String(payload));
        }
        await using var transaction = await db.Database.BeginTransactionAsync(context.RequestAborted);
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        await using var command = new NpgsqlCommand(authenticated
            ? "SET LOCAL ROLE authenticated; SELECT set_config('request.jwt.claims', @claims, true)"
            : "SET LOCAL ROLE anon; SELECT set_config('request.jwt.claims', '{}', true)", connection,
            (NpgsqlTransaction)transaction.GetDbTransaction());
        if (authenticated) command.Parameters.AddWithValue("claims", claims);
        await command.ExecuteNonQueryAsync(context.RequestAborted);
        // Buffer MVC output until COMMIT succeeds: a redirect must not precede persistence.
        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
            if (context.Response.StatusCode < 400) await transaction.CommitAsync(context.RequestAborted);
            else await transaction.RollbackAsync(context.RequestAborted);
            buffer.Position = 0;
            context.Response.Body = original;
            await buffer.CopyToAsync(original, context.RequestAborted);
        }
        finally { context.Response.Body = original; }
    }
}
