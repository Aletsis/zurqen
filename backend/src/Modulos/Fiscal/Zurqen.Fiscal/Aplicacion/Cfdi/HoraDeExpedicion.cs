using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Fiscal.Dominio.Catalogos;

namespace Zurqen.Fiscal.Aplicacion.Cfdi;

/// <summary>Lee el huso horario del catálogo del SAT y no del sistema: es el que usa quien valida el CFDI.</summary>
public sealed class HoraDeExpedicion(IConsultaDeCatalogos consulta, TimeProvider reloj) : IHoraDeExpedicion
{
    public async Task<DateTime?> AhoraAsync(string codigoPostal, CancellationToken ct)
    {
        var filas = await consulta.ObtenerVigentesAsync(
            CatalogoSat.CodigoPostal, codigoPostal, FechaDeMexico.Hoy(reloj), ct);
        return filas is [var fila, ..] ? HusoHorario.De(fila.Atributos).HoraLocal(reloj.GetUtcNow()) : null;
    }
}
