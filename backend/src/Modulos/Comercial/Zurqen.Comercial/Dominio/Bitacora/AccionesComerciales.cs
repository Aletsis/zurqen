namespace Zurqen.Comercial.Dominio.Bitacora;

/// <summary>Lo que Comercial escribe en la bitácora (RF-NUC-05). Se guardan así: no se renombran.</summary>
public static class AccionesComerciales
{
    public const string EntidadCliente = "cliente";

    public const string ClienteCreado = "cliente.creado";
    public const string ClienteEditado = "cliente.editado";
    public const string ClienteDesactivado = "cliente.desactivado";

    public const string EntidadDireccionDeCliente = "direccion_de_cliente";

    public const string DireccionDeClienteCreada = "direccion_de_cliente.creada";
    public const string DireccionDeClienteEditada = "direccion_de_cliente.editada";
    public const string DireccionDeClienteDesactivada = "direccion_de_cliente.desactivada";
    public const string DireccionDeClientePredeterminada = "direccion_de_cliente.predeterminada";

    public const string EntidadProducto = "producto";

    public const string ProductoCreado = "producto.creado";
    public const string ProductoEditado = "producto.editado";
    public const string ProductoConPrecioCambiado = "producto.precio-cambiado";
    public const string ProductoDesactivado = "producto.desactivado";
}
