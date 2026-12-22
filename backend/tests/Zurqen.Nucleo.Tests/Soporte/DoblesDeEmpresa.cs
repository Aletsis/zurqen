using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Claves como las del SAT, con los atributos que usa el Núcleo.</summary>
internal static class Claves
{
    public static ClaveSat Regimen601 => Regimen("601", "General de Ley Personas Morales", fisica: false, moral: true);

    public static ClaveSat Regimen612 =>
        Regimen("612", "Personas Físicas con Actividades Empresariales y Profesionales", fisica: true, moral: false);

    public static ClaveSat Regimen626 => Regimen("626", "Régimen Simplificado de Confianza", fisica: true, moral: true);

    public static ClaveSat CodigoPostal(string clave) =>
        new(clave, "Nuevo León", new DateOnly(2022, 1, 1), null, new Dictionary<string, string>());

    private static ClaveSat Regimen(string clave, string descripcion, bool fisica, bool moral) =>
        new(clave, descripcion, new DateOnly(2022, 1, 1), null, new Dictionary<string, string>
        {
            ["fisica"] = fisica ? "true" : "false",
            ["moral"] = moral ? "true" : "false",
        });
}

/// <summary>Catálogos con tres regímenes y dos códigos postales; recuerda en qué fecha se consultó.</summary>
internal sealed class CatalogosFalsos : ICatalogosSat
{
    public List<DateOnly> Fechas { get; } = [];

    public Task<ClaveSat?> ObtenerVigenteAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
    {
        Fechas.Add(fecha);
        ClaveSat[] claves = catalogo switch
        {
            CatalogoSat.RegimenFiscal => [Claves.Regimen601, Claves.Regimen612, Claves.Regimen626],
            CatalogoSat.CodigoPostal => [Claves.CodigoPostal("64000"), Claves.CodigoPostal("06600")],
            _ => [],
        };
        return Task.FromResult(claves.SingleOrDefault(c => c.Clave == clave));
    }

    public async Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct) =>
        await ObtenerVigenteAsync(catalogo, clave, fecha, ct) is { } vigente ? [vigente] : [];
}

/// <summary>Almacén de archivos en memoria.</summary>
internal sealed class ArchivosEnMemoria : IAlmacenArchivos
{
    public Dictionary<string, byte[]> Guardados { get; } = [];

    public Task GuardarAsync(string clave, ReadOnlyMemory<byte> contenido, CancellationToken ct)
    {
        Guardados[clave] = contenido.ToArray();
        return Task.CompletedTask;
    }

    public Task<byte[]?> LeerAsync(string clave, CancellationToken ct) =>
        Task.FromResult(Guardados.GetValueOrDefault(clave));

    public Task BorrarAsync(string clave, CancellationToken ct)
    {
        Guardados.Remove(clave);
        return Task.CompletedTask;
    }
}
