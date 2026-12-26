using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Aplicacion.CatalogosSat;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Cambia los datos fiscales de la empresa activa, como están en su constancia (RF-NUC-06).</summary>
/// <param name="SinRetencionDeIsr">
/// El SAT la tiene marcada como no obligada a que le retengan ISR (RF-FIS-03). Se ignora si no es persona física en RESICO.
/// </param>
/// <param name="EstimuloFronterizo">En qué frontera tiene el estímulo de IVA de 8 % (RF-FIS-05).</param>
public sealed record CambiarDatosFiscales(
    string? Rfc,
    string? RazonSocial,
    string? RegimenFiscal,
    DireccionCapturada? Domicilio,
    bool SinRetencionDeIsr = false,
    EstimuloFronterizo EstimuloFronterizo = EstimuloFronterizo.Ninguno);

/// <summary>Los datos fiscales en la bitácora (RF-NUC-05).</summary>
public sealed record DatosFiscalesEnBitacora(
    string Rfc,
    string RazonSocial,
    string RegimenFiscal,
    string CodigoPostal,
    DireccionDto? Domicilio,
    bool SinRetencionDeIsr,
    EstimuloFronterizo EstimuloFronterizo)
{
    internal static DatosFiscalesEnBitacora De(Empresa e) =>
        new(
            e.Rfc.Valor,
            e.RazonSocial,
            e.RegimenFiscal,
            e.CodigoPostal,
            e.Domicilio is { } d ? DireccionDto.De(d) : null,
            e.SinRetencionDeIsr,
            e.EstimuloFronterizo);
}

/// <summary>
/// Revisa el régimen y el código postal en los catálogos del SAT vigentes hoy en el centro de México (S2, D2). Si nada
/// cambia, no guarda ni registra.
/// </summary>
public sealed class CambiarDatosFiscalesManejador(
    IEmpresaActual empresaActual,
    IEmpresasRepositorio empresas,
    ICatalogosSat catalogos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<CambiarDatosFiscales, EmpresaDto>
{
    public async Task<Resultado<EmpresaDto>> ManejarAsync(CambiarDatosFiscales comando, CancellationToken ct)
    {
        var codigoPostal = await catalogos.BuscarCodigoPostalAsync(comando.Domicilio?.CodigoPostal, reloj, ct);
        var datos = DatosFiscales.Crear(
            comando.Rfc, comando.RazonSocial, comando.RegimenFiscal, comando.Domicilio, codigoPostal);
        if (datos.Error is { } invalidos)
        {
            return invalidos;
        }

        var regimen = await catalogos.ObtenerVigenteAsync(
            CatalogoSat.RegimenFiscal, datos.Valor.RegimenFiscal, FechaDeMexico.Hoy(reloj), ct);

        var empresa = await empresas.ObtenerActivaParaCambiarAsync(empresaActual, ct);
        var antes = DatosFiscalesEnBitacora.De(empresa);
        var cambio = empresa.ActualizarDatosFiscales(
            datos.Valor with
            {
                SinRetencionDeIsr = comando.SinRetencionDeIsr,
                EstimuloFronterizo = comando.EstimuloFronterizo,
            },
            regimen);
        if (cambio.Error is { } noAplican)
        {
            return noAplican;
        }

        if (!cambio.Valor)
        {
            return EmpresaDto.De(empresa);
        }

        bitacora.Registrar(
            AccionesDelNucleo.DatosFiscalesCambiados,
            AccionesDelNucleo.EntidadEmpresa,
            empresa.Id,
            antes,
            DatosFiscalesEnBitacora.De(empresa));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => EmpresaDto.De(empresa),
            ErrorDeConflicto => new ErrorDeConflicto($"Ya hay otra empresa registrada con el RFC {empresa.Rfc}."),
            var otro => otro,
        };
    }
}
