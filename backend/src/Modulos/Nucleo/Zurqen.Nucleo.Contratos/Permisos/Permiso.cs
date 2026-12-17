namespace Zurqen.Nucleo.Contratos.Permisos;

/// <summary>
/// Acciones que se autorizan por función (RF-NUC-03; S1, D5). Cada endpoint declara la suya con
/// <c>RequerirPermiso</c>. Vive en los contratos porque los demás módulos protegen sus endpoints con él.
/// </summary>
/// <remarks>
/// Cada sprint agrega los suyos (por ejemplo, clientes y cotizaciones en el S2), con su descripción en el catálogo y
/// su valor en cada plantilla. Toma ese valor sin migrar datos, porque las empresas solo guardan sus ajustes. En la API
/// y en la base viaja por nombre, así que no se renombra.
/// </remarks>
public enum Permiso
{
    ConfigurarEmpresa,
    ConfigurarCertificados,
    AdministrarUsuarios,
    EditarDatosDePersonas,
    ConfigurarPermisos,
    VerBitacora,
    AdministrarSeries,
    VerFacturas,
    Timbrar,
    Cancelar,
}
