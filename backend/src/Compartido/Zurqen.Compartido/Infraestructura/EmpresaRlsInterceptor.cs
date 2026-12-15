using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Zurqen.Compartido.Aplicacion;

namespace Zurqen.Compartido.Infraestructura;

/// <summary>
/// Fija <c>app.empresa_id</c> y <c>app.usuario_id</c> en cada conexión que abre EF Core. Las políticas RLS de
/// PostgreSQL leen esos valores; si no hay empresa activa se fija vacío y las tablas de empresa no devuelven filas.
/// </summary>
public sealed class EmpresaRlsInterceptor(IEmpresaActual empresaActual, IUsuarioActual? usuarioActual = null)
    : DbConnectionInterceptor
{
    public const string Parametro = "app.empresa_id";

    public const string ParametroDeUsuario = "app.usuario_id";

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
        cmd.CommandText =
            $"SELECT set_config('{Parametro}', @empresa, false), set_config('{ParametroDeUsuario}', @usuario, false)";
        Agregar(cmd, "empresa", empresaActual.EmpresaId);
        Agregar(cmd, "usuario", usuarioActual?.UsuarioId);
        return cmd;
    }

    private static void Agregar(DbCommand cmd, string nombre, Guid? valor)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = nombre;
        p.Value = valor?.ToString() ?? string.Empty;
        cmd.Parameters.Add(p);
    }
}
