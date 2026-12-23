using Zurqen.Comercial.Contratos.Permisos;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Permisos;

/// <summary>Los permisos que publica Comercial en su manifiesto (RF-NUC-03; S2, D9).</summary>
public static class DeclaracionesComerciales
{
    public const string Grupo = "Comercial";

    public static IReadOnlyList<DeclaracionDePermiso> Todas =>
    [
        new(Permiso.De(PermisoComercial.VerClientes), Grupo, "Ver clientes",
            "Consultar y buscar a los clientes de la empresa con sus datos fiscales y de contacto.",
            PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoComercial.AdministrarClientes), Grupo, "Administrar clientes",
            "Dar de alta, editar y dar de baja a los clientes. Incluye verlos.",
            PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoComercial.VerProductos), Grupo, "Ver productos y servicios",
            "Consultar y buscar los productos y servicios de la empresa con sus precios y sus claves del SAT.",
            PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoComercial.AdministrarProductos), Grupo, "Administrar productos y servicios",
            "Editar los productos y servicios, salvo su precio, y darlos de baja. Para agregar uno también se necesita "
            + "Cambiar precios. Incluye verlos.",
            PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoComercial.CambiarPrecios), Grupo, "Cambiar precios",
            "Cambiar el precio de los productos y servicios del catálogo, sin cambiar sus demás datos. Incluye verlos.",
            PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion),
    ];
}
