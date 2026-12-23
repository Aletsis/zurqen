using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo.Aplicacion.Funciones;

/// <summary>Agrega una función propia de la empresa (RF-NUC-03).</summary>
/// <param name="Plantilla">De dónde toma sus permisos: Ventas o Administración; null para empezar sin permisos.</param>
public sealed record CrearFuncion(string? Nombre, Plantilla? Plantilla);

/// <summary>El cuerpo de <c>PUT /permisos/funciones/{id}</c>.</summary>
public sealed record NombreDeFuncion(string? Nombre);

/// <summary>Cambia el nombre de una función (RF-NUC-03); quienes la tienen la conservan.</summary>
public sealed record RenombrarFuncion(Guid Id, string? Nombre);

/// <summary>Elimina una función que nadie tiene (RF-NUC-03).</summary>
public sealed record EliminarFuncion(Guid Id);

/// <summary>Los tres casos de uso regresan la matriz como queda, para que la pantalla no la vuelva a pedir.</summary>
public sealed class CrearFuncionManejador(
    IFuncionesRepositorio funciones,
    IAjustesDePermisoRepositorio ajustes,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    IPermisosDisponibles permisosDisponibles)
    : IManejador<CrearFuncion, MatrizDePermisosDto>
{
    public async Task<Resultado<MatrizDePermisosDto>> ManejarAsync(CrearFuncion comando, CancellationToken ct)
    {
        if (comando.Plantilla == Plantilla.Direccion)
        {
            return ErrorDeValidacion.EnCampo("plantilla", MensajesDeFunciones.DireccionEsUnica);
        }

        var creada = Funcion.Crear(comando.Nombre, comando.Plantilla);
        if (creada.Error is { } invalida)
        {
            return invalida;
        }

        var nueva = creada.Valor;
        var actuales = await funciones.ListarParaCambiarAsync(ct);
        if (actuales.FirstOrDefault(nueva.SeLlamaComo) is { } otra)
        {
            return new ErrorDeConflicto(MensajesDeFunciones.Duplicada(otra.Nombre));
        }

        var disponibles = await permisosDisponibles.ObtenerAsync(ct);
        var matriz = MatrizDePermisos.De(disponibles, [.. actuales, nueva], await ajustes.ListarAsync(ct));
        funciones.Agregar(nueva);
        bitacora.Registrar(
            AccionesDelNucleo.FuncionCreada,
            AccionesDelNucleo.EntidadFuncion,
            nueva.Id,
            null,
            FuncionEnBitacora.De(nueva, matriz.PermisosDe(nueva)));
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error ? error : MatrizDePermisosDto.Desde(disponibles, matriz);
    }
}

/// <summary>Si el nombre no cambia, no guarda ni registra.</summary>
public sealed class RenombrarFuncionManejador(
    IFuncionesRepositorio funciones,
    IAjustesDePermisoRepositorio ajustes,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    IPermisosDisponibles permisosDisponibles)
    : IManejador<RenombrarFuncion, MatrizDePermisosDto>
{
    public async Task<Resultado<MatrizDePermisosDto>> ManejarAsync(RenombrarFuncion comando, CancellationToken ct)
    {
        var actuales = await funciones.ListarParaCambiarAsync(ct);
        if (actuales.SingleOrDefault(f => f.Id == comando.Id) is not { } funcion)
        {
            return new ErrorNoEncontrado(MensajesDeFunciones.NoExiste);
        }

        var disponibles = await permisosDisponibles.ObtenerAsync(ct);
        var guardados = await ajustes.ListarAsync(ct);
        var permisos = MatrizDePermisos.De(disponibles, actuales, guardados).PermisosDe(funcion);
        var antes = FuncionEnBitacora.De(funcion, permisos);
        var cambio = funcion.Renombrar(comando.Nombre);
        if (cambio.Error is { } invalido)
        {
            return invalido;
        }

        if (cambio.Valor)
        {
            if (actuales.FirstOrDefault(f => f != funcion && f.SeLlamaComo(funcion)) is { } otra)
            {
                return new ErrorDeConflicto(MensajesDeFunciones.Duplicada(otra.Nombre));
            }

            bitacora.Registrar(
                AccionesDelNucleo.FuncionRenombrada,
                AccionesDelNucleo.EntidadFuncion,
                funcion.Id,
                antes,
                FuncionEnBitacora.De(funcion, permisos));
            var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
            if (guardado.Error is { } error)
            {
                return error;
            }
        }

        // Se arma otra vez porque el orden depende del nombre.
        return MatrizDePermisosDto.Desde(disponibles, MatrizDePermisos.De(disponibles, actuales, guardados));
    }
}

public sealed class EliminarFuncionManejador(
    IFuncionesRepositorio funciones,
    IAjustesDePermisoRepositorio ajustes,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    IPermisosDisponibles permisosDisponibles)
    : IManejador<EliminarFuncion, MatrizDePermisosDto>
{
    public async Task<Resultado<MatrizDePermisosDto>> ManejarAsync(EliminarFuncion comando, CancellationToken ct)
    {
        var actuales = await funciones.ListarParaCambiarAsync(ct);
        if (actuales.SingleOrDefault(f => f.Id == comando.Id) is not { } funcion)
        {
            return new ErrorNoEncontrado(MensajesDeFunciones.NoExiste);
        }

        if (funcion.PuedeEliminarse(await funciones.ContarPersonasAsync(funcion.Id, ct)).Error is { } regla)
        {
            return regla;
        }

        var disponibles = await permisosDisponibles.ObtenerAsync(ct);
        var guardados = await ajustes.ListarAsync(ct);
        var antes = FuncionEnBitacora.De(
            funcion, MatrizDePermisos.De(disponibles, actuales, guardados).PermisosDe(funcion));
        funciones.Quitar(funcion);
        bitacora.Registrar(
            AccionesDelNucleo.FuncionEliminada, AccionesDelNucleo.EntidadFuncion, funcion.Id, antes, null);
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error is { } error
            ? error
            : MatrizDePermisosDto.Desde(
                disponibles, MatrizDePermisos.De(disponibles, actuales.Where(f => f != funcion), guardados));
    }
}
