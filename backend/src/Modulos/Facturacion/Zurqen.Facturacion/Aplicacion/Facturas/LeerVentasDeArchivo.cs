using System.Globalization;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Facturas;

namespace Zurqen.Facturacion.Aplicacion.Facturas;

/// <summary>Un renglón de una hoja de cálculo o de un CSV.</summary>
/// <param name="Numero">El que se ve al abrir el archivo, desde 1.</param>
/// <param name="Celdas">Texto, número o fecha; null si está vacía.</param>
public sealed record FilaDeArchivo(int Numero, IReadOnlyList<object?> Celdas);

public interface ILectorDeHojas
{
    /// <summary>
    /// Los renglones con algo escrito de la primera hoja. El tipo se decide por el contenido: Excel (.xlsx o .xls) o, si no, CSV.
    /// </summary>
    /// <param name="maximo">Deja de leer después de estos renglones.</param>
    /// <returns>null si no se puede leer.</returns>
    IReadOnlyList<FilaDeArchivo>? Leer(byte[] contenido, int maximo);
}

/// <summary>
/// Lee las ventas de un archivo y las revisa completas, sin guardar nada (RF-FAC-15): si algo está mal, dice en qué filas y por qué.
/// Quien captura las ve antes de guardar la factura.
/// </summary>
/// <param name="SucursalId">Si se conoce, también revisa que no estén en otra factura global.</param>
/// <param name="FacturaId">La que se edita, si ya existe.</param>
public sealed record LeerVentasDeArchivo(byte[] Contenido, Guid? SucursalId, Guid? FacturaId);

/// <param name="Totales">De las ventas del archivo.</param>
public sealed record VentasDeArchivoDto(IReadOnlyList<VentaDto> Ventas, TotalesDto Totales);

public sealed class LeerVentasDeArchivoManejador(ILectorDeHojas lector, PreparacionDeFacturaGlobal preparacion)
    : IManejador<LeerVentasDeArchivo, VentasDeArchivoDto>
{
    public const int BytesMaximos = 2 * 1024 * 1024;

    /// <summary>Con más, conviene corregir el archivo y volver a subirlo.</summary>
    public const int ErroresMaximos = 50;

    private const string Campo = "archivo";

    public async Task<Resultado<VentasDeArchivoDto>> ManejarAsync(LeerVentasDeArchivo comando, CancellationToken ct)
    {
        if (comando.Contenido.Length is 0 or > BytesMaximos)
        {
            return ErrorDeValidacion.EnCampo(Campo, "Elige un archivo de Excel o CSV de hasta 2 MB.");
        }

        // El encabezado y una de más, para poder decir que son demasiadas.
        if (lector.Leer(comando.Contenido, PreparacionDeFacturaGlobal.Maximo + 2) is not { } filas)
        {
            return ErrorDeValidacion.EnCampo(Campo, "No se pudo leer el archivo. Guárdalo como Excel (.xlsx) o CSV y vuelve a subirlo.");
        }

        if (filas.Count == 0 || Columnas(filas[0]) is not { } columnas)
        {
            return ErrorDeValidacion.EnCampo(Campo, "La primera fila debe llevar los encabezados Folio, Total e IVA.");
        }

        var datos = filas.Skip(1).ToList();
        var ventas = datos.Select(f => new VentaCapturada(
            Folio(Celda(f, columnas.Folio)), Total(Celda(f, columnas.Total)), Iva(Celda(f, columnas.Iva)))).ToList();
        var preparadas = await preparacion.PrepararVentasAsync(ventas, comando.SucursalId, comando.FacturaId, ct);
        if (preparadas.Error is ErrorDeValidacion invalidas)
        {
            return PorFila(invalidas, datos);
        }

        return new VentasDeArchivoDto(
            [.. ventas.Zip(preparadas.Valor.Partidas, (v, p) => new VentaDto(
                p.Producto.NumeroIdentificacion!, MontoEnTexto.Escribir(MontoEnTexto.Leer(v.Total, 12, 2)!.Value), v.Iva!.Value))],
            TotalesDto.De(preparadas.Valor.Documento));
    }

    /// <summary>De "ventas.0.total" a "Fila 2: …", en el orden del archivo.</summary>
    private static ErrorDeValidacion PorFila(ErrorDeValidacion error, IReadOnlyList<FilaDeArchivo> datos)
    {
        var mensajes = error.Errores
            .Select(e => (Fila: e.Key.Split('.') is [_, var i, _] ? datos[int.Parse(i, CultureInfo.InvariantCulture)].Numero : 0, e.Value))
            .OrderBy(e => e.Fila)
            .SelectMany(e => e.Value.Select(m => e.Fila == 0 ? m : $"Fila {e.Fila}: {m}"))
            .ToList();
        var sobran = mensajes.Count - ErroresMaximos;
        return new ErrorDeValidacion(new Dictionary<string, string[]>
        {
            [Campo] = sobran > 0 ? [.. mensajes.Take(ErroresMaximos), $"Y {sobran} más."] : [.. mensajes],
        });
    }

    private static (int Folio, int Total, int Iva)? Columnas(FilaDeArchivo encabezado)
    {
        var nombres = encabezado.Celdas.Select(c => TextoDeBusqueda.Normalizar(c as string)).ToList();
        var (folio, total, iva) = (nombres.IndexOf("folio"), nombres.IndexOf("total"), nombres.IndexOf("iva"));
        return folio < 0 || total < 0 || iva < 0 ? null : (folio, total, iva);
    }

    private static object? Celda(FilaDeArchivo fila, int columna) => fila.Celdas.ElementAtOrDefault(columna);

    /// <summary>Excel guarda 1024 como número.</summary>
    private static string? Folio(object? celda) => celda switch
    {
        double numero => ((decimal)numero).ToString("0.############", CultureInfo.InvariantCulture),
        _ => celda?.ToString(),
    };

    private static string? Total(object? celda) => celda switch
    {
        // decimal conserva los 15 dígitos que Excel muestra, sin el error del binario.
        double and >= 0 and < 1e12 => ((decimal)(double)celda).ToString("0.############", CultureInfo.InvariantCulture),
        string texto => texto.Replace("$", "").Trim(),
        _ => null,
    };

    /// <summary>"16", "16 %", 0.16 (así guarda Excel un 16 %) o "Exento".</summary>
    private static IvaDeVenta? Iva(object? celda)
    {
        var texto = celda is double numero
            ? ((decimal)numero).ToString("0.####", CultureInfo.InvariantCulture)
            : TextoDeBusqueda.Normalizar(celda as string).Replace("%", "").Trim();
        return texto switch
        {
            "16" or "0.16" => IvaDeVenta.Tasa16,
            "8" or "0.08" => IvaDeVenta.Tasa8,
            "0" => IvaDeVenta.Tasa0,
            "exento" => IvaDeVenta.Exento,
            _ => null,
        };
    }
}
