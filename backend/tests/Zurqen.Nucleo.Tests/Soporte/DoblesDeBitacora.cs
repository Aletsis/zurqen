using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Infraestructura.Bitacora;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>Lo que se pidió registrar, con <c>antes</c> y <c>despues</c> ya en JSON y la empresa activa en ese momento.</summary>
internal sealed record RegistroPedido(
    string Accion, string Entidad, Guid? EntidadId, string? Antes, string? Despues, Guid? Empresa);

/// <summary>Bitácora que recuerda los registros; lee la empresa activa de <see cref="EmpresasEnMemoria"/>.</summary>
internal sealed class BitacoraEnMemoria(EmpresasEnMemoria? empresas = null) : IBitacora
{
    public List<RegistroPedido> Registros { get; } = [];

    public void Registrar(string accion, string entidad, Guid? entidadId, object? antes = null, object? despues = null) =>
        Registros.Add(new RegistroPedido(
            accion,
            entidad,
            entidadId,
            SerializadorDeBitacora.Serializar(antes),
            SerializadorDeBitacora.Serializar(despues),
            empresas?.Activa));
}

/// <summary>Dobles para armar <see cref="BitacoraDeSesion"/> y revisar lo que registró.</summary>
internal sealed class DoblesDeBitacora(MembresiasEnMemoria membresias, IUnidadDeTrabajo unidadDeTrabajo)
{
    public EmpresasEnMemoria Empresas { get; } = new();

    public BitacoraEnMemoria Bitacora { get; private set; } = null!;

    public BitacoraDeSesion Crear()
    {
        Bitacora = new BitacoraEnMemoria(Empresas);
        return new BitacoraDeSesion(Bitacora, Empresas, membresias, unidadDeTrabajo);
    }
}

/// <summary>Repositorio de lectura que regresa lo indicado y recuerda con qué se llamó.</summary>
internal sealed class BitacoraRepositorioFalso : IBitacoraRepositorio
{
    public List<RegistroConUsuario> Registros { get; } = [];

    public (FiltroDeBitacora Filtro, SolicitudDePagina Pagina)? Consultado { get; private set; }

    public Task<IReadOnlyList<RegistroConUsuario>> ListarAsync(
        FiltroDeBitacora filtro, SolicitudDePagina pagina, CancellationToken ct)
    {
        Consultado = (filtro, pagina);
        return Task.FromResult<IReadOnlyList<RegistroConUsuario>>(Registros.Take(pagina.CantidadALeer).ToList());
    }

    public List<PersonaDeLaBitacora> Personas { get; } = [];

    public List<string> Acciones { get; } = [];

    public Guid? EmpresaConsultada { get; private set; }

    public Task<IReadOnlyList<PersonaDeLaBitacora>> ListarPersonasAsync(Guid empresaId, CancellationToken ct)
    {
        EmpresaConsultada = empresaId;
        return Task.FromResult<IReadOnlyList<PersonaDeLaBitacora>>(Personas);
    }

    public Task<IReadOnlyList<string>> ListarAccionesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<string>>(Acciones);
}
