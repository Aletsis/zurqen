namespace Zurqen.Facturacion.Contratos.Permisos;

/// <summary>
/// Acciones de Facturación que se autorizan por función (RF-NUC-03; S2, D9). Los tres primeros nacieron en el Núcleo y conservan su nombre: en
/// la API y en la base viajan así, por lo que los ajustes que ya tenían las empresas siguen valiendo.
/// </summary>
public enum PermisoDeFacturacion
{
    VerFacturas,

    /// <summary>Incluye crear, editar y eliminar borradores.</summary>
    Timbrar,

    Cancelar,

    /// <summary>Elegir el PAC y guardar sus credenciales. De entrada, solo Dirección.</summary>
    ConfigurarPac,

    /// <summary>Qué dicen los PDF de las facturas (RF-FAC-13).</summary>
    ConfigurarTextosDelPdf,
}
