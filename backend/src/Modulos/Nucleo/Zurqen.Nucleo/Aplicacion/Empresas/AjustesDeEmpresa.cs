using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>
/// Enciende o apaga "El número de empleado es obligatorio" en la empresa activa (RF-NUC-11). Lo cambia quien tiene
/// ConfigurarEmpresa.
/// </summary>
public sealed record CambiarNumeroDeEmpleadoObligatorio(bool? Obligatorio);

/// <summary>Ajustes de la empresa activa; también viajan en la sesión.</summary>
public sealed record AjustesDeEmpresaDto(bool NumeroDeEmpleadoObligatorio);

/// <summary>
/// Encenderlo no cambia a nadie: a quien aún no tiene número se le marca "Falta número de empleado" en Usuarios y puede
/// seguir entrando, y se le exige la próxima vez que lo editen. Si nada cambia, no guarda ni registra; si cambia, queda
/// en la bitácora con antes y después (RF-NUC-05).
/// </summary>
public sealed class CambiarNumeroDeEmpleadoObligatorioManejador(
    IEmpresaActual empresaActual,
    IEmpresasRepositorio empresas,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CambiarNumeroDeEmpleadoObligatorio, AjustesDeEmpresaDto>
{
    public async Task<Resultado<AjustesDeEmpresaDto>> ManejarAsync(
        CambiarNumeroDeEmpleadoObligatorio comando, CancellationToken ct)
    {
        if (comando.Obligatorio is not { } obligatorio)
        {
            return ErrorDeValidacion.EnCampo("obligatorio", "Indica si el número de empleado es obligatorio.");
        }

        var empresaId = empresaActual.EmpresaId
            ?? throw new InvalidOperationException("Cambiar los ajustes exige una empresa activa.");
        var empresa = await empresas.ObtenerParaCambiarAsync(empresaId, ct)
            ?? throw new InvalidOperationException("La empresa activa no existe.");

        var antes = new AjustesDeEmpresaDto(empresa.NumeroDeEmpleadoObligatorio);
        if (!empresa.ExigirNumeroDeEmpleado(obligatorio))
        {
            return antes;
        }

        var despues = new AjustesDeEmpresaDto(empresa.NumeroDeEmpleadoObligatorio);
        bitacora.Registrar(
            AccionesDelNucleo.AjustesDeEmpresaCambiados, AccionesDelNucleo.EntidadEmpresa, empresa.Id, antes, despues);
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : despues;
    }
}
