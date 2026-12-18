namespace Zurqen.Compartido.Dominio.CatalogosSat;

/// <summary>
/// Una clave de un catálogo del SAT. Los atributos propios de cada catálogo (por ejemplo, si un régimen aplica a
/// personas morales) van en <see cref="Atributos"/>, como texto; <see cref="CatalogoSat"/> dice cuáles tiene cada uno.
/// Los "Sí" y "No" del SAT llegan como <c>true</c> y <c>false</c>.
/// </summary>
/// <param name="VigenteHasta">Último día de vigencia; null si sigue vigente.</param>
public sealed record ClaveSat(
    string Clave,
    string Descripcion,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    IReadOnlyDictionary<string, string> Atributos)
{
    public bool EstaVigenteEl(DateOnly fecha) => VigenteDesde <= fecha && (VigenteHasta is null || fecha <= VigenteHasta);

    /// <summary>
    /// Si la clave aplica al tipo de persona del RFC. Solo para los catálogos con los atributos <c>fisica</c> y
    /// <c>moral</c>: <see cref="CatalogoSat.RegimenFiscal"/> y <see cref="CatalogoSat.UsoCfdi"/>.
    /// </summary>
    public bool AplicaA(Rfc rfc) => Atributos.GetValueOrDefault(rfc.EsPersonaMoral ? "moral" : "fisica") == "true";
}
