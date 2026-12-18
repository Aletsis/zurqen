namespace Zurqen.Comercial.Dominio.Bitacora;

/// <summary>Lo que Comercial escribe en la bitácora (RF-NUC-05). Se guardan así: no se renombran.</summary>
public static class AccionesComerciales
{
    public const string EntidadCliente = "cliente";

    public const string ClienteCreado = "cliente.creado";
    public const string ClienteEditado = "cliente.editado";
    public const string ClienteDesactivado = "cliente.desactivado";
}
