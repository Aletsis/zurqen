using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Modulos;

namespace Zurqen.Nucleo.Aplicacion.Modulos;

/// <summary>Los módulos de la plataforma con su estado en la empresa activa (Configuración › Módulos).</summary>
public sealed record ListarModulos;

/// <summary>
/// Un módulo que compone el host, en la empresa activa (RF-NUC-13). <paramref name="Dependencias"/>: claves de los
/// módulos que necesita activos. <paramref name="Contratado"/>: si el plan de la empresa lo incluye (RF-NUC-16).
/// </summary>
public sealed record ModuloDto(
    string Clave,
    string Nombre,
    string Descripcion,
    bool Base,
    bool Activo,
    IReadOnlyList<string> Dependencias,
    bool Contratado);

public sealed class ListarModulosManejador(
    ReglasDeModulos reglas, IModulosActivos modulosActivos, IModulosContratados contratados)
    : IManejador<ListarModulos, IReadOnlyList<ModuloDto>>
{
    public async Task<Resultado<IReadOnlyList<ModuloDto>>> ManejarAsync(ListarModulos consulta, CancellationToken ct) =>
        Resultado<IReadOnlyList<ModuloDto>>.Exito(
            await ModulosDto.ArmarAsync(reglas, await modulosActivos.ObtenerAsync(ct), contratados, ct));
}

internal static class ModulosDto
{
    public static async Task<IReadOnlyList<ModuloDto>> ArmarAsync(
        ReglasDeModulos reglas, IReadOnlyList<string> activos, IModulosContratados contratados, CancellationToken ct)
    {
        var modulos = new List<ModuloDto>();
        foreach (var m in reglas.Manifiestos)
        {
            modulos.Add(new ModuloDto(
                m.Clave,
                m.Nombre,
                m.Descripcion,
                m.EsBase,
                activos.Contains(m.Clave),
                m.Dependencias,
                m.EsBase || await contratados.IncluyeAsync(m.Clave, ct)));
        }

        return modulos;
    }
}
