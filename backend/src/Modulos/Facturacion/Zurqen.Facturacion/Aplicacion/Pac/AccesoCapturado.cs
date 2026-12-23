using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Dominio.Pac;

namespace Zurqen.Facturacion.Aplicacion.Pac;

/// <summary>Lo capturado, ya revisado. Tampoco es un record: lleva la contraseña.</summary>
internal sealed class AccesoCapturado
{
    private AccesoCapturado(
        IProveedorTimbrado proveedor, AmbienteDelPac ambiente, FormaDeAcceso acceso, string? usuario, string? secreto)
    {
        (Proveedor, Ambiente, Acceso, Usuario, Secreto) = (proveedor, ambiente, acceso, usuario, secreto);
    }

    public IProveedorTimbrado Proveedor { get; }

    public AmbienteDelPac Ambiente { get; }

    public FormaDeAcceso Acceso { get; }

    public string? Usuario { get; }

    /// <summary>null: el que ya tiene la cuenta activa.</summary>
    public string? Secreto { get; }

    /// <summary>Si es una cuenta del mismo PAC y ambiente.</summary>
    public bool EsDe(CuentaDePac cuenta) => (cuenta.Proveedor, cuenta.Ambiente) == (Proveedor.Clave, Ambiente);

    /// <param name="activa">Su contraseña se conserva si llega vacía y nada más cambió.</param>
    public static Resultado<AccesoCapturado> Revisar(PacCapturado datos, IProveedoresDePac proveedores, CuentaDePac? activa)
    {
        var proveedor = proveedores.Todos.SingleOrDefault(p => p.Clave == datos.Proveedor);
        var conUsuario = datos.Acceso == FormaDeAcceso.UsuarioYContrasena;
        var usuario = conUsuario ? datos.Usuario?.Trim() : null;
        // Un token se copia y pega: los espacios de los lados no son suyos. En una contraseña sí podrían serlo.
        var secreto = conUsuario ? datos.Secreto : datos.Secreto?.Trim();
        var conserva = string.IsNullOrEmpty(secreto)
            && activa?.Secreto is not null
            && (activa.Proveedor, activa.Ambiente, activa.Acceso, activa.Usuario)
                == (datos.Proveedor, datos.Ambiente, datos.Acceso, usuario);

        return ErrorDeValidacion.Unir(
            proveedor is null ? ErrorDeValidacion.EnCampo("proveedor", "Elige el PAC.") : null,
            proveedor is null ? null : RevisarAmbiente(proveedor, datos.Ambiente, proveedores),
            proveedor is null || (datos.Acceso is { } forma && proveedor.FormasDeAcceso.Contains(forma))
                ? null
                : ErrorDeValidacion.EnCampo("acceso", $"Elige cómo entra la empresa a {proveedor.Nombre}."),
            conUsuario ? RevisarUsuario(usuario) : null,
            conserva ? null : RevisarSecreto(secreto, conUsuario ? "la contraseña" : "el token")) is { } error
            ? error
            : new AccesoCapturado(proveedor!, datos.Ambiente!.Value, datos.Acceso!.Value, usuario, conserva ? null : secreto);
    }

    private static ErrorDeValidacion? RevisarAmbiente(
        IProveedorTimbrado proveedor, AmbienteDelPac? ambiente, IProveedoresDePac proveedores) =>
        ambiente switch
        {
            null => ErrorDeValidacion.EnCampo("ambiente", "Elige el ambiente."),
            { } a when proveedores.AmbientesDe(proveedor).Contains(a) => null,
            _ => ErrorDeValidacion.EnCampo("ambiente", $"Ese ambiente de {proveedor.Nombre} no está habilitado en este servidor."),
        };

    private static ErrorDeValidacion? RevisarUsuario(string? usuario) =>
        usuario?.Length switch
        {
            null or 0 => ErrorDeValidacion.EnCampo("usuario", "Escribe el usuario de la cuenta en el PAC."),
            > CuentaDePac.LongitudMaximaDelUsuario => ErrorDeValidacion.EnCampo(
                "usuario", $"El usuario no puede pasar de {CuentaDePac.LongitudMaximaDelUsuario} caracteres."),
            _ => null,
        };

    private static ErrorDeValidacion? RevisarSecreto(string? secreto, string nombre) =>
        secreto?.Length switch
        {
            null or 0 => ErrorDeValidacion.EnCampo("secreto", $"Escribe {nombre} de la cuenta en el PAC."),
            > CuentaDePac.LongitudMaximaDelSecreto => ErrorDeValidacion.EnCampo(
                "secreto", $"No puede pasar de {CuentaDePac.LongitudMaximaDelSecreto} caracteres."),
            _ => null,
        };
}
