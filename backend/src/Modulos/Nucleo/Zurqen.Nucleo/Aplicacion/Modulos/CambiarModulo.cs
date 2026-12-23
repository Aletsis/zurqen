using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Modulos;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Modulos;

namespace Zurqen.Nucleo.Aplicacion.Modulos;

/// <summary>El cuerpo de <c>PUT /modulos/{clave}</c>.</summary>
public sealed record EstadoDeModulo(bool? Activo);

/// <summary>Activa o desactiva un módulo en la empresa activa (RF-NUC-13).</summary>
public sealed record CambiarModulo(string Clave, bool? Activo);

/// <summary>Lo que queda en la bitácora de cada cambio.</summary>
public sealed record ModuloEnBitacora(string Clave, string Nombre, bool Activo);

/// <summary>
/// Pedir el estado que ya tiene no cambia nada ni va a la bitácora. Desactivar no borra datos: el módulo deja de
/// verse y sus permisos dejan de conceder, y al reactivarlo todo sigue como estaba. Se niega si el módulo tiene trabajo a
/// medias (<see cref="IRevisionAlDesactivar"/>).
/// </summary>
public sealed class CambiarModuloManejador(
    ReglasDeModulos reglas,
    IModulosDeEmpresaRepositorio modulos,
    IModulosContratados contratados,
    IEnumerable<IRevisionAlDesactivar> revisiones,
    IUsuarioActual usuarioActual,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<CambiarModulo, IReadOnlyList<ModuloDto>>
{
    public async Task<Resultado<IReadOnlyList<ModuloDto>>> ManejarAsync(CambiarModulo comando, CancellationToken ct)
    {
        if (comando.Activo is not { } activar)
        {
            return ErrorDeValidacion.EnCampo("activo", MensajesDeModulos.IndicaActivo);
        }

        if (reglas.Buscar(comando.Clave) is not { } manifiesto)
        {
            return new ErrorNoEncontrado(MensajesDeModulos.NoExiste(comando.Clave));
        }

        if (activar && !manifiesto.EsBase && !await contratados.IncluyeAsync(manifiesto.Clave, ct))
        {
            return new ErrorDeRegla(MensajesDeModulos.NoContratado);
        }

        var guardados = await modulos.ListarParaCambiarAsync(ct);
        var activos = reglas.Activos(guardados.Where(m => m.Activo).Select(m => m.Clave));
        if (activos.Contains(manifiesto.Clave) == activar)
        {
            return Resultado<IReadOnlyList<ModuloDto>>.Exito(await ModulosDto.ArmarAsync(reglas, activos, contratados, ct));
        }

        if (reglas.ValidarCambio(manifiesto, activar, activos) is { } error)
        {
            return error;
        }

        if (!activar && await TrabajoPendienteAsync(manifiesto.Clave, ct) is { } motivo)
        {
            return new ErrorDeRegla(motivo);
        }

        var ahora = reloj.GetUtcNow();
        var por = usuarioActual.UsuarioId;
        var modulo = guardados.FirstOrDefault(m => m.Clave == manifiesto.Clave);
        if (modulo is null)
        {
            modulo = ModuloDeEmpresa.Activar(manifiesto.Clave, ahora, por);
            modulos.Agregar(modulo);
        }
        else if (activar)
        {
            modulo.Reactivar(ahora, por);
        }
        else
        {
            modulo.Desactivar(ahora, por);
        }

        bitacora.Registrar(
            activar ? AccionesDelNucleo.ModuloActivado : AccionesDelNucleo.ModuloDesactivado,
            AccionesDelNucleo.EntidadModulo,
            modulo.Id,
            new ModuloEnBitacora(manifiesto.Clave, manifiesto.Nombre, !activar),
            new ModuloEnBitacora(manifiesto.Clave, manifiesto.Nombre, activar));

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        var nuevos = activar ? activos.Append(manifiesto.Clave) : activos.Where(c => c != manifiesto.Clave);
        return guardado.Error switch
        {
            null => Resultado<IReadOnlyList<ModuloDto>>.Exito(
                await ModulosDto.ArmarAsync(reglas, reglas.Activos(nuevos), contratados, ct)),
            ErrorDeConflicto => new ErrorDeConflicto(MensajesDeModulos.CambioSimultaneo),
            var otro => otro,
        };
    }

    private async Task<string?> TrabajoPendienteAsync(string clave, CancellationToken ct)
    {
        foreach (var revision in revisiones.Where(r => r.Modulo == clave))
        {
            if (await revision.MotivoAsync(ct) is { } motivo)
            {
                return motivo;
            }
        }

        return null;
    }
}
