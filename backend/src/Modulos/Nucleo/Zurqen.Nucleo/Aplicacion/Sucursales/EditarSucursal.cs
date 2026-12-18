using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Aplicacion.Sucursales;

/// <summary>El cuerpo de <c>PUT /sucursales/{id}</c>.</summary>
public sealed record CambiosDeSucursal(string? Clave, string? Nombre, string? CodigoPostal);

/// <summary>Cambia la clave, el nombre o el código postal de expedición de una sucursal, activa o no (RF-NUC-14).</summary>
public sealed record EditarSucursal(Guid Id, CambiosDeSucursal Datos);

/// <summary>Lo ya emitido no cambia. Si nada cambia, no guarda ni registra.</summary>
public sealed class EditarSucursalManejador(
    ISucursalesRepositorio sucursales,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<EditarSucursal, SucursalDto>
{
    public async Task<Resultado<SucursalDto>> ManejarAsync(EditarSucursal comando, CancellationToken ct)
    {
        var datos = DatosDeSucursal.Crear(comando.Datos.Clave, comando.Datos.Nombre, comando.Datos.CodigoPostal);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        if (await sucursales.ObtenerParaCambiarAsync(comando.Id, ct) is not { } sucursal)
        {
            return ErroresDeSucursales.NoExiste();
        }

        var codigoPostal = await catalogos.ObtenerVigenteAsync(
            CatalogoSat.CodigoPostal, datos.Valor.CodigoPostal, FechaDeMexico.Hoy(reloj), ct);
        var antes = SucursalEnBitacora.De(sucursal);
        var cambio = sucursal.Editar(datos.Valor, codigoPostal);
        if (cambio.Error is { } sinVigencia)
        {
            return sinVigencia;
        }

        if (!cambio.Valor)
        {
            return SucursalDto.De(sucursal);
        }

        if (await sucursales.ExisteClaveAsync(sucursal.Clave, sucursal.Id, ct))
        {
            return ErroresDeSucursales.Duplicada(sucursal.Clave);
        }

        bitacora.Registrar(
            AccionesDelNucleo.SucursalEditada,
            AccionesDelNucleo.EntidadSucursal,
            sucursal.Id,
            antes,
            SucursalEnBitacora.De(sucursal));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => SucursalDto.De(sucursal),
            ErrorDeConflicto => ErroresDeSucursales.Duplicada(sucursal.Clave),
            var otro => otro,
        };
    }
}
