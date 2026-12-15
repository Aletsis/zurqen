using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Tests.Soporte;

internal sealed class UsuariosEnMemoria : IUsuariosRepositorio
{
    public List<Usuario> Guardados { get; } = [];

    /// <summary>Lo que fijó <see cref="ObtenerParaInicioDeSesionAsync"/> como usuario actual.</summary>
    public Guid? UsuarioActivado { get; private set; }

    public Task<Usuario?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardados.SingleOrDefault(u => u.Id == id));

    public Task<bool> ExisteCorreoAsync(CorreoElectronico correo, CancellationToken ct) =>
        Task.FromResult(Guardados.Any(u => u.Correo == correo));

    public Task<Usuario?> ObtenerParaInicioDeSesionAsync(CorreoElectronico correo, CancellationToken ct)
    {
        var usuario = Guardados.SingleOrDefault(u => u.Correo == correo);
        UsuarioActivado = usuario?.Id;
        return Task.FromResult(usuario);
    }

    public void Agregar(Usuario usuario) => Guardados.Add(usuario);
}

internal sealed class MembresiasEnMemoria : IMembresiasRepositorio
{
    public List<Membresia> Guardadas { get; } = [];

    public Task<Membresia?> ObtenerAsync(Guid empresaId, Guid usuarioId, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId));

    public Task<IReadOnlyList<Membresia>> ListarActivasAsync(Guid usuarioId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Membresia>>(
            Guardadas.Where(m => m.UsuarioId == usuarioId && m.Activa).OrderBy(m => m.Id).ToList());

    public void Agregar(Membresia membresia) => Guardadas.Add(membresia);

    public Membresia Agregar(Guid empresaId, Guid usuarioId, params Funcion[] funciones)
    {
        var membresia = Membresia.Crear(usuarioId, funciones.Length > 0 ? funciones : [Funcion.Ventas]).Valor;
        membresia.AsignarEmpresa(empresaId);
        Guardadas.Add(membresia);
        return membresia;
    }
}

internal sealed class EmpresasEnMemoria : IEmpresasRepositorio, IActivacionDeEmpresa
{
    public List<Empresa> Guardadas { get; } = [];

    public Guid? Activa { get; private set; }

    public Task<Empresa?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(e => e.Id == id));

    public void Agregar(Empresa empresa) => Guardadas.Add(empresa);

    public void Activar(Guid empresaId) => Activa = empresaId;
}

/// <summary>Autenticador que responde lo que se le indique y recuerda las sesiones que abrió o cerró.</summary>
internal sealed class AutenticadorFalso : IAutenticador
{
    public VerificacionDeCredenciales Respuesta { get; set; } = new VerificacionDeCredenciales.Incorrectas();

    public (string Correo, string Contrasena)? Verificado { get; private set; }

    public List<(Usuario Usuario, Guid EmpresaId)> Abiertas { get; } = [];

    public int Cerradas { get; private set; }

    public Task<VerificacionDeCredenciales> VerificarAsync(string correo, string contrasena, CancellationToken ct)
    {
        Verificado = (correo, contrasena);
        return Task.FromResult(Respuesta);
    }

    public Task AbrirSesionAsync(Usuario usuario, Guid empresaId)
    {
        Abiertas.Add((usuario, empresaId));
        return Task.CompletedTask;
    }

    public Task CerrarSesionAsync()
    {
        Cerradas++;
        return Task.CompletedTask;
    }
}

/// <summary>"Cifra" anteponiendo un prefijo: fácil de verificar en las pruebas.</summary>
internal sealed class ContrasenasFalsas : IContrasenas
{
    public string Cifrar(Usuario usuario, string contrasena) => $"cifrada:{contrasena}";

    public bool Verificar(Usuario usuario, string contrasena) => usuario.HashDeContrasena == $"cifrada:{contrasena}";
}

internal sealed class GeneradorFijo(string contrasena = "temp-oral-1234-abcd") : IGeneradorDeContrasenas
{
    public string Generar() => contrasena;
}

internal sealed class ContextoFijo(Guid? empresaId, Guid? usuarioId) : IEmpresaActual, IUsuarioActual
{
    public Guid? EmpresaId { get; } = empresaId;

    public Guid? UsuarioId { get; } = usuarioId;
}
