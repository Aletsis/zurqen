using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// Lo que se captura de un cliente (RF-COM-01). Solo el nombre es obligatorio: a un prospecto, o a quien no pide factura,
/// se le cotiza y vende sin sus <see cref="DatosFiscales"/>.
/// </summary>
public sealed record DatosDeCliente
{
    public const int LongitudMaximaDeNombre = 300;

    private DatosDeCliente(string nombre, DatosFiscales? fiscales, CorreoElectronico? correo, string? telefono)
    {
        Nombre = nombre;
        Fiscales = fiscales;
        Correo = correo;
        Telefono = telefono;
    }

    /// <summary>Como lo conoce la empresa; puede ser distinto del fiscal.</summary>
    public string Nombre { get; }

    /// <summary>null si todavía no se le puede facturar.</summary>
    public DatosFiscales? Fiscales { get; }

    public CorreoElectronico? Correo { get; }

    /// <summary>Solo los 10 dígitos.</summary>
    public string? Telefono { get; }

    /// <param name="fiscales">
    /// null si no se capturaron; si se capturaron, sus errores salen junto con los demás.
    /// </param>
    public static Resultado<DatosDeCliente> Crear(
        string? nombre, Resultado<DatosFiscales>? fiscales, string? correo, string? telefono)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        var correoValido = string.IsNullOrWhiteSpace(correo) ? null : CorreoElectronico.Crear(correo);
        var (digitos, errorDelTelefono) = ReglasDeTelefono.Revisar(telefono, "telefono");

        var errorDelNombre = limpio.Length is 0 or > LongitudMaximaDeNombre
            ? ErrorDeValidacion.EnCampo("nombre", "El nombre es obligatorio y admite hasta 300 caracteres.")
            : null;

        return ErrorDeValidacion.Unir(errorDelNombre, correoValido?.Error, errorDelTelefono, fiscales?.Error) is { } error
            ? error
            : new DatosDeCliente(limpio, fiscales?.Valor, correoValido?.Valor, digitos);
    }
}
