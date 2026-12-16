namespace Zurqen.Nucleo.Aplicacion.SegundoFactor;

/// <summary>Clave nueva del segundo factor: cifrada para guardarla y en Base32 para la app de autenticación.</summary>
public sealed record ClaveDeAutenticador(string Cifrada, string ParaLaApp);

/// <summary>Códigos de un solo uso por tiempo (TOTP, RFC 6238): 6 dígitos que cambian cada 30 segundos.</summary>
public interface IAutenticadorTotp
{
    ClaveDeAutenticador NuevaClave();

    /// <summary>
    /// El paso de 30 segundos con que coincide el código (se aceptan el actual, el anterior y el siguiente, por la
    /// diferencia de reloj del teléfono), o null si no coincide.
    /// </summary>
    long? Verificar(string claveCifrada, string codigo);
}

/// <summary>Códigos de recuperación de un solo uso para entrar sin el teléfono.</summary>
public interface ICodigosDeRecuperacion
{
    /// <summary>Códigos nuevos en claro: se muestran una sola vez y se guardan solo cifrados.</summary>
    IReadOnlyList<string> Generar();

    /// <summary>Cifrado con que se guarda y se busca un código; ignora mayúsculas, espacios y guiones.</summary>
    string Cifrar(string codigo);
}
