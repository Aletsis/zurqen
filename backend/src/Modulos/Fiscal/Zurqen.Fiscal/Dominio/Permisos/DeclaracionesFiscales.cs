using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Permisos;

namespace Zurqen.Fiscal.Dominio.Permisos;

/// <summary>Los permisos que publica Fiscal en su manifiesto (RF-NUC-03; S2, D9).</summary>
public static class DeclaracionesFiscales
{
    public const string Grupo = "Fiscal";

    public static readonly IReadOnlyList<DeclaracionDePermiso> Todas =
    [
        new(Permiso.De(PermisoFiscal.VerCatalogosSat), Grupo, "Consultar los catálogos del SAT",
            "Buscar regímenes, usos del CFDI, claves de productos y unidades, códigos postales y demás catálogos.",
            PlantillasConPermiso.Ventas | PlantillasConPermiso.Administracion),
    ];
}
