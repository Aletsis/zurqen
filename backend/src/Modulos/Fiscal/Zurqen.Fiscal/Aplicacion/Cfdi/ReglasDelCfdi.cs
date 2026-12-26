using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Fiscal.Aplicacion.Catalogos;
using Zurqen.Fiscal.Contratos.Cfdi;
using Zurqen.Fiscal.Contratos.Impuestos;
using Zurqen.Fiscal.Dominio.Impuestos;

namespace Zurqen.Fiscal.Aplicacion.Cfdi;

/// <summary>RF-FIS-04 y 05: reúne del catálogo lo que lleva el CFDI y revisa que esté vigente y se admita junto.</summary>
public sealed class ReglasDelCfdi(IConsultaDeCatalogos consulta) : IReglasDelCfdi
{
    private const string PagoEnUnaExhibicion = "PUE";
    private const string PagoEnParcialidades = "PPD";

    /// <summary>"Por definir" en <c>c_FormaPago</c>.</summary>
    private const string FormaPorDefinir = "99";

    public async Task<ErrorDeValidacion?> RevisarAsync(DatosDelCfdi datos, CancellationToken ct)
    {
        var catalogos = new CatalogosDelDia(consulta, datos.Fecha, ct);
        var tasas = new TasasDelSat(await catalogos.TasasAsync());
        var errores = new List<ErrorDeValidacion?>
        {
            (await RevisarEmisorAsync(datos.Emisor, catalogos))?.Dentro("emisor"),
            datos.Partidas.Any(LlevaIvaFronterizo)
                ? (await RevisarFronteraAsync(datos.Emisor, catalogos))?.Dentro("emisor")
                : null,
            (await RevisarReceptorAsync(datos.Receptor, catalogos))?.Dentro("receptor"),
            await RevisarPagoAsync(datos.MetodoPago, datos.FormaPago, catalogos),
        };
        for (var i = 0; i < datos.Partidas.Count; i++)
        {
            errores.Add((await RevisarPartidaAsync(datos.Partidas[i], catalogos, tasas))?.Dentro($"partidas.{i}"));
        }

        return ErrorDeValidacion.Unir([.. errores]);
    }

    private static async Task<ErrorDeValidacion?> RevisarEmisorAsync(EmisorDelCfdi emisor, CatalogosDelDia catalogos) =>
        ErrorDeValidacion.Unir(
            ReglasDeRegimenFiscal.RevisarEnCatalogo(
                emisor.RegimenFiscal, emisor.Rfc, await catalogos.ObtenerAsync(CatalogoSat.RegimenFiscal, emisor.RegimenFiscal)),
            ReglasDeCodigoPostal.RevisarVigencia(
                emisor.CodigoPostal, await catalogos.ObtenerAsync(CatalogoSat.CodigoPostal, emisor.CodigoPostal)));

    private static bool LlevaIvaFronterizo(ClavesDePartida partida) =>
        partida.Traslados.Any(t => t is { Impuesto: ClavesDeImpuestos.Iva, Tasa: ReglasDeEstimuloFronterizo.TasaDeIva });

    /// <summary>RF-FIS-05: el IVA de 8 % exige el estímulo y expedir desde esa frontera. Sin el estímulo, la región sale sobrando.</summary>
    private static async Task<ErrorDeValidacion?> RevisarFronteraAsync(EmisorDelCfdi emisor, CatalogosDelDia catalogos)
    {
        if (emisor.EstimuloFronterizo == EstimuloFronterizo.Ninguno)
        {
            return ErrorDeValidacion.EnCampo(
                "estimuloFronterizo",
                "Para facturar con IVA de 8 %, indica qué estímulo fronterizo tiene.");
        }

        // Si el código postal no está vigente, eso ya se dijo.
        return await catalogos.ObtenerAsync(CatalogoSat.CodigoPostal, emisor.CodigoPostal) is { } codigoPostal
            && ReglasDeEstimuloFronterizo.RevisarExpedicion(emisor.EstimuloFronterizo, codigoPostal) is { } motivo
                ? ErrorDeValidacion.EnCampo("codigoPostal", motivo)
                : null;
    }

    private static async Task<ErrorDeValidacion?> RevisarReceptorAsync(ReceptorDelCfdi receptor, CatalogosDelDia catalogos)
    {
        var regimen = await catalogos.ObtenerAsync(CatalogoSat.RegimenFiscal, receptor.RegimenFiscal);
        return ErrorDeValidacion.Unir(
            ReglasDeRegimenFiscal.RevisarEnCatalogo(receptor.RegimenFiscal, receptor.Rfc, regimen),
            ReglasDeCodigoPostal.RevisarVigencia(
                receptor.CodigoPostal, await catalogos.ObtenerAsync(CatalogoSat.CodigoPostal, receptor.CodigoPostal)),
            ReglasDeUsoDeCfdi.RevisarForma(receptor.UsoCfdi)
            ?? ReglasDeUsoDeCfdi.RevisarEnCatalogo(
                receptor.UsoCfdi,
                receptor.Rfc,
                regimen,
                await catalogos.ObtenerAsync(CatalogoSat.UsoCfdi, receptor.UsoCfdi)));
    }

    private static async Task<ErrorDeValidacion?> RevisarPagoAsync(string metodo, string forma, CatalogosDelDia catalogos) =>
        ErrorDeValidacion.Unir(
            await RevisarClaveAsync(CatalogoSat.MetodoPago, metodo, "metodoPago", "El método de pago", catalogos),
            await RevisarClaveAsync(CatalogoSat.FormaPago, forma, "formaPago", "La forma de pago", catalogos)
            ?? (metodo, forma) switch
            {
                (PagoEnParcialidades, not FormaPorDefinir) => ErrorDeValidacion.EnCampo(
                    "formaPago", "Una factura a crédito (PPD) lleva la forma de pago 99, por definir: la real va en cada cobro."),
                // El SAT no lo rechaza, pero de contado ya se sabe cómo se paga.
                (PagoEnUnaExhibicion, FormaPorDefinir) => ErrorDeValidacion.EnCampo(
                    "formaPago", "Una factura de contado (PUE) lleva la forma en que se paga, no 99 (por definir)."),
                _ => null,
            });

    private static async Task<ErrorDeValidacion?> RevisarPartidaAsync(
        ClavesDePartida partida, CatalogosDelDia catalogos, TasasDelSat tasas) =>
        ErrorDeValidacion.Unir(
            await RevisarClaveAsync(
                CatalogoSat.ClaveProdServ, partida.ClaveProdServ, "claveProdServ", "La clave de producto o servicio", catalogos)
            ?? await RevisarProductoFronterizoAsync(partida, catalogos),
            await RevisarClaveAsync(CatalogoSat.ClaveUnidad, partida.ClaveUnidad, "claveUnidad", "La clave de unidad", catalogos),
            await RevisarClaveAsync(CatalogoSat.ObjetoImp, partida.ObjetoImp, "objetoImp", "El objeto de impuesto", catalogos),
            RevisarTasas(partida.Traslados, tasas.AdmiteTraslado, "traslados", "trasladado"),
            RevisarTasas(partida.Retenciones, tasas.AdmiteRetencion, "retenciones", "retenido"));

    private static async Task<ErrorDeValidacion?> RevisarProductoFronterizoAsync(ClavesDePartida partida, CatalogosDelDia catalogos) =>
        !LlevaIvaFronterizo(partida)
        || ReglasDeEstimuloFronterizo.AdmiteProducto((await catalogos.ObtenerAsync(CatalogoSat.ClaveProdServ, partida.ClaveProdServ))!)
            ? null
            : ErrorDeValidacion.EnCampo(
                "claveProdServ", $"El SAT no admite IVA de 8 % con la clave {partida.ClaveProdServ}. Cambia el IVA del producto.");

    private static ErrorDeValidacion? RevisarTasas(
        IReadOnlyList<ImpuestoPorCalcular> impuestos, Func<ImpuestoPorCalcular, bool> admite, string campo, string uso) =>
        impuestos.All(admite)
            ? null
            : ErrorDeValidacion.EnCampo(campo, $"La tasa de un impuesto {uso} no está vigente en el catálogo del SAT.");

    private static async Task<ErrorDeValidacion?> RevisarClaveAsync(
        CatalogoSat catalogo, string clave, string campo, string nombre, CatalogosDelDia catalogos) =>
        await catalogos.ObtenerAsync(catalogo, clave) is null
            ? ErrorDeValidacion.EnCampo(campo, $"{nombre} {clave} no está vigente en el catálogo del SAT.")
            : null;

    /// <summary>Los catálogos vigentes en la fecha del CFDI; cada clave se consulta una vez aunque se repita en las partidas.</summary>
    private sealed class CatalogosDelDia(IConsultaDeCatalogos consulta, DateOnly fecha, CancellationToken ct)
    {
        private readonly Dictionary<(CatalogoSat, string), ClaveSat?> leidas = [];

        public async Task<ClaveSat?> ObtenerAsync(CatalogoSat catalogo, string clave)
        {
            if (!leidas.TryGetValue((catalogo, clave), out var leida))
            {
                leida = (await consulta.ObtenerVigentesAsync(catalogo, clave, fecha, ct)).FirstOrDefault()?.AClaveSat();
                leidas[(catalogo, clave)] = leida;
            }

            return leida;
        }

        /// <summary>El SAT publica unas veinte: caben de sobra en una página.</summary>
        public async Task<IReadOnlyList<ClaveSat>> TasasAsync()
        {
            var pagina = SolicitudDePagina.Crear(null, SolicitudDePagina.LimiteMaximo).Valor;
            return [.. (await consulta.ListarAsync(CatalogoSat.TasaOCuota, [], fecha, pagina, ct)).Select(c => c.AClaveSat())];
        }
    }
}
