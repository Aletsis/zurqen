using Zurqen.Compartido.Dominio;

namespace Zurqen.Comercial.Dominio.Clientes;

/// <summary>
/// A quien la empresa cotiza y factura (RF-COM-01). Entre los clientes activos, el RFC no se repite (RF-COM-02). La baja
/// es lógica: los documentos ya emitidos lo siguen mostrando, y su RFC puede volver a darse de alta.
/// </summary>
public sealed class Cliente : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private Cliente()
    {
        Rfc = null!;
        NombreFiscal = RegimenFiscal = CodigoPostal = UsoCfdi = Busqueda = string.Empty;
    }

    /// <summary>El RFC dice si es persona moral o física.</summary>
    public Rfc Rfc { get; private set; }

    /// <summary>Exactamente como en la constancia: el CFDI 4.0 lo compara con el del SAT.</summary>
    public string NombreFiscal { get; private set; }

    public string RegimenFiscal { get; private set; }

    /// <summary>El de su domicilio fiscal.</summary>
    public string CodigoPostal { get; private set; }

    /// <summary>El que se propone al facturarle.</summary>
    public string UsoCfdi { get; private set; }

    public CorreoElectronico? Correo { get; private set; }

    /// <summary>10 dígitos.</summary>
    public string? Telefono { get; private set; }

    public bool Activo { get; private set; } = true;

    /// <summary>El RFC y el nombre como los compara <see cref="TextoDeBusqueda"/>.</summary>
    public string Busqueda { get; private set; }

    /// <param name="datos">Ya revisados en los catálogos (<see cref="DatosDeCliente.RevisarEnCatalogos"/>).</param>
    public static Cliente Crear(DatosDeCliente datos)
    {
        var cliente = new Cliente();
        cliente.Editar(datos);
        return cliente;
    }

    /// <summary>Regresa si cambió algo. Lo ya emitido conserva los datos con que se emitió.</summary>
    /// <param name="datos">Ya revisados en los catálogos (<see cref="DatosDeCliente.RevisarEnCatalogos"/>).</param>
    public bool Editar(DatosDeCliente datos)
    {
        if ((datos.Rfc, datos.NombreFiscal, datos.RegimenFiscal, datos.CodigoPostal, datos.UsoCfdi, datos.Correo, datos.Telefono)
            == (Rfc, NombreFiscal, RegimenFiscal, CodigoPostal, UsoCfdi, Correo, Telefono))
        {
            return false;
        }

        Rfc = datos.Rfc;
        NombreFiscal = datos.NombreFiscal;
        RegimenFiscal = datos.RegimenFiscal;
        CodigoPostal = datos.CodigoPostal;
        UsoCfdi = datos.UsoCfdi;
        Correo = datos.Correo;
        Telefono = datos.Telefono;
        Busqueda = TextoDeBusqueda.Normalizar($"{Rfc.Valor} {NombreFiscal}");
        return true;
    }

    public void Desactivar() => Activo = false;
}
