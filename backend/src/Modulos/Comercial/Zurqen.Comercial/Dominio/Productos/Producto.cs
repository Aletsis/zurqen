using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;

namespace Zurqen.Comercial.Dominio.Productos;

/// <summary>
/// Un producto o servicio que la empresa cotiza y factura (RF-COM-03), con sus claves del SAT y los impuestos que se
/// proponen. La baja es lógica: los documentos que ya lo usaron lo siguen mostrando.
/// </summary>
public sealed class Producto : EntidadDeEmpresa, IConBusqueda
{
    /// <summary>Para EF Core.</summary>
    private Producto()
    {
        Descripcion = ClaveProdServ = ClaveUnidad = ObjetoImp = Busqueda = string.Empty;
    }

    public string Descripcion { get; private set; }

    /// <summary>El código con que lo maneja la empresa.</summary>
    public string? NumeroIdentificacion { get; private set; }

    public string ClaveProdServ { get; private set; }

    public string ClaveUnidad { get; private set; }

    /// <summary>En pesos, antes de impuestos.</summary>
    public decimal PrecioUnitario { get; private set; }

    public string ObjetoImp { get; private set; }

    /// <summary>Tiene valor solo si <see cref="ObjetoImp"/> es <see cref="DatosDeProducto.ConImpuestos"/>.</summary>
    public IvaPorDefecto? Iva { get; private set; }

    /// <summary>El IVA que retiene un cliente que es persona moral; solo si lleva IVA de 16 % o de 8 %.</summary>
    public RetencionDeIva RetencionDeIva { get; private set; }

    public bool Activo { get; private set; } = true;

    /// <summary>El número de identificación, la descripción y la clave del SAT.</summary>
    public string Busqueda { get; private set; }

    /// <summary>Los que se trasladan al cotizar o facturar; los retenidos dependen también del cliente.</summary>
    public IReadOnlyList<ImpuestoDeProducto> Impuestos => Iva is { } iva ? [iva.Traslado()] : [];

    /// <param name="datos">Ya revisados en los catálogos (<see cref="DatosDeProducto.RevisarEnCatalogos"/>).</param>
    public static Producto Crear(DatosDeProducto datos, PrecioDeProducto precio)
    {
        var producto = new Producto { PrecioUnitario = precio.Valor };
        producto.Editar(datos);
        return producto;
    }

    /// <summary>Todo menos el precio. Regresa si cambió algo. Lo ya emitido conserva los datos con que se emitió.</summary>
    /// <param name="datos">Ya revisados en los catálogos (<see cref="DatosDeProducto.RevisarEnCatalogos"/>).</param>
    public bool Editar(DatosDeProducto datos)
    {
        var nuevos = (datos.Descripcion, datos.NumeroIdentificacion, datos.ClaveProdServ, datos.ClaveUnidad,
            datos.ObjetoImp, datos.Iva, datos.RetencionDeIva);
        if (nuevos == (Descripcion, NumeroIdentificacion, ClaveProdServ, ClaveUnidad, ObjetoImp, Iva, RetencionDeIva))
        {
            return false;
        }

        (Descripcion, NumeroIdentificacion, ClaveProdServ, ClaveUnidad, ObjetoImp, Iva, RetencionDeIva) = nuevos;
        Busqueda = TextoDeBusqueda.Normalizar($"{NumeroIdentificacion} {Descripcion} {ClaveProdServ}");
        return true;
    }

    /// <summary>Regresa si cambió. Lo ya emitido conserva el precio con que se emitió.</summary>
    public bool CambiarPrecio(PrecioDeProducto precio)
    {
        var cambia = PrecioUnitario != precio.Valor;
        PrecioUnitario = precio.Valor;
        return cambia;
    }

    public void Desactivar() => Activo = false;
}
