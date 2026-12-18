using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zurqen.Compartido.Aplicacion.Cifrado;
using Zurqen.Compartido.Infraestructura.Cifrado;

namespace Zurqen.Compartido.Composicion;

/// <summary>De dónde sale la llave maestra que cifra el CSD y la e.firma (RNF-SEG-03; S2, D5).</summary>
public static class LlaveMaestraDelHost
{
    /// <summary>Carpeta con un archivo por versión. Obligatoria fuera de desarrollo, la misma en la API y el Worker.</summary>
    public const string ClaveDeCarpeta = "Zurqen:LlaveMaestra:Carpeta";

    /// <summary>La llave en base64, para <c>dotnet user-secrets</c>. Solo en desarrollo.</summary>
    public const string ClaveDeValor = "Zurqen:LlaveMaestra:Valor";

    /// <summary>
    /// Registra el cifrado de secretos. Fuera de desarrollo lee la carpeta al arrancar y, si algo está mal, el host no
    /// arranca. En desarrollo la llave se lee al usarla: sin ella todo funciona menos subir certificados.
    /// </summary>
    public static void AgregarLlaveMaestra(this IHostApplicationBuilder builder)
    {
        var carpeta = builder.Configuration[ClaveDeCarpeta];
        var valor = builder.Configuration[ClaveDeValor];
        builder.Services.AddSingleton<ICifradorDeSecretos, CifradorDeSobre>();

        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddSingleton<IProveedorLlaves>(_ => EnDesarrollo(carpeta, valor));
            return;
        }

        if (!string.IsNullOrWhiteSpace(valor))
        {
            throw new InvalidOperationException(
                $"{ClaveDeValor} solo se usa en desarrollo: la configuración queda a la vista de más personas que un "
                + $"archivo. Guarda la llave maestra en la carpeta de {ClaveDeCarpeta}.");
        }

        if (string.IsNullOrWhiteSpace(carpeta))
        {
            throw new InvalidOperationException(
                $"Falta {ClaveDeCarpeta}: la carpeta con la llave maestra que cifra el CSD y la e.firma. Defínela fuera "
                + "del repositorio, legible solo por el usuario del servicio, la misma en la API y el Worker.");
        }

        builder.Services.AddSingleton<IProveedorLlaves>(DeCarpeta(carpeta));
    }

    private static LlavesMaestras EnDesarrollo(string? carpeta, string? valor)
    {
        if (!string.IsNullOrWhiteSpace(carpeta))
        {
            return DeCarpeta(carpeta);
        }

        return string.IsNullOrWhiteSpace(valor)
            ? throw new InvalidOperationException(
                $"Falta {ClaveDeValor}. En desarrollo, defínela con dotnet user-secrets (ver README).")
            : LlavesMaestras.DeValor(valor, ClaveDeValor);
    }

    private static LlavesMaestras DeCarpeta(string carpeta) => Path.IsPathFullyQualified(carpeta)
        ? LlavesMaestras.DeCarpeta(carpeta)
        : throw new InvalidOperationException($"{ClaveDeCarpeta} vale \"{carpeta}\"; debe ser una ruta absoluta.");
}
