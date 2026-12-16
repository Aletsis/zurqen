using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Dominio.Funciones;

/// <summary>
/// Función que una empresa da a sus personas (RF-NUC-03, S1 D4). Cada empresa define las suyas; hoy nace con
/// Ventas, Administración y Dirección (<see cref="DeSistema"/>). Sus permisos salen de la <see cref="Plantilla"/> más
/// los ajustes de la empresa, así que un permiso nuevo toma el valor de la plantilla sin migrar datos.
/// </summary>
public sealed class Funcion : EntidadDeEmpresa
{
    public const int LargoMaximoDelNombre = 60;

    /// <summary>Para EF Core.</summary>
    private Funcion()
    {
        Nombre = string.Empty;
    }

    private Funcion(string nombre, Plantilla? plantilla)
    {
        Nombre = nombre;
        Plantilla = plantilla;
        SegundoFactorObligatorio = plantilla == Funciones.Plantilla.Direccion;
    }

    public string Nombre { get; private set; }

    /// <summary>Sin plantilla, la función empieza sin permisos.</summary>
    public Plantilla? Plantilla { get; private set; }

    /// <summary>RF-NUC-02 (S1 D6): quien la tiene debe activar el segundo factor antes de usar ZURQEN.</summary>
    public bool SegundoFactorObligatorio { get; private set; }

    /// <summary>La función de sistema de cada empresa: conserva los candados y nunca deja de exigir segundo factor.</summary>
    public bool EsDireccion => Plantilla == Funciones.Plantilla.Direccion;

    public static Resultado<Funcion> Crear(string? nombre, Plantilla? plantilla)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            return ErrorDeValidacion.EnCampo("nombre", MensajesDeFunciones.NombreRequerido);
        }

        if (limpio.Length > LargoMaximoDelNombre)
        {
            return ErrorDeValidacion.EnCampo("nombre", MensajesDeFunciones.NombreMuyLargo);
        }

        if (plantilla is { } valor && !Enum.IsDefined(valor))
        {
            return ErrorDeValidacion.EnCampo("plantilla", MensajesDeFunciones.PlantillaNoValida);
        }

        return new Funcion(limpio, plantilla);
    }

    /// <summary>Las tres funciones con las que nace cada empresa, en este orden.</summary>
    public static IReadOnlyList<Funcion> DeSistema() =>
    [
        new("Ventas", Funciones.Plantilla.Ventas),
        new("Administración", Funciones.Plantilla.Administracion),
        new("Dirección", Funciones.Plantilla.Direccion),
    ];

    /// <summary>
    /// Orden para mostrar: las de plantilla en el orden de <see cref="Funciones.Plantilla"/> (Ventas, Administración,
    /// Dirección) y después las demás por nombre. Los UUID v7 creados en el mismo milisegundo no garantizan orden.
    /// </summary>
    public static IReadOnlyList<Funcion> EnOrden(IEnumerable<Funcion> funciones) =>
        funciones
            .OrderBy(f => f.Plantilla is null)
            .ThenBy(f => f.Plantilla)
            .ThenBy(f => f.Nombre, StringComparer.CurrentCulture)
            .ThenBy(f => f.Id)
            .ToList();

    /// <summary>Dirección siempre lo exige (candado de D5); para las demás lo decide la empresa.</summary>
    public Resultado ExigirSegundoFactor(bool obligatorio)
    {
        if (EsDireccion && !obligatorio)
        {
            return new ErrorDeRegla(MensajesDeFunciones.SegundoFactorDeDireccion);
        }

        SegundoFactorObligatorio = obligatorio;
        return Resultado.Exito();
    }
}
