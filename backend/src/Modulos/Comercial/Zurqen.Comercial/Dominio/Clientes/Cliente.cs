using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// A quien la empresa cotiza, vende y factura (RF-COM-01). Sus datos fiscales son opcionales, todos o ninguno: sin ellos no
/// se le puede facturar a su nombre. Entre los clientes activos, el RFC no se repite (RF-COM-02). La baja es lógica: los
/// documentos ya emitidos lo siguen mostrando, y su RFC puede volver a darse de alta. Tiene sus direcciones de entrega o
/// servicio (RF-COM-07); si tiene alguna activa, una es la predeterminada.
/// </summary>
public sealed class Cliente : EntidadDeEmpresa, IConBusqueda
{
    /// <summary>Para EF Core.</summary>
    private Cliente()
    {
        Nombre = Busqueda = string.Empty;
    }

    /// <summary>Como lo conoce la empresa.</summary>
    public string Nombre { get; private set; }

    /// <summary>Las columnas de <see cref="Fiscales"/>: todas tienen valor o ninguna lo tiene.</summary>
    public Rfc? Rfc { get; private set; }

    /// <inheritdoc cref="Rfc"/>
    public string? NombreFiscal { get; private set; }

    /// <inheritdoc cref="Rfc"/>
    public string? RegimenFiscal { get; private set; }

    /// <inheritdoc cref="Rfc"/>
    public string? CodigoPostal { get; private set; }

    /// <inheritdoc cref="Rfc"/>
    public string? UsoCfdi { get; private set; }

    /// <summary>
    /// Las columnas de <see cref="DatosFiscales.Domicilio"/>, que comparte <see cref="CodigoPostal"/>: todas tienen valor
    /// o ninguna lo tiene, salvo el número interior.
    /// </summary>
    public string? DomicilioCalle { get; private set; }

    /// <inheritdoc cref="DomicilioCalle"/>
    public string? DomicilioNumeroExterior { get; private set; }

    /// <inheritdoc cref="DomicilioCalle"/>
    public string? DomicilioNumeroInterior { get; private set; }

    /// <inheritdoc cref="DomicilioCalle"/>
    public string? DomicilioColonia { get; private set; }

    /// <inheritdoc cref="DomicilioCalle"/>
    public string? DomicilioMunicipio { get; private set; }

    /// <inheritdoc cref="DomicilioCalle"/>
    public string? DomicilioEstado { get; private set; }

    /// <summary>null si no se le puede facturar a su nombre.</summary>
    public DatosFiscales? Fiscales => Rfc is null
        ? null
        : DatosFiscales.Reconstituir(
            Rfc,
            NombreFiscal!,
            RegimenFiscal!,
            CodigoPostal!,
            UsoCfdi!,
            DomicilioCalle is null
                ? null
                : Direccion.Reconstituir(
                    DomicilioCalle,
                    DomicilioNumeroExterior!,
                    DomicilioNumeroInterior,
                    DomicilioColonia!,
                    CodigoPostal!,
                    DomicilioMunicipio!,
                    DomicilioEstado!));

    public CorreoElectronico? Correo { get; private set; }

    /// <summary>10 dígitos.</summary>
    public string? Telefono { get; private set; }

    public bool Activo { get; private set; } = true;

    private readonly List<DireccionDeCliente> direcciones = [];

    /// <summary>Activas y dadas de baja.</summary>
    public IReadOnlyList<DireccionDeCliente> Direcciones => direcciones;

    /// <summary>Una de las activas; null si no tiene ninguna.</summary>
    public Guid? DireccionPredeterminadaId { get; private set; }

    /// <summary>La predeterminada primero, y después en orden de alta.</summary>
    public IEnumerable<DireccionDeCliente> DireccionesActivas =>
        direcciones.Where(d => d.Activa).OrderBy(d => d.Id != DireccionPredeterminadaId).ThenBy(d => d.Id);

    /// <summary>El nombre, el RFC y el nombre fiscal como los compara <see cref="TextoDeBusqueda"/>.</summary>
    public string Busqueda { get; private set; }

    /// <param name="datos">Ya revisados en los catálogos (<see cref="DatosFiscales.RevisarEnCatalogos"/>).</param>
    public static Cliente Crear(DatosDeCliente datos)
    {
        var cliente = new Cliente();
        cliente.Editar(datos);
        return cliente;
    }

    /// <summary>Regresa si cambió algo. Lo ya emitido conserva los datos con que se emitió.</summary>
    /// <param name="datos">Ya revisados en los catálogos (<see cref="DatosFiscales.RevisarEnCatalogos"/>).</param>
    public bool Editar(DatosDeCliente datos)
    {
        if ((datos.Nombre, datos.Fiscales, datos.Correo, datos.Telefono) == (Nombre, Fiscales, Correo, Telefono))
        {
            return false;
        }

        Nombre = datos.Nombre;
        var f = datos.Fiscales;
        (Rfc, NombreFiscal, RegimenFiscal, CodigoPostal, UsoCfdi) =
            (f?.Rfc, f?.NombreFiscal, f?.RegimenFiscal, f?.CodigoPostal, f?.UsoCfdi);
        var d = f?.Domicilio;
        (DomicilioCalle, DomicilioNumeroExterior, DomicilioNumeroInterior, DomicilioColonia, DomicilioMunicipio,
            DomicilioEstado) = (d?.Calle, d?.NumeroExterior, d?.NumeroInterior, d?.Colonia, d?.Municipio, d?.Estado);
        Correo = datos.Correo;
        Telefono = datos.Telefono;
        Busqueda = TextoDeBusqueda.Normalizar($"{Nombre} {Rfc?.Valor} {NombreFiscal}");
        return true;
    }

    /// <summary>Sus direcciones se conservan, para los documentos que las usaron.</summary>
    public void Desactivar() => Activo = false;

    /// <summary>La primera dirección activa queda como predeterminada.</summary>
    public DireccionDeCliente AgregarDireccion(DatosDeDireccionDeCliente datos)
    {
        var nueva = DireccionDeCliente.Crear(Id, datos);
        direcciones.Add(nueva);
        DireccionPredeterminadaId ??= nueva.Id;
        return nueva;
    }

    /// <summary>Una dirección activa del cliente, o null.</summary>
    public DireccionDeCliente? DireccionActiva(Guid id) => direcciones.SingleOrDefault(d => d.Id == id && d.Activa);

    /// <summary>Regresa si cambió.</summary>
    public bool Predeterminar(DireccionDeCliente direccion)
    {
        var cambia = DireccionPredeterminadaId != direccion.Id;
        DireccionPredeterminadaId = direccion.Id;
        return cambia;
    }

    /// <summary>
    /// Si era la predeterminada, lo pasa a ser la activa más antigua; regresa cuál, o null si no cambió de predeterminada o ya
    /// no queda ninguna.
    /// </summary>
    public DireccionDeCliente? DesactivarDireccion(DireccionDeCliente direccion)
    {
        direccion.Desactivar();
        if (DireccionPredeterminadaId != direccion.Id)
        {
            return null;
        }

        var siguiente = DireccionesActivas.FirstOrDefault();
        DireccionPredeterminadaId = siguiente?.Id;
        return siguiente;
    }
}
