using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Bitacora;
using Zurqen.Facturacion.Dominio.Cfdi;
using Zurqen.Facturacion.Dominio.Pac;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Empresas;

namespace Zurqen.Facturacion.Aplicacion.Pac;

public sealed record ObtenerPac;

public sealed class ObtenerPacManejador(ICuentasDePacRepositorio cuentas, IProveedoresDePac proveedores)
    : IManejador<ObtenerPac, PacDto>
{
    public async Task<Resultado<PacDto>> ManejarAsync(ObtenerPac consulta, CancellationToken ct) =>
        new PacDto(
            [
                .. proveedores.Todos.Select(p => new ProveedorDePacDto(
                    p.Clave, p.Nombre, proveedores.AmbientesDe(p), p.FormasDeAcceso, p is IProveedorQueSella)),
            ],
            await cuentas.ObtenerActivaAsync(ct) is { } cuenta ? CuentaDePacDto.De(cuenta) : null);
}

/// <summary>Guarda con qué PAC timbra la empresa (RF-FAC-10). No comprueba las credenciales: para eso está <see cref="ProbarPac"/>.</summary>
public sealed class GuardarPac(PacCapturado datos)
{
    public PacCapturado Datos => datos;
}

/// <summary>
/// Con otro PAC u otro ambiente crea otra cuenta y la anterior deja de usarse para emitir. Las credenciales nuevas sirven
/// también para lo que se quedó por timbrar con una cuenta anterior del mismo PAC y ambiente.
/// </summary>
public sealed class GuardarPacManejador(
    ICuentasDePacRepositorio cuentas,
    IProveedoresDePac proveedores,
    CredencialesDelPac credenciales,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<GuardarPac, CuentaDePacDto>
{
    public const string CambioSimultaneo = "Otra persona configuró el PAC al mismo tiempo. Vuelve a cargar la página.";

    public async Task<Resultado<CuentaDePacDto>> ManejarAsync(GuardarPac comando, CancellationToken ct)
    {
        var guardadas = await cuentas.ListarParaCambiarAsync(ct);
        var anterior = guardadas.SingleOrDefault(c => c.Activa);
        var revisados = AccesoCapturado.Revisar(comando.Datos, proveedores, anterior);
        if (revisados.Error is { } error)
        {
            return error;
        }

        var datos = revisados.Valor;
        if (datos.Secreto is null)
        {
            // Nada cambió: la contraseña vacía conserva la guardada.
            return CuentaDePacDto.De(anterior!);
        }

        var antes = CuentaDePacEnBitacora.De(anterior);
        var cuenta = anterior is not null && datos.EsDe(anterior) ? anterior : null;
        if (cuenta is null)
        {
            anterior?.Desactivar();
            cuenta = CuentaDePac.Crear(datos.Proveedor.Clave, datos.Ambiente);
            cuentas.Agregar(cuenta);
        }

        foreach (var c in guardadas.Where(c => c.Secreto is not null && datos.EsDe(c)).Append(cuenta).Distinct())
        {
            c.CambiarAcceso(datos.Acceso, datos.Usuario, credenciales.Cifrar(c, datos.Secreto));
        }

        bitacora.Registrar(
            AccionesDeFacturacion.PacConfigurado,
            AccionesDeFacturacion.EntidadCuentaDePac,
            cuenta.Id,
            antes,
            CuentaDePacEnBitacora.De(cuenta, credencialesNuevas: true));
        return (await unidadDeTrabajo.GuardarCambiosAsync(ct)).Error switch
        {
            null => CuentaDePacDto.De(cuenta),
            ErrorDeConflicto => new ErrorDeConflicto(CambioSimultaneo),
            var otro => otro,
        };
    }
}

/// <summary>Comprueba las credenciales capturadas con el PAC, sin guardarlas ni timbrar nada (S3, D3).</summary>
public sealed class ProbarPac(PacCapturado datos)
{
    public PacCapturado Datos => datos;
}

/// <param name="Problema">Por qué no se pudo entrar; null si las credenciales sirven.</param>
public sealed record PruebaDePacDto(string? Problema);

public sealed class ProbarPacManejador(
    ICuentasDePacRepositorio cuentas, IProveedoresDePac proveedores, CredencialesDelPac credenciales, IConsultaEmpresa empresa)
    : IManejador<ProbarPac, PruebaDePacDto>
{
    public async Task<Resultado<PruebaDePacDto>> ManejarAsync(ProbarPac comando, CancellationToken ct)
    {
        var activa = await cuentas.ObtenerActivaAsync(ct);
        var revisados = AccesoCapturado.Revisar(comando.Datos, proveedores, activa);
        if (revisados.Error is { } error)
        {
            return error;
        }

        var datos = revisados.Valor;
        var acceso = datos.Secreto is { } secreto
            ? new AccesoAlPac(datos.Ambiente, datos.Acceso, datos.Usuario, secreto)
            : credenciales.Abrir(activa!);
        if (acceso is null)
        {
            return new PruebaDePacDto(MensajesDePac.CredencialesIlegibles);
        }

        var emisor = await empresa.ObtenerEmisorAsync(ct);
        return new PruebaDePacDto(await datos.Proveedor.ProbarAsync(
            acceso, new EmisorDeFactura(emisor.Rfc, emisor.RazonSocial, emisor.RegimenFiscal), ct));
    }
}

public static class MensajesDePac
{
    public const string CredencialesIlegibles = "No se pudieron leer las credenciales guardadas del PAC. Captúralas otra vez.";
}
