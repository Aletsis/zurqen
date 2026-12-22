using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Dominio.Usuarios;
using DominioSeries = Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Atajos para armar entidades válidas en las pruebas.</summary>
internal static class Crear
{
    public static DominioSeries.Prefijo Prefijo(string valor) => DominioSeries.Prefijo.Crear(valor).Valor;

    /// <summary>Serie activa que no es la predeterminada; sin sucursal, de una que no está guardada.</summary>
    public static DominioSeries.Serie Serie(
        string prefijo,
        TipoDocumento tipo = TipoDocumento.Cotizacion,
        Sucursal? sucursal = null,
        bool predeterminada = false) =>
        DominioSeries.Serie.Crear(sucursal ?? Sucursal(), tipo, Prefijo(prefijo), !predeterminada).Valor;

    public static Usuario Usuario(string correo = "ana@empresa.mx", string? contrasena = null)
    {
        var usuario = Nucleo.Dominio.Usuarios.Usuario.Crear(correo, "Ana", "López", null).Valor;
        if (contrasena is not null)
        {
            usuario.CambiarContrasena(new ContrasenasFalsas().Cifrar(usuario, contrasena));
        }

        return usuario;
    }

    /// <summary>Persona con el segundo factor activo (paso 1000) y los códigos de recuperación de <see cref="CodigosFalsos"/>.</summary>
    public static Usuario ConSegundoFactor(string correo = "ana@empresa.mx")
    {
        var usuario = Usuario(correo);
        usuario.PrepararSegundoFactor("cifrada-1");
        var codigos = new CodigosFalsos();
        usuario.ActivarSegundoFactor(1000, CodigosFalsos.Generados.Select(codigos.Cifrar));
        return usuario;
    }

    public static Empresa Empresa() => Nucleo.Dominio.Empresas.Empresa.Crear("ABC010101AB1", "ABC SA DE CV", "601", "64000").Valor;

    public static Sucursal Sucursal(string clave = "NORTE", string nombre = "Sucursal Norte", string cp = "64000") =>
        Nucleo.Dominio.Sucursales.Sucursal.Crear(DatosDeSucursal(clave, nombre, cp));

    public static DatosDeSucursal DatosDeSucursal(string clave = "NORTE", string nombre = "Sucursal Norte", string cp = "64000") =>
        Nucleo.Dominio.Sucursales.DatosDeSucursal.Crear(clave, nombre, Capturada(cp), Claves.CodigoPostal(cp)).Valor;

    /// <summary>Una dirección completa, como se captura.</summary>
    public static DireccionCapturada Capturada(string? cp = "64000") =>
        new("Av. Juárez", "12", "4B", "Centro", cp, "Monterrey");

    /// <summary><see cref="Capturada"/> ya validada.</summary>
    public static Direccion Direccion(string cp = "64000") =>
        Compartido.Dominio.Direccion.Crear(Capturada(cp), Claves.CodigoPostal(cp)).Valor;
}
