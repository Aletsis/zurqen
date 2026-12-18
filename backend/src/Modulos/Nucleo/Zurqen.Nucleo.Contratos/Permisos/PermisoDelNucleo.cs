namespace Zurqen.Nucleo.Contratos.Permisos;

/// <summary>
/// Acciones del Núcleo que se autorizan por función (RF-NUC-03; S1, D5). Cada endpoint declara la suya con
/// <c>RequerirPermiso</c>. Cada módulo tiene su propio enum en su proyecto <c>Contratos</c> (S2, D9) y lo publica en
/// su manifiesto con su descripción y sus plantillas; el Núcleo no conoce los de los demás.
/// </summary>
/// <remarks>
/// Un permiso nuevo se agrega aquí y a <c>DeclaracionesDelNucleo</c>, sin migrar datos: las empresas solo guardan sus
/// ajustes. En la API y en la base viaja por nombre, así que no se renombra. <see cref="VerFacturas"/>,
/// <see cref="Timbrar"/> y <see cref="Cancelar"/> pasan a Facturación cuando ese módulo exista (S3), con el mismo
/// nombre.
/// </remarks>
public enum PermisoDelNucleo
{
    ConfigurarEmpresa,
    ConfigurarCertificados,
    AdministrarUsuarios,
    EditarDatosDePersonas,
    ConfigurarPermisos,
    AdministrarModulos,
    VerBitacora,
    AdministrarSeries,
    VerFacturas,
    Timbrar,
    Cancelar,
}
