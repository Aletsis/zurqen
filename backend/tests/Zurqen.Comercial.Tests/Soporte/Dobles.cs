using Zurqen.Comercial.Aplicacion.Clientes;
using Zurqen.Comercial.Aplicacion.Productos;
using Zurqen.Comercial.Dominio.Clientes;
using Zurqen.Comercial.Dominio.Productos;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Contratos.Bitacora;

namespace Zurqen.Comercial.Tests.Soporte;

internal static class Claves
{
    public static ClaveSat Regimen601 => Clave("601", "General de Ley Personas Morales", fisica: false, moral: true);

    public static ClaveSat Regimen612 => Clave("612", "Actividades Empresariales", fisica: true, moral: false);

    public static ClaveSat Regimen616 => Clave("616", "Sin obligaciones fiscales", fisica: true, moral: false);

    public static ClaveSat UsoG03 => Uso("G03", "Gastos en general", moral: true, "601,612");

    public static ClaveSat UsoD01 => Uso("D01", "Honorarios médicos", moral: false, "612");

    public static ClaveSat UsoS01 => Uso("S01", "Sin efectos fiscales", moral: true, "601,612,616");

    public static ClaveSat CodigoPostal(string clave) =>
        new(clave, clave.StartsWith('0') ? "Ciudad de México" : "Nuevo León", new DateOnly(2022, 1, 1), null,
            new Dictionary<string, string>());

    /// <summary>Una clave de los catálogos sin atributos que importen aquí.</summary>
    public static ClaveSat Simple(string clave) =>
        new(clave, "De prueba", new DateOnly(2022, 1, 1), null, new Dictionary<string, string>());

    /// <summary>Una fila de c_TasaOCuota.</summary>
    public static ClaveSat Tasa(string clave, string impuesto, bool traslado = true) =>
        new(clave, impuesto, new DateOnly(2022, 1, 1), null, new Dictionary<string, string>
        {
            ["impuesto"] = impuesto,
            ["traslado"] = traslado ? "true" : "false",
        });

    private static ClaveSat Uso(string clave, string descripcion, bool moral, string regimenes)
    {
        var uso = Clave(clave, descripcion, fisica: true, moral);
        return uso with { Atributos = new Dictionary<string, string>(uso.Atributos) { ["regimenesReceptor"] = regimenes } };
    }

    private static ClaveSat Clave(string clave, string descripcion, bool fisica, bool moral) =>
        new(clave, descripcion, new DateOnly(2022, 1, 1), null, new Dictionary<string, string>
        {
            ["fisica"] = fisica ? "true" : "false",
            ["moral"] = moral ? "true" : "false",
        });
}

/// <summary>
/// Catálogos con tres regímenes, tres usos, dos códigos postales, las claves de una laptop y las tasas como las publica el
/// SAT, salvo la de 0 %; recuerda en qué fechas se consultó.
/// </summary>
internal sealed class CatalogosFalsos : ICatalogosSat
{
    public List<DateOnly> Fechas { get; } = [];

    public Task<ClaveSat?> ObtenerVigenteAsync(CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
    {
        Fechas.Add(fecha);
        ClaveSat[] claves = catalogo switch
        {
            CatalogoSat.RegimenFiscal => [Claves.Regimen601, Claves.Regimen612, Claves.Regimen616],
            CatalogoSat.UsoCfdi => [Claves.UsoG03, Claves.UsoD01, Claves.UsoS01],
            CatalogoSat.CodigoPostal => [Claves.CodigoPostal("64000"), Claves.CodigoPostal("06600")],
            CatalogoSat.ClaveProdServ => [Claves.Simple("43211503")],
            CatalogoSat.ClaveUnidad => [Claves.Simple("H87")],
            CatalogoSat.ObjetoImp => [Claves.Simple("01"), Claves.Simple("02")],
            _ => [],
        };
        return Task.FromResult(claves.SingleOrDefault(c => c.Clave == clave));
    }

    public Task<IReadOnlyList<ClaveSat>> ListarVigentesAsync(
        CatalogoSat catalogo, string clave, DateOnly fecha, CancellationToken ct)
    {
        Fechas.Add(fecha);
        ClaveSat[] claves = catalogo == CatalogoSat.TasaOCuota
            ?
            [
                Claves.Tasa("0.160000", "IVA", traslado: false),
                Claves.Tasa("0.160000", "IVA"),
                Claves.Tasa("0.080000", "IEPS"),
                Claves.Tasa("0.080000", "IVA Crédito aplicado del 50%"),
                Claves.Tasa("0.000000", "IEPS"),
            ]
            : [];
        return Task.FromResult<IReadOnlyList<ClaveSat>>([.. claves.Where(c => c.Clave == clave)]);
    }
}

internal static class Crear
{
    /// <summary>Un domicilio en Monterrey, como se captura.</summary>
    public static DireccionCapturada Domicilio(string cp = "64000", string calle = "Av. Constitución") =>
        new(calle, "100", null, "Centro", cp, "Monterrey");

    /// <summary>Una dirección ya revisada, con el estado de su código postal.</summary>
    public static Direccion Direccion(string cp = "64000", string calle = "Av. Constitución") =>
        Compartido.Dominio.Direccion.Crear(Domicilio(cp, calle), Claves.CodigoPostal(cp)).Valor;

    public static DatosDeDireccionDeCliente DatosDeDireccion(
        string nombre = "Bodega", string calle = "Av. Constitución", bool paraServicio = false) =>
        DatosDeDireccionDeCliente.Crear(nombre, Direccion(calle: calle), null, null, null, true, paraServicio).Valor;

    public static Cliente Cliente(
        string rfc = "ABC010101AB1",
        string nombreFiscal = "ACEROS DEL NORTE",
        string? correo = null,
        string? telefono = null,
        string nombre = "Aceros")
    {
        var moral = rfc.Length == 12;
        return Comercial.Dominio.Clientes.Cliente.Crear(
            DatosDeCliente.Crear(
                nombre,
                DatosFiscales.Crear(
                    rfc, nombreFiscal, moral ? "601" : "612", "G03", Domicilio(), Claves.CodigoPostal("64000")),
                correo,
                telefono).Valor);
    }

    /// <summary>Un prospecto: todavía no se le puede facturar.</summary>
    public static Cliente SinDatosFiscales(string nombre = "Aceros") =>
        Comercial.Dominio.Clientes.Cliente.Crear(DatosDeCliente.Crear(nombre, null, null, null).Valor);

    /// <summary>Una laptop, como se captura.</summary>
    public static ProductoCapturado Laptop(string descripcion = "Laptop", string? precio = "15999.90") =>
        new(descripcion, "LAP-01", "43211503", "H87", precio, "02", IvaPorDefecto.Tasa16);

    /// <summary>Los datos de <see cref="Laptop"/> al editarla: todos menos el precio.</summary>
    public static CambiosDeProducto Cambios(string descripcion = "Laptop") =>
        new(descripcion, "LAP-01", "43211503", "H87", "02", IvaPorDefecto.Tasa16);

    public static Producto Producto(string descripcion = "Laptop", string? precio = "15999.90")
    {
        var (datos, valor) = Laptop(descripcion, precio).Validar().Valor;
        return Comercial.Dominio.Productos.Producto.Crear(datos, valor);
    }
}

internal sealed class ProductosEnMemoria : IProductosRepositorio
{
    public List<Producto> Guardados { get; } = [];

    public IReadOnlyList<string>? PalabrasBuscadas { get; private set; }

    public Task<IReadOnlyList<Producto>> ObtenerAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Producto>>([.. Guardados.Where(p => ids.Contains(p.Id))]);

    public Task<Producto?> ObtenerActivoParaCambiarAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardados.SingleOrDefault(p => p.Id == id && p.Activo));

    public Task<IReadOnlyList<Producto>> ListarActivosAsync(
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct)
    {
        PalabrasBuscadas = palabras;
        return Task.FromResult<IReadOnlyList<Producto>>(
            [.. Guardados.Where(p => p.Activo).Take(pagina.CantidadALeer)]);
    }

    public void Agregar(Producto producto) => Guardados.Add(producto);
}

internal sealed class ClientesEnMemoria : IClientesRepositorio
{
    public List<Cliente> Guardados { get; } = [];

    public IReadOnlyList<string>? PalabrasBuscadas { get; private set; }

    public Task<Cliente?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardados.SingleOrDefault(c => c.Id == id));

    public Task<Cliente?> ObtenerActivoParaCambiarAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardados.SingleOrDefault(c => c.Id == id && c.Activo));

    public Task<IReadOnlyList<Cliente>> ListarActivosAsync(
        IReadOnlyList<string> palabras, SolicitudDePagina pagina, CancellationToken ct)
    {
        PalabrasBuscadas = palabras;
        return Task.FromResult<IReadOnlyList<Cliente>>(
            Guardados.Where(c => c.Activo).Take(pagina.CantidadALeer).ToList());
    }

    public Task<bool> ExisteRfcActivoAsync(Rfc rfc, Guid? exceptoId, CancellationToken ct) =>
        Task.FromResult(Guardados.Any(c => c.Activo && c.Rfc == rfc && c.Id != exceptoId));

    public void Agregar(Cliente cliente) => Guardados.Add(cliente);

    public List<DireccionDeCliente> DireccionesAgregadas { get; } = [];

    public void AgregarDireccion(DireccionDeCliente direccion) => DireccionesAgregadas.Add(direccion);
}

internal sealed record RegistroPedido(string Accion, string Entidad, Guid? EntidadId, object? Antes, object? Despues);

internal sealed class BitacoraEnMemoria : IBitacora
{
    public List<RegistroPedido> Registros { get; } = [];

    public void Registrar(string accion, string entidad, Guid? entidadId, object? antes = null, object? despues = null) =>
        Registros.Add(new RegistroPedido(accion, entidad, entidadId, antes, despues));
}

/// <summary>Unidad de trabajo que regresa el resultado que se le indique.</summary>
internal sealed class UnidadDeTrabajoFalsa(Resultado? resultado = null) : IUnidadDeTrabajo
{
    public int Guardados { get; private set; }

    public Task<Resultado> GuardarCambiosAsync(CancellationToken ct)
    {
        Guardados++;
        return Task.FromResult(resultado ?? Resultado.Exito());
    }
}

internal sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
