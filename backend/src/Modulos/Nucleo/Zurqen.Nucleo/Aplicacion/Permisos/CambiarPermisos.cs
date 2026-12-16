using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Permisos;

/// <summary>
/// Lo que debe poder hacer cada función indicada (RF-NUC-03; S1, D5 y D6): la lista completa de sus permisos y si
/// exige segundo factor. Las funciones que no se indican quedan como estaban.
/// </summary>
public sealed record CambiarPermisos(IReadOnlyList<PermisosDeFuncion>? Funciones);

public sealed record PermisosDeFuncion(Guid FuncionId, IReadOnlyList<Permiso>? Permisos, bool SegundoFactorObligatorio);

/// <summary>Cómo queda una función, para el antes y el después de la bitácora.</summary>
public sealed record FuncionEnBitacora(
    Guid Id,
    string Nombre,
    IReadOnlyList<Permiso> Permisos,
    bool SegundoFactorObligatorio);

/// <summary>
/// Guarda los ajustes de la empresa y registra en la bitácora (RF-NUC-05) las funciones que cambiaron, con antes y
/// después, en la misma transacción. Quitar un candado responde 422 sin cambiar nada. Si nada cambia, no guarda ni
/// registra.
/// </summary>
public sealed class CambiarPermisosManejador(
    IFuncionesRepositorio funciones,
    IAjustesDePermisoRepositorio ajustes,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CambiarPermisos, MatrizDePermisosDto>
{
    private sealed record Cambio(Funcion Funcion, IReadOnlySet<Permiso> Permisos, bool SegundoFactor,
        IReadOnlyList<AjusteDePermiso> Ajustes);

    public async Task<Resultado<MatrizDePermisosDto>> ManejarAsync(CambiarPermisos comando, CancellationToken ct)
    {
        if (Validar(comando) is { } invalido)
        {
            return invalido;
        }

        var guardados = await ajustes.ListarAsync(ct);
        var actual = MatrizDePermisos.De(await funciones.ListarAsync(ct), guardados);

        // Primero se revisa todo; nada cambia si una sola función no se puede cambiar.
        var cambios = new List<Cambio>();
        foreach (var pedida in comando.Funciones!)
        {
            if (actual.Buscar(pedida.FuncionId) is not { } funcion)
            {
                return ErrorDeValidacion.EnCampo("funciones", MensajesDePermisos.FuncionNoExiste);
            }

            var deseados = pedida.Permisos!.ToHashSet();
            var ajustesDeLaFuncion = MatrizDePermisos.AjustesPara(funcion, deseados);
            if (ajustesDeLaFuncion.Error is { } regla)
            {
                return regla;
            }

            if (funcion.EsDireccion && !pedida.SegundoFactorObligatorio)
            {
                return new ErrorDeRegla(MensajesDeFunciones.SegundoFactorDeDireccion);
            }

            if (!actual.PermisosDe(funcion).SetEquals(deseados)
                || funcion.SegundoFactorObligatorio != pedida.SegundoFactorObligatorio)
            {
                cambios.Add(new Cambio(funcion, deseados, pedida.SegundoFactorObligatorio, ajustesDeLaFuncion.Valor));
            }
        }

        if (cambios.Count == 0)
        {
            return MatrizDePermisosDto.Desde(actual);
        }

        var antes = cambios.Select(c => EnBitacora(c.Funcion, actual.PermisosDe(c.Funcion))).ToList();
        var cambiadas = cambios.Select(c => c.Funcion.Id).ToHashSet();
        var nuevos = cambios.SelectMany(c => c.Ajustes).ToList();
        foreach (var cambio in cambios)
        {
            cambio.Funcion.ExigirSegundoFactor(cambio.SegundoFactor);
        }

        Reemplazar(guardados.Where(a => cambiadas.Contains(a.FuncionId)).ToList(), nuevos);
        var despues = cambios.Select(c => EnBitacora(c.Funcion, c.Permisos)).ToList();
        bitacora.Registrar(AccionesDelNucleo.PermisosCambiados, AccionesDelNucleo.EntidadPermisos, null, antes, despues);

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => MatrizDePermisosDto.Desde(MatrizDePermisos.De(
                actual.Funciones, guardados.Where(a => !cambiadas.Contains(a.FuncionId)).Concat(nuevos))),
            ErrorDeConflicto => new ErrorDeConflicto(MensajesDePermisos.CambioSimultaneo),
            var otro => otro,
        };
    }

    private static FuncionEnBitacora EnBitacora(Funcion funcion, IReadOnlySet<Permiso> permisos) =>
        new(funcion.Id, funcion.Nombre, permisos.Order().ToList(), funcion.SegundoFactorObligatorio);

    private static ErrorDeValidacion? Validar(CambiarPermisos comando)
    {
        if (comando.Funciones is not { Count: > 0 } pedidas)
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDePermisos.SinFunciones);
        }

        if (pedidas.Any(f => f is null || f.Permisos is null))
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDePermisos.FaltanPermisos);
        }

        if (pedidas.Any(f => !f.Permisos!.All(Enum.IsDefined)))
        {
            return ErrorDeValidacion.EnCampo("funciones", MensajesDePermisos.PermisoNoExiste);
        }

        return pedidas.DistinctBy(f => f.FuncionId).Count() != pedidas.Count
            ? ErrorDeValidacion.EnCampo("funciones", MensajesDePermisos.FuncionRepetida)
            : null;
    }

    /// <summary>
    /// Un ajuste siempre vale lo contrario de la plantilla, así que basta comparar claves: se quitan los que ya no
    /// aplican y se agregan los nuevos, sin tocar los que siguen igual.
    /// </summary>
    private void Reemplazar(IReadOnlyList<AjusteDePermiso> anteriores, IReadOnlyList<AjusteDePermiso> nuevos)
    {
        var clavesNuevas = nuevos.Select(a => (a.FuncionId, a.Permiso)).ToHashSet();
        var clavesAnteriores = anteriores.Select(a => (a.FuncionId, a.Permiso)).ToHashSet();
        foreach (var anterior in anteriores.Where(a => !clavesNuevas.Contains((a.FuncionId, a.Permiso))))
        {
            ajustes.Quitar(anterior);
        }

        foreach (var nuevo in nuevos.Where(a => !clavesAnteriores.Contains((a.FuncionId, a.Permiso))))
        {
            ajustes.Agregar(nuevo);
        }
    }
}
