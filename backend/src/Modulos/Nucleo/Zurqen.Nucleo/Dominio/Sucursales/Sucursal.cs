using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Dominio.Sucursales;

/// <summary>
/// Lugar donde opera la empresa (RF-NUC-14). Es un dato operativo dentro de la empresa, no un límite de aislamiento. Se
/// desactiva, pero no se borra: sus series y documentos la siguen mostrando.
/// </summary>
public sealed class Sucursal : EntidadDeEmpresa
{
    public const string ClaveDeLaMatriz = "MATRIZ";

    private Sucursal(string clave, string nombre, string codigoPostal)
    {
        Clave = clave;
        Nombre = nombre;
        CodigoPostal = codigoPostal;
    }

    /// <summary>Única en la empresa, en mayúsculas.</summary>
    public string Clave { get; private set; }

    public string Nombre { get; private set; }

    /// <summary>
    /// Código postal de expedición: el lugar de expedición del CFDI, y su hora local, salen de aquí (S2, D10).
    /// </summary>
    public string CodigoPostal { get; private set; }

    public bool Activa { get; private set; } = true;

    /// <summary>
    /// La sucursal con la que nace toda empresa, con el código postal de su domicilio fiscal (S2, D10). No se revisa
    /// contra el catálogo: al crear la empresa inicial puede no haberse importado todavía.
    /// </summary>
    public static Sucursal Matriz(Empresa empresa) => new(ClaveDeLaMatriz, "Matriz", empresa.CodigoPostal);

    /// <param name="codigoPostal">La clave del código postal en el catálogo, o null si no está vigente.</param>
    public static Resultado<Sucursal> Crear(DatosDeSucursal datos, ClaveSat? codigoPostal) =>
        ReglasDeCodigoPostal.RevisarVigencia(datos.CodigoPostal, codigoPostal) is { } error
            ? error
            : new Sucursal(datos.Clave, datos.Nombre, datos.CodigoPostal);

    /// <summary>Regresa si cambió algo.</summary>
    /// <param name="codigoPostal">La clave del código postal en el catálogo, o null si no está vigente.</param>
    public Resultado<bool> Editar(DatosDeSucursal datos, ClaveSat? codigoPostal)
    {
        if (ReglasDeCodigoPostal.RevisarVigencia(datos.CodigoPostal, codigoPostal) is { } error)
        {
            return error;
        }

        if ((datos.Clave, datos.Nombre, datos.CodigoPostal) == (Clave, Nombre, CodigoPostal))
        {
            return false;
        }

        Clave = datos.Clave;
        Nombre = datos.Nombre;
        CodigoPostal = datos.CodigoPostal;
        return true;
    }

    public void Activar() => Activa = true;

    /// <summary>La empresa siempre conserva una sucursal activa.</summary>
    public Resultado Desactivar(bool hayOtraActiva)
    {
        if (!hayOtraActiva)
        {
            return new ErrorDeRegla(
                $"{Nombre} es la única sucursal activa; activa o agrega otra antes de desactivarla.");
        }

        Activa = false;
        return Resultado.Exito();
    }
}
