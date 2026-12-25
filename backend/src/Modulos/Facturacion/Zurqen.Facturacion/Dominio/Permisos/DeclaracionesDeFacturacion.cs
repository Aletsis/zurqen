using Zurqen.Compartido.Dominio;
using Zurqen.Facturacion.Contratos.Permisos;

namespace Zurqen.Facturacion.Dominio.Permisos;

/// <summary>Los permisos que publica Facturación en su manifiesto (RF-NUC-03; S2, D9).</summary>
public static class DeclaracionesDeFacturacion
{
    /// <summary>El mismo grupo que las series de folios del Núcleo: la pantalla los muestra juntos.</summary>
    public const string Grupo = "Facturación";

    public static IReadOnlyList<DeclaracionDePermiso> Todas =>
    [
        new(Permiso.De(PermisoDeFacturacion.VerFacturas), Grupo, "Ver facturas",
            "Consultar las facturas y descargar su XML y su PDF.", PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoDeFacturacion.Timbrar), Grupo, "Timbrar facturas",
            "Capturar facturas, sellarlas y enviarlas al PAC. Para elegir a quién y qué se factura también se necesita Ver "
            + "clientes y Ver productos. Incluye verlas.",
            PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoDeFacturacion.Cancelar), Grupo, "Cancelar facturas",
            "Solicitar ante el SAT la cancelación de facturas.", PlantillasConPermiso.Administracion),
        new(Permiso.De(PermisoDeFacturacion.ConfigurarPac), Grupo, "Configurar PAC",
            "Elegir con qué PAC se timbra y guardar sus credenciales.", PlantillasConPermiso.Ninguna),
        new(Permiso.De(PermisoDeFacturacion.ConfigurarTextosDelPdf), Grupo, "Configurar textos del PDF",
            "Elegir qué textos llevan los PDF de las facturas y qué dicen.", PlantillasConPermiso.Administracion),
    ];
}
