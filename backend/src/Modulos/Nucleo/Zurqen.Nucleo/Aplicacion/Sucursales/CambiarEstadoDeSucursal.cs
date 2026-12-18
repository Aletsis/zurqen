using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Sucursales;

/// <summary>Activa o desactiva una sucursal de la empresa activa (RF-NUC-14).</summary>
public sealed record CambiarEstadoDeSucursal(Guid Id, bool Activa);

/// <summary>
/// La empresa siempre conserva una sucursal activa. Pedir el estado que ya tiene no cambia nada ni va a la bitácora.
/// </summary>
public sealed class CambiarEstadoDeSucursalManejador(
    ISucursalesRepositorio sucursales, IBitacora bitacora, IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CambiarEstadoDeSucursal, SucursalDto>
{
    public async Task<Resultado<SucursalDto>> ManejarAsync(CambiarEstadoDeSucursal comando, CancellationToken ct)
    {
        await sucursales.BloquearEstadosAsync(ct);
        if (await sucursales.ObtenerParaCambiarAsync(comando.Id, ct) is not { } sucursal)
        {
            return ErroresDeSucursales.NoExiste();
        }

        if (sucursal.Activa == comando.Activa)
        {
            return SucursalDto.De(sucursal);
        }

        var antes = SucursalEnBitacora.De(sucursal);
        if (comando.Activa)
        {
            sucursal.Activar();
        }
        else if (sucursal.Desactivar(await sucursales.HayOtraActivaAsync(sucursal.Id, ct)).Error is { } unica)
        {
            return unica;
        }

        bitacora.Registrar(
            comando.Activa ? AccionesDelNucleo.SucursalActivada : AccionesDelNucleo.SucursalDesactivada,
            AccionesDelNucleo.EntidadSucursal,
            sucursal.Id,
            antes,
            SucursalEnBitacora.De(sucursal));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : SucursalDto.De(sucursal);
    }
}
