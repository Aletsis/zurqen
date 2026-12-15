using DominioSeries = Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Atajos para armar entidades válidas en las pruebas.</summary>
internal static class Crear
{
    public static DominioSeries.Prefijo Prefijo(string valor) => DominioSeries.Prefijo.Crear(valor).Valor;

    public static DominioSeries.Serie Serie(
        string prefijo, DominioSeries.TipoDocumento tipo = DominioSeries.TipoDocumento.Cotizacion) =>
        DominioSeries.Serie.Crear(tipo, Prefijo(prefijo)).Valor;
}
