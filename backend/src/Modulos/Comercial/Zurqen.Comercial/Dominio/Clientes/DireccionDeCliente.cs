using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// Un lugar donde se le entrega o se le presta un servicio a un cliente (RF-COM-07); puede no ser su domicilio fiscal.
/// Se desactiva, nunca se borra: los pedidos y documentos que la usaron guardan una copia, pero conservan su id.
/// </summary>
public sealed class DireccionDeCliente : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private DireccionDeCliente()
    {
        Nombre = Calle = NumeroExterior = Colonia = CodigoPostal = Municipio = Estado = string.Empty;
    }

    public Guid ClienteId { get; private set; }

    /// <summary>Cómo la llama la empresa, por ejemplo "Bodega Apodaca".</summary>
    public string Nombre { get; private set; }

    /// <summary>Las columnas de <see cref="Direccion"/>.</summary>
    public string Calle { get; private set; }

    /// <inheritdoc cref="Calle"/>
    public string NumeroExterior { get; private set; }

    /// <inheritdoc cref="Calle"/>
    public string? NumeroInterior { get; private set; }

    /// <inheritdoc cref="Calle"/>
    public string Colonia { get; private set; }

    /// <inheritdoc cref="Calle"/>
    public string CodigoPostal { get; private set; }

    /// <inheritdoc cref="Calle"/>
    public string Municipio { get; private set; }

    /// <inheritdoc cref="Calle"/>
    public string Estado { get; private set; }

    public Direccion Direccion =>
        Direccion.Reconstituir(Calle, NumeroExterior, NumeroInterior, Colonia, CodigoPostal, Municipio, Estado);

    /// <summary>Entre qué calles está, cómo es la fachada, el horario para recibir…</summary>
    public string? Referencias { get; private set; }

    /// <summary>Quién recibe o atiende ahí.</summary>
    public string? Recibe { get; private set; }

    /// <summary>10 dígitos.</summary>
    public string? Telefono { get; private set; }

    public bool ParaEntrega { get; private set; }

    public bool ParaServicio { get; private set; }

    public bool Activa { get; private set; } = true;

    internal static DireccionDeCliente Crear(Guid clienteId, DatosDeDireccionDeCliente datos)
    {
        var direccion = new DireccionDeCliente { ClienteId = clienteId };
        direccion.Editar(datos);
        return direccion;
    }

    /// <summary>Regresa si cambió algo. Lo ya emitido conserva la copia con que se emitió.</summary>
    public bool Editar(DatosDeDireccionDeCliente datos)
    {
        if (datos == Datos)
        {
            return false;
        }

        var d = datos.Direccion;
        (Nombre, Calle, NumeroExterior, NumeroInterior, Colonia, CodigoPostal, Municipio, Estado) =
            (datos.Nombre, d.Calle, d.NumeroExterior, d.NumeroInterior, d.Colonia, d.CodigoPostal, d.Municipio, d.Estado);
        (Referencias, Recibe, Telefono, ParaEntrega, ParaServicio) =
            (datos.Referencias, datos.Recibe, datos.Telefono, datos.ParaEntrega, datos.ParaServicio);
        return true;
    }

    internal void Desactivar() => Activa = false;

    private DatosDeDireccionDeCliente Datos =>
        DatosDeDireccionDeCliente.Reconstituir(Nombre, Direccion, Referencias, Recibe, Telefono, ParaEntrega, ParaServicio);
}
