using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>Funciones de la empresa activa con sus permisos, y el catálogo para mostrarlos (RF-NUC-03).</summary>
public sealed record ObtenerPermisos;

/// <summary>Cómo se presenta un permiso: la pantalla agrupa por <paramref name="Grupo"/> y no tiene textos propios.</summary>
public sealed record PermisoDelCatalogoDto(Permiso Permiso, string Grupo, string Nombre, string Descripcion);

/// <summary>
/// Un permiso de una función. Si <paramref name="Concedido"/> difiere de <paramref name="Predeterminado"/> (el valor
/// de su plantilla), la empresa lo ajustó. Con <paramref name="ConCandado"/> no se puede quitar.
/// </summary>
public sealed record PermisoDeFuncionDto(Permiso Permiso, bool Concedido, bool Predeterminado, bool ConCandado);

/// <summary>Si la función exige segundo factor (RF-NUC-02; S1, D6). Con candado, siempre lo exige (Dirección).</summary>
public sealed record SegundoFactorDeFuncionDto(bool Obligatorio, bool ConCandado);

/// <summary>
/// Una función de la empresa. <paramref name="Plantilla"/> es de dónde toma sus valores predeterminados; null si
/// empezó sin permisos.
/// </summary>
public sealed record FuncionConPermisosDto(
    Guid Id,
    string Nombre,
    Plantilla? Plantilla,
    IReadOnlyList<PermisoDeFuncionDto> Permisos,
    SegundoFactorDeFuncionDto SegundoFactor);

/// <summary>El catálogo en el orden en que se muestra y las funciones en <see cref="Funcion.EnOrden"/>.</summary>
public sealed record MatrizDePermisosDto(
    IReadOnlyList<PermisoDelCatalogoDto> Catalogo,
    IReadOnlyList<FuncionConPermisosDto> Funciones)
{
    public static MatrizDePermisosDto Desde(
        IReadOnlyList<DeclaracionDePermiso> disponibles, MatrizDePermisos matriz) => new(
        disponibles
            .Select(d => new PermisoDelCatalogoDto(d.Permiso, d.Grupo, d.Nombre, d.Descripcion))
            .ToList(),
        matriz.Funciones
            .Select(f => new FuncionConPermisosDto(
                f.Id,
                f.Nombre,
                f.Plantilla,
                matriz.Detalle(f)
                    .Select(p => new PermisoDeFuncionDto(p.Permiso, p.Concedido, p.Predeterminado, p.ConCandado))
                    .ToList(),
                new SegundoFactorDeFuncionDto(f.SegundoFactorObligatorio, f.EsDireccion)))
            .ToList());
}

/// <summary>
/// El permiso <c>ConfigurarPermisos</c> lo exige el endpoint; RLS limita todo a la empresa activa. Solo muestra los
/// permisos disponibles en ella (RF-NUC-13).
/// </summary>
public sealed class ObtenerPermisosManejador(
    IFuncionesRepositorio funciones,
    IAjustesDePermisoRepositorio ajustes,
    IPermisosDisponibles permisosDisponibles)
    : IManejador<ObtenerPermisos, MatrizDePermisosDto>
{
    public async Task<Resultado<MatrizDePermisosDto>> ManejarAsync(ObtenerPermisos consulta, CancellationToken ct)
    {
        var disponibles = await permisosDisponibles.ObtenerAsync(ct);
        return MatrizDePermisosDto.Desde(
            disponibles,
            MatrizDePermisos.De(disponibles, await funciones.ListarAsync(ct), await ajustes.ListarAsync(ct)));
    }
}
