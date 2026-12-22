using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// A quien la empresa cotiza, vende y factura (RF-COM-01). Sus datos fiscales son opcionales, todos o ninguno: sin ellos no
/// se le puede facturar a su nombre. Entre los clientes activos, el RFC no se repite (RF-COM-02). La baja es lógica: los
/// documentos ya emitidos lo siguen mostrando, y su RFC puede volver a darse de alta.
/// </summary>
public sealed class Cliente : EntidadDeEmpresa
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

    /// <summary>null si no se le puede facturar a su nombre.</summary>
    public DatosFiscales? Fiscales => Rfc is null
        ? null
        : DatosFiscales.Reconstituir(Rfc, NombreFiscal!, RegimenFiscal!, CodigoPostal!, UsoCfdi!);

    public CorreoElectronico? Correo { get; private set; }

    /// <summary>10 dígitos.</summary>
    public string? Telefono { get; private set; }

    public bool Activo { get; private set; } = true;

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
        Rfc = datos.Fiscales?.Rfc;
        NombreFiscal = datos.Fiscales?.NombreFiscal;
        RegimenFiscal = datos.Fiscales?.RegimenFiscal;
        CodigoPostal = datos.Fiscales?.CodigoPostal;
        UsoCfdi = datos.Fiscales?.UsoCfdi;
        Correo = datos.Correo;
        Telefono = datos.Telefono;
        Busqueda = TextoDeBusqueda.Normalizar($"{Nombre} {Rfc?.Valor} {NombreFiscal}");
        return true;
    }

    public void Desactivar() => Activo = false;
}
