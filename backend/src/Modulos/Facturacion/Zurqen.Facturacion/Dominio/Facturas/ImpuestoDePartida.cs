using Zurqen.Comercial.Contratos.Productos;
using Zurqen.Compartido.Dominio;
using Zurqen.Fiscal.Contratos.Impuestos;

namespace Zurqen.Facturacion.Dominio.Facturas;

/// <summary>Un impuesto de una partida, como lo calculó el motor de Fiscal (RF-FIS-02).</summary>
public sealed class ImpuestoDePartida : EntidadDeEmpresa
{
    /// <summary>Para EF Core.</summary>
    private ImpuestoDePartida()
    {
        Impuesto = Factor = string.Empty;
    }

    internal ImpuestoDePartida(TipoDeImpuesto tipo, int orden, ImpuestoCalculado calculado)
    {
        Tipo = tipo;
        Orden = orden;
        (Impuesto, Factor, Tasa, Base, Importe) =
            (calculado.Impuesto, calculado.Factor, calculado.Tasa, calculado.Base, calculado.Importe);
    }

    public Guid PartidaId { get; private set; }

    public TipoDeImpuesto Tipo { get; private set; }

    /// <summary>Su lugar entre los de su tipo en la partida, desde 0.</summary>
    public int Orden { get; private set; }

    /// <summary>Su clave en <c>c_Impuesto</c>.</summary>
    public string Impuesto { get; private set; }

    /// <summary>Su clave en <c>c_TipoFactor</c>.</summary>
    public string Factor { get; private set; }

    /// <summary>0.16 es 16 %; null si es exento.</summary>
    public decimal? Tasa { get; private set; }

    public decimal Base { get; private set; }

    /// <summary>null si es exento.</summary>
    public decimal? Importe { get; private set; }

    internal ImpuestoCalculado Calculado => new(Impuesto, Factor, Tasa, Base, Importe);
}
