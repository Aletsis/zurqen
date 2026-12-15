using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Usuarios;
using DominioSeries = Zurqen.Nucleo.Dominio.Series;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Atajos para armar entidades válidas en las pruebas.</summary>
internal static class Crear
{
    public static DominioSeries.Prefijo Prefijo(string valor) => DominioSeries.Prefijo.Crear(valor).Valor;

    public static DominioSeries.Serie Serie(
        string prefijo, DominioSeries.TipoDocumento tipo = DominioSeries.TipoDocumento.Cotizacion) =>
        DominioSeries.Serie.Crear(tipo, Prefijo(prefijo)).Valor;

    public static Usuario Usuario(string correo = "ana@empresa.mx", string? contrasena = null)
    {
        var usuario = Nucleo.Dominio.Usuarios.Usuario.Crear(correo, "Ana López").Valor;
        if (contrasena is not null)
        {
            usuario.CambiarContrasena(new ContrasenasFalsas().Cifrar(usuario, contrasena));
        }

        return usuario;
    }

    public static Empresa Empresa() => Nucleo.Dominio.Empresas.Empresa.Crear("ABC010101AB1", "ABC SA DE CV", "601", "64000").Valor;
}
