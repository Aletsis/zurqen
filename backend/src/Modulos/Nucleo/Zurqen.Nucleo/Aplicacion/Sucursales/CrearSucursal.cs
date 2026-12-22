using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Sucursales;

namespace Zurqen.Nucleo.Aplicacion.Sucursales;

/// <summary>Alta de una sucursal en la empresa activa (RF-NUC-14).</summary>
public sealed record CrearSucursal(string? Clave, string? Nombre, DireccionCapturada? Direccion);

/// <summary>
/// La dirección va completa. Su código postal, el de expedición, debe estar vigente hoy, en el centro de México, en el catálogo del SAT (S2, D2).
/// </summary>
public sealed class CrearSucursalManejador(
    ISucursalesRepositorio sucursales,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<CrearSucursal, SucursalDto>
{
    public async Task<Resultado<SucursalDto>> ManejarAsync(CrearSucursal comando, CancellationToken ct)
    {
        var codigoPostal = await catalogos.BuscarCodigoPostalAsync(comando.Direccion?.CodigoPostal, reloj, ct);
        var datos = DatosDeSucursal.Crear(comando.Clave, comando.Nombre, comando.Direccion, codigoPostal);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        var nueva = Sucursal.Crear(datos.Valor);
        if (await sucursales.ExisteClaveAsync(nueva.Clave, null, ct))
        {
            return ErroresDeSucursales.Duplicada(nueva.Clave);
        }

        sucursales.Agregar(nueva);
        bitacora.Registrar(
            AccionesDelNucleo.SucursalCreada,
            AccionesDelNucleo.EntidadSucursal,
            nueva.Id,
            null,
            SucursalEnBitacora.De(nueva));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);

        // Si otra petición usó la misma clave entre la revisión y el guardado, la base la rechaza.
        return guardado.Error switch
        {
            null => SucursalDto.De(nueva),
            ErrorDeConflicto => ErroresDeSucursales.Duplicada(nueva.Clave),
            var otro => otro,
        };
    }
}
