using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Zurqen.Nucleo.Aplicacion.Multiempresa;

namespace Zurqen.Nucleo.Infraestructura.Multiempresa;

/// <summary>
/// Fija <c>app.empresa_id</c> en cada conexión que abre EF Core. Las políticas RLS de PostgreSQL
/// leen ese valor; si no hay empresa activa se fija vacío y las tablas protegidas no devuelven filas.
/// </summary>
public sealed class EmpresaRlsInterceptor(IEmpresaActual empresaActual) : DbConnectionInterceptor
{
    public const string Parametro = "app.empresa_id";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var cmd = CrearComando(connection);
        cmd.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var cmd = CrearComando(connection);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private DbCommand CrearComando(DbConnection connection)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT set_config('{Parametro}', @empresa, false)";
        var p = cmd.CreateParameter();
        p.ParameterName = "empresa";
        p.Value = empresaActual.EmpresaId?.ToString() ?? string.Empty;
        cmd.Parameters.Add(p);
        return cmd;
    }
}
