namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// Catálogos del Anexo 20 (CFDI 4.0) que usa la V1 (RF-FIS-01). Los importa Fiscal desde el <c>catCFDI.xls</c> del SAT
/// y los consultan los demás módulos por <c>ICatalogosSat</c> (S2, D2). En la API viajan como texto con este
/// nombre.
/// </summary>
public enum CatalogoSat
{
    /// <summary><c>c_RegimenFiscal</c>. Atributos: <c>fisica</c>, <c>moral</c>.</summary>
    RegimenFiscal,

    /// <summary><c>c_UsoCFDI</c>. Atributos: <c>fisica</c>, <c>moral</c>, <c>regimenesReceptor</c> (claves separadas por coma).</summary>
    UsoCfdi,

    /// <summary>
    /// <c>c_ClaveProdServ</c>. Atributos: <c>incluirIva</c>, <c>incluirIeps</c>, <c>complemento</c>,
    /// <c>estimuloFranjaFronteriza</c>, <c>palabrasSimilares</c>.
    /// </summary>
    ClaveProdServ,

    /// <summary><c>c_ClaveUnidad</c>. La descripción es el nombre; atributos: <c>descripcion</c>, <c>simbolo</c>.</summary>
    ClaveUnidad,

    /// <summary>
    /// <c>c_CodigoPostal</c>. La descripción es el nombre del estado; atributos: <c>estado</c>, <c>municipio</c>,
    /// <c>localidad</c>, <c>estimuloFranjaFronteriza</c>, <c>husoHorario</c> y los del horario de verano e invierno.
    /// </summary>
    CodigoPostal,

    /// <summary><c>c_Estado</c>. Atributos: <c>pais</c>.</summary>
    Estado,

    /// <summary><c>c_FormaPago</c>. Atributos: <c>bancarizado</c>.</summary>
    FormaPago,

    /// <summary><c>c_MetodoPago</c>.</summary>
    MetodoPago,

    /// <summary><c>c_Moneda</c>. Atributos: <c>decimales</c>, <c>porcentajeVariacion</c>.</summary>
    Moneda,

    /// <summary><c>c_Impuesto</c>. Atributos: <c>retencion</c>, <c>traslado</c>, <c>ambito</c>.</summary>
    Impuesto,

    /// <summary><c>c_TipoFactor</c>.</summary>
    TipoFactor,

    /// <summary>
    /// <c>c_TasaOCuota</c>. No tiene clave propia: la clave es el valor máximo con seis decimales y varias filas pueden
    /// compartirla (0.080000 de IVA y de IEPS). Atributos: <c>tipo</c> (Fijo o Rango), <c>minimo</c>, <c>maximo</c>,
    /// <c>impuesto</c> (el 8 % de IVA es "IVA Crédito aplicado del 50%"), <c>factor</c>, <c>traslado</c>, <c>retencion</c>.
    /// </summary>
    TasaOCuota,

    /// <summary><c>c_ObjetoImp</c>.</summary>
    ObjetoImp,

    /// <summary><c>c_TipoDeComprobante</c>. Atributos: <c>valorMaximo</c>.</summary>
    TipoDeComprobante,

    /// <summary><c>c_Exportacion</c>.</summary>
    Exportacion,

    /// <summary><c>c_TipoRelacion</c>.</summary>
    TipoRelacion,
}
