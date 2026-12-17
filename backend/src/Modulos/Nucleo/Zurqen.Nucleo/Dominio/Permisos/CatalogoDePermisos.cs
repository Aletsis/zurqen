using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>Cómo se presenta un permiso en Configuración › Funciones y permisos.</summary>
public sealed record DescripcionDePermiso(Permiso Permiso, string Grupo, string Nombre, string Descripcion);

/// <summary>
/// Nombre, grupo y descripción de cada permiso (RF-NUC-03). La pantalla los dibuja tal como llegan, así que un permiso
/// nuevo se agrega solo aquí y en las plantillas; una prueba falla si alguno no tiene su descripción.
/// </summary>
public static class CatalogoDePermisos
{
    public const string Empresa = "Empresa";
    public const string UsuariosYSeguridad = "Usuarios y seguridad";
    public const string Facturacion = "Facturación";

    /// <summary>En el orden en que se muestran: por grupo y, dentro de cada grupo, como en <see cref="Permiso"/>.</summary>
    public static readonly IReadOnlyList<DescripcionDePermiso> Todos =
    [
        new(Permiso.ConfigurarEmpresa, Empresa, "Configurar la empresa",
            "Datos fiscales, logotipo y preferencias de la empresa."),
        new(Permiso.ConfigurarCertificados, Empresa, "Configurar CSD y e.firma",
            "Subir y reemplazar los certificados para timbrar y para descargar del SAT."),
        new(Permiso.AdministrarUsuarios, UsuariosYSeguridad, "Administrar usuarios",
            "Dar de alta personas, restablecer su contraseña y su segundo factor, y desactivarlas."),
        new(Permiso.EditarDatosDePersonas, UsuariosYSeguridad, "Editar datos de personas",
            "Cambiar el nombre, los apellidos, el número de empleado y las funciones de las personas."),
        new(Permiso.ConfigurarPermisos, UsuariosYSeguridad, "Configurar funciones y permisos",
            "Decidir qué puede hacer cada función y a cuál se le exige segundo factor."),
        new(Permiso.VerBitacora, UsuariosYSeguridad, "Ver la bitácora",
            "Consultar quién hizo cada movimiento en la empresa, cuándo y desde dónde."),
        new(Permiso.AdministrarSeries, Facturacion, "Administrar series de folios",
            "Crear series y consultar sus folios."),
        new(Permiso.VerFacturas, Facturacion, "Ver facturas",
            "Consultar las facturas emitidas y descargar su XML y su PDF."),
        new(Permiso.Timbrar, Facturacion, "Timbrar facturas",
            "Sellar las facturas y enviarlas al PAC."),
        new(Permiso.Cancelar, Facturacion, "Cancelar facturas",
            "Solicitar ante el SAT la cancelación de facturas."),
    ];
}
