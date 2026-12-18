using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Permisos;

namespace Zurqen.Nucleo.Dominio.Permisos;

/// <summary>
/// Los permisos que publica el Núcleo en su manifiesto (RF-NUC-03; S2, D9), en el orden en que se muestran: por grupo
/// y, dentro de cada grupo, como en <see cref="PermisoDelNucleo"/>. Una prueba falla si alguno no está declarado.
/// </summary>
public static class DeclaracionesDelNucleo
{
    public const string Empresa = "Empresa";
    public const string UsuariosYSeguridad = "Usuarios y seguridad";
    public const string Facturacion = "Facturación";

    public static IReadOnlyList<DeclaracionDePermiso> Todas =>
    [
        D(PermisoDelNucleo.ConfigurarEmpresa, Empresa, "Configurar la empresa",
            "Datos fiscales, logotipo y preferencias de la empresa."),
        D(PermisoDelNucleo.ConfigurarCertificados, Empresa, "Configurar CSD y e.firma",
            "Subir y reemplazar los certificados para timbrar y para descargar del SAT."),
        D(PermisoDelNucleo.AdministrarModulos, Empresa, "Administrar módulos",
            "Activar y desactivar los módulos que usa la empresa."),
        D(PermisoDelNucleo.AdministrarUsuarios, UsuariosYSeguridad, "Administrar usuarios",
            "Dar de alta personas, restablecer su contraseña y su segundo factor, y desactivarlas."),
        D(PermisoDelNucleo.EditarDatosDePersonas, UsuariosYSeguridad, "Editar datos de personas",
            "Cambiar el nombre, los apellidos, el número de empleado y las funciones de las personas."),
        D(PermisoDelNucleo.ConfigurarPermisos, UsuariosYSeguridad, "Configurar funciones y permisos",
            "Decidir qué puede hacer cada función y a cuál se le exige segundo factor."),
        D(PermisoDelNucleo.VerBitacora, UsuariosYSeguridad, "Ver la bitácora",
            "Consultar quién hizo cada movimiento en la empresa, cuándo y desde dónde.",
            PlantillasConPermiso.Administracion),
        D(PermisoDelNucleo.AdministrarSeries, Facturacion, "Administrar series de folios",
            "Crear, editar y desactivar las series de cada sucursal y elegir la predeterminada.", PlantillasConPermiso.Administracion),
        D(PermisoDelNucleo.VerFacturas, Facturacion, "Ver facturas",
            "Consultar las facturas emitidas y descargar su XML y su PDF.", PlantillasConPermiso.Administracion),
        D(PermisoDelNucleo.Timbrar, Facturacion, "Timbrar facturas",
            "Sellar las facturas y enviarlas al PAC.", PlantillasConPermiso.Administracion),
        D(PermisoDelNucleo.Cancelar, Facturacion, "Cancelar facturas",
            "Solicitar ante el SAT la cancelación de facturas.", PlantillasConPermiso.Administracion),
    ];

    private static DeclaracionDePermiso D(
        PermisoDelNucleo permiso,
        string grupo,
        string nombre,
        string descripcion,
        PlantillasConPermiso porOmision = PlantillasConPermiso.Ninguna) =>
        new(Permiso.De(permiso), grupo, nombre, descripcion, porOmision);
}
