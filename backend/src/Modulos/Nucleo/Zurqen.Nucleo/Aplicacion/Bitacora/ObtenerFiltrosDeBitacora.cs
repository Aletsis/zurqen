using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Aplicacion.Bitacora;

/// <summary>Opciones para los filtros de Configuración › Bitácora (RF-NUC-05; S1, PR 8).</summary>
public sealed record ObtenerFiltrosDeBitacora;

/// <summary>Una persona que se puede elegir en el filtro.</summary>
public sealed record PersonaDeBitacoraDto(Guid Id, string Nombre, string Correo);

/// <summary>
/// <paramref name="Personas"/>: las de la empresa, activas o no, por nombre. <paramref name="Acciones"/>: las que ya hay
/// en la bitácora, así que incluye las de otros módulos sin que el Núcleo las conozca.
/// </summary>
public sealed record FiltrosDeBitacoraDto(IReadOnlyList<PersonaDeBitacoraDto> Personas, IReadOnlyList<string> Acciones);

/// <summary>
/// Exige <c>VerBitacora</c>, no <c>AdministrarUsuarios</c>: quien revisa la bitácora (Administración) puede no
/// administrar personas, y aun así necesita elegir a quién buscar.
/// </summary>
public sealed class ObtenerFiltrosDeBitacoraManejador(IBitacoraRepositorio bitacora, IEmpresaActual empresaActual)
    : IManejador<ObtenerFiltrosDeBitacora, FiltrosDeBitacoraDto>
{
    public async Task<Resultado<FiltrosDeBitacoraDto>> ManejarAsync(ObtenerFiltrosDeBitacora consulta, CancellationToken ct)
    {
        var empresaId = empresaActual.EmpresaId
            ?? throw new InvalidOperationException("Consultar la bitácora exige una empresa activa.");
        var personas = await bitacora.ListarPersonasAsync(empresaId, ct);
        var acciones = await bitacora.ListarAccionesAsync(ct);
        return new FiltrosDeBitacoraDto(
            personas.Select(p => new PersonaDeBitacoraDto(p.Id, p.Nombre, p.Correo)).ToList(), acciones);
    }
}
