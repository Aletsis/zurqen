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
