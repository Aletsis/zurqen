namespace Zurqen.Comercial.Contratos.Permisos;

/// <summary>
/// Acciones de Comercial que se autorizan por función (RF-NUC-03; S2, D9). Se publican en el manifiesto con
/// <c>DeclaracionesComerciales</c>; en la API y en la base viajan por nombre, así que no se renombran.
/// </summary>
public enum PermisoComercial
{
    VerClientes,
    AdministrarClientes,
    VerProductos,
    AdministrarProductos,
    CambiarPrecios,
}
