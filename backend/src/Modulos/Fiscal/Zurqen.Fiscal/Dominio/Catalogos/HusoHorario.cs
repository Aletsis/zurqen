using System.Globalization;

namespace Zurqen.Fiscal.Dominio.Catalogos;

/// <summary>
/// El huso horario de un código postal, como lo describe <c>c_CodigoPostal</c>: su diferencia con UTC y, donde hay horario de
/// verano, cuándo empieza y termina ("Marzo", "Segundo domingo", "02:00").
/// </summary>
public sealed class HusoHorario
{
    private readonly TimeSpan invierno;
    private readonly TimeSpan verano;
    private readonly Cambio? inicioDelVerano;
    private readonly Cambio? finDelVerano;

    private HusoHorario(TimeSpan invierno, TimeSpan verano, Cambio? inicioDelVerano, Cambio? finDelVerano)
    {
        this.invierno = invierno;
        this.verano = verano;
        this.inicioDelVerano = inicioDelVerano;
        this.finDelVerano = finDelVerano;
    }

    /// <summary>
    /// Lanza <see cref="FormatException"/> si el SAT los escribe de una forma que no se conoce: adivinar la hora daría un CFDI
    /// con la fecha equivocada.
    /// </summary>
    public static HusoHorario De(IReadOnlyDictionary<string, string> atributos)
    {
        var invierno = Diferencia(atributos, "inviernoDiferencia");
        var verano = Diferencia(atributos, "veranoDiferencia");
        if (verano < invierno)
        {
            // El horario de verano siempre adelanta el reloj. El SAT las trae al revés en la frontera de Chihuahua (-7 en verano y
            // -6 en invierno), donde Ciudad Juárez tiene -6 en verano y -7 en invierno.
            (invierno, verano) = (verano, invierno);
        }

        return new HusoHorario(invierno, verano, Cambio.De(atributos, "verano"), Cambio.De(atributos, "invierno"));
    }

    /// <summary>La hora de ese instante en el código postal, sin fracciones de segundo.</summary>
    public DateTime HoraLocal(DateTimeOffset instante)
    {
        var enInvierno = instante.UtcDateTime + invierno;
        var enVerano = instante.UtcDateTime + verano;
        // Cada cambio ocurre a la hora que marcaba el reloj hasta ese momento.
        var local = inicioDelVerano is not null
            && finDelVerano is not null
            && enInvierno >= inicioDelVerano.En(enInvierno.Year)
            && enVerano < finDelVerano.En(enInvierno.Year)
                ? enVerano
                : enInvierno;
        return new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second);
    }

    private static TimeSpan Diferencia(IReadOnlyDictionary<string, string> atributos, string nombre) =>
        atributos.TryGetValue(nombre, out var horas) && int.TryParse(horas, CultureInfo.InvariantCulture, out var n)
            ? TimeSpan.FromHours(n)
            : throw NoSeEntiende(nombre, horas);

    private static FormatException NoSeEntiende(string nombre, string? valor) =>
        new($"No se entiende {nombre} en c_CodigoPostal: «{valor}».");

    /// <summary>El domingo en que cambia la hora.</summary>
    private sealed record Cambio(int Mes, int Domingo, TimeSpan Hora)
    {
        /// <summary>null si el código postal no cambia de hora.</summary>
        public static Cambio? De(IReadOnlyDictionary<string, string> atributos, string estacion)
        {
            if (!atributos.TryGetValue($"{estacion}Mes", out var mes))
            {
                return null;
            }

            var dia = atributos.GetValueOrDefault($"{estacion}Dia");
            var hora = atributos.GetValueOrDefault($"{estacion}Hora");
            // Escritos aquí y no tomados de la cultura: un servidor sin idiomas instalados los daría en inglés.
            var numeroDeMes = 1 + Array.IndexOf(
                ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"],
                mes.ToLowerInvariant());
            var domingo = dia?.ToLowerInvariant() switch
            {
                "primer domingo" => 1,
                "segundo domingo" => 2,
                "tercer domingo" => 3,
                "cuarto domingo" => 4,
                _ => throw NoSeEntiende($"{estacion}Dia", dia),
            };
            return numeroDeMes == 0
                ? throw NoSeEntiende($"{estacion}Mes", mes)
                : new Cambio(
                    numeroDeMes,
                    domingo,
                    TimeSpan.TryParse(hora, CultureInfo.InvariantCulture, out var h) ? h : throw NoSeEntiende($"{estacion}Hora", hora));
        }

        public DateTime En(int anio)
        {
            var primero = new DateTime(anio, Mes, 1);
            var primerDomingo = primero.AddDays((7 - (int)primero.DayOfWeek) % 7);
            return primerDomingo.AddDays(7 * (Domingo - 1)) + Hora;
        }
    }
}
