using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Contratos.Modulos;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Permisos;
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

    /// <summary>Las funciones de las empresas de estas membresías.</summary>
    public FuncionesEnMemoria Funciones { get; } = new();

    public Task<Membresia?> ObtenerAsync(Guid empresaId, Guid usuarioId, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId));

    public Task<IReadOnlyList<Membresia>> ListarActivasAsync(Guid usuarioId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Membresia>>(
            Guardadas.Where(m => m.UsuarioId == usuarioId && m.Activa).OrderBy(m => m.Id).ToList());

    /// <summary>Personas que se listan con <see cref="ListarPersonasAsync"/>; sin ellas no se lista nadie.</summary>
    public UsuariosEnMemoria? Usuarios { get; set; }

    /// <summary>Funciones bloqueadas con <see cref="BloquearDireccionAsync"/>, en orden.</summary>
    public List<Guid> Bloqueos { get; } = [];

    /// <summary>Personas que también pertenecen a otra empresa.</summary>
    public HashSet<Guid> ConOtrasEmpresas { get; } = [];

    public Task<bool> ExisteNumeroDeEmpleadoAsync(
        Guid empresaId, NumeroDeEmpleado numero, Guid? exceptoUsuarioId, CancellationToken ct) =>
        Task.FromResult(Guardadas.Exists(m =>
            m.EmpresaId == empresaId && m.NumeroDeEmpleado == numero && m.UsuarioId != exceptoUsuarioId));

    public Task<IReadOnlyList<PersonaDeLaEmpresa>> ListarPersonasAsync(
        Guid empresaId, SolicitudDePagina pagina, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PersonaDeLaEmpresa>>((
            from m in Guardadas
            where m.EmpresaId == empresaId
            join u in Usuarios?.Guardados ?? [] on m.UsuarioId equals u.Id
            where pagina.DespuesDe is not { } d || u.Id.CompareTo(d) > 0
            orderby u.Id
            select new PersonaDeLaEmpresa(u, m)).Take(pagina.CantidadALeer).ToList());

    public Task<IReadOnlySet<Guid>> BloquearDireccionAsync(Guid funcionId, CancellationToken ct)
    {
        Bloqueos.Add(funcionId);
        return Task.FromResult<IReadOnlySet<Guid>>(
            Guardadas.Where(m => m.Activa && m.Tiene(funcionId)).Select(m => m.UsuarioId).ToHashSet());
    }

    public Task<bool> TieneOtrasEmpresasAsync(Guid usuarioId, CancellationToken ct) =>
        Task.FromResult(ConOtrasEmpresas.Contains(usuarioId));

    public void Agregar(Membresia membresia) => Guardadas.Add(membresia);

    public Membresia Agregar(Guid empresaId, Guid usuarioId, params Plantilla[] funciones)
    {
        var membresia = Membresia.Crear(usuarioId, Funciones.Ids(empresaId, funciones)).Valor;
        membresia.AsignarEmpresa(empresaId);
        Guardadas.Add(membresia);
        return membresia;
    }
}

/// <summary>
/// Funciones de varias empresas. Como la RLS real, <see cref="ListarAsync"/> regresa solo las de la empresa activa
/// (<see cref="EmpresaActiva"/>) o, si no se fijó, todas.
/// </summary>
internal sealed class FuncionesEnMemoria : IFuncionesRepositorio
{
    public List<Funcion> Guardadas { get; } = [];

    public Guid? EmpresaActiva { get; set; }

    public int Lecturas { get; private set; }

    public Task<IReadOnlyList<Funcion>> ListarAsync(CancellationToken ct)
    {
        Lecturas++;
        return Task.FromResult(Funcion.EnOrden(
            Guardadas.Where(f => EmpresaActiva is not { } id || f.EmpresaId == id)));
    }

    /// <summary>Lo que se bloqueó, en orden: "empresa" y el id de cada función.</summary>
    public List<string> Bloqueos { get; } = [];

    /// <summary>Cuántas personas tienen cada función.</summary>
    public Dictionary<Guid, int> Personas { get; } = [];

    public Task<IReadOnlyList<Funcion>> ListarParaCambiarAsync(CancellationToken ct)
    {
        Bloqueos.Add("empresa");
        return ListarAsync(ct);
    }

    public Task<int> ContarPersonasAsync(Guid funcionId, CancellationToken ct)
    {
        Bloqueos.Add(funcionId.ToString());
        return Task.FromResult(Personas.GetValueOrDefault(funcionId));
    }

    public void Agregar(Funcion funcion) => Guardadas.Add(funcion);

    public void Quitar(Funcion funcion) => Guardadas.Remove(funcion);

    /// <summary>Las funciones de sistema de la empresa, creadas la primera vez que se piden.</summary>
    public IReadOnlyList<Funcion> DeSistema(Guid empresaId)
    {
        if (!Guardadas.Any(f => f.EmpresaId == empresaId))
        {
            foreach (var funcion in Funcion.DeSistema())
            {
                funcion.AsignarEmpresa(empresaId);
                Guardadas.Add(funcion);
            }
        }

        return Guardadas.Where(f => f.EmpresaId == empresaId && f.Plantilla is not null).ToList();
    }

    public Funcion De(Guid empresaId, Plantilla plantilla) => DeSistema(empresaId).Single(f => f.Plantilla == plantilla);

    /// <summary>Ids de las funciones de sistema con esas plantillas (Ventas si no se indica ninguna).</summary>
    public List<Guid> Ids(Guid empresaId, params Plantilla[] plantillas) =>
        (plantillas.Length > 0 ? plantillas : [Plantilla.Ventas]).Select(p => De(empresaId, p).Id).ToList();
}

internal sealed class AjustesEnMemoria : IAjustesDePermisoRepositorio
{
    public List<AjusteDePermiso> Guardados { get; } = [];

    public int Lecturas { get; private set; }

    public Task<IReadOnlyList<AjusteDePermiso>> ListarAsync(CancellationToken ct)
    {
        Lecturas++;
        return Task.FromResult<IReadOnlyList<AjusteDePermiso>>(Guardados.ToList());
    }

    public void Agregar(AjusteDePermiso ajuste) => Guardados.Add(ajuste);

    public void Quitar(AjusteDePermiso ajuste) => Guardados.Remove(ajuste);
}

/// <summary>Los de <see cref="PermisosDelNucleo.Declaraciones"/>, o los que indique la prueba (RF-NUC-13).</summary>
internal sealed class PermisosDisponiblesFijos(IReadOnlyList<DeclaracionDePermiso>? disponibles = null)
    : IPermisosDisponibles
{
    public IReadOnlyList<DeclaracionDePermiso> Disponibles { get; set; } = disponibles ?? PermisosDelNucleo.Declaraciones;

    public Task<IReadOnlyList<DeclaracionDePermiso>> ObtenerAsync(CancellationToken ct) => Task.FromResult(Disponibles);
}

/// <summary>Solo el Núcleo, o las claves que indique la prueba (RF-NUC-13).</summary>
internal sealed class ModulosActivosFijos(params string[] claves) : IModulosActivos
{
    public IReadOnlyList<string> Claves { get; set; } = claves.Length == 0 ? ["nucleo"] : claves;

    public Task<IReadOnlyList<string>> ObtenerAsync(CancellationToken ct) => Task.FromResult(Claves);
}

/// <summary>Todo contratado menos lo que excluya la prueba (RF-NUC-16).</summary>
internal sealed class ContratadosFalsos : IModulosContratados
{
    public HashSet<string> Excluidos { get; } = [];

    public Task<bool> IncluyeAsync(string clave, CancellationToken ct) => Task.FromResult(!Excluidos.Contains(clave));
}

/// <summary>Los módulos de una sola empresa; cuenta las lecturas con bloqueo.</summary>
internal sealed class ModulosDeEmpresaEnMemoria : IModulosDeEmpresaRepositorio
{
    public List<ModuloDeEmpresa> Guardados { get; } = [];

    public int Bloqueos { get; private set; }

    public Task<IReadOnlyList<ModuloDeEmpresa>> ListarAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ModuloDeEmpresa>>(Guardados.ToList());

    public Task<IReadOnlyList<ModuloDeEmpresa>> ListarParaCambiarAsync(CancellationToken ct)
    {
        Bloqueos++;
        return ListarAsync(ct);
    }

    public void Agregar(ModuloDeEmpresa modulo) => Guardados.Add(modulo);
}

internal sealed class EmpresasEnMemoria : IEmpresasRepositorio, IActivacionDeEmpresa
{
    public List<Empresa> Guardadas { get; } = [];

    public Guid? Activa { get; private set; }

    public Task<Empresa?> ObtenerAsync(Guid id, CancellationToken ct) =>
        Task.FromResult(Guardadas.SingleOrDefault(e => e.Id == id));

    public Task<Empresa?> ObtenerParaCambiarAsync(Guid id, CancellationToken ct) => ObtenerAsync(id, ct);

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

    public List<(Usuario Usuario, Guid EmpresaId)> Pendientes { get; } = [];

    /// <summary>Lo que regresa <see cref="ObtenerInicioPendienteAsync"/>.</summary>
    public InicioPendiente? Pendiente { get; set; }

    public DateTimeOffset? Bloqueo { get; set; }

    /// <summary>Al llegar a este número de intentos fallidos, la cuenta queda bloqueada hasta <see cref="BloqueoNuevo"/>.</summary>
    public int IntentosParaBloquear { get; set; } = int.MaxValue;

    public DateTimeOffset BloqueoNuevo { get; set; } = DateTimeOffset.UnixEpoch.AddYears(60);

    public int IntentosFallidos { get; private set; }

    public Task AbrirInicioPendienteAsync(Usuario usuario, Guid empresaId)
    {
        Pendientes.Add((usuario, empresaId));
        return Task.CompletedTask;
    }

    public Task<InicioPendiente?> ObtenerInicioPendienteAsync(CancellationToken ct) => Task.FromResult(Pendiente);

    public Task<DateTimeOffset?> BloqueadaHastaAsync(Usuario usuario) => Task.FromResult(Bloqueo);

    public Task<DateTimeOffset?> RegistrarIntentoFallidoAsync(Usuario usuario)
    {
        if (++IntentosFallidos >= IntentosParaBloquear)
        {
            Bloqueo = BloqueoNuevo;
        }

        return Task.FromResult(Bloqueo);
    }
}

/// <summary>TOTP que acepta un solo código y lo atribuye al paso que se le indique.</summary>
internal sealed class TotpFalso : IAutenticadorTotp
{
    public const string CodigoValido = "123456";

    public long Paso { get; set; } = 1000;

    public int ClavesGeneradas { get; private set; }

    public (string Clave, string Codigo)? Verificado { get; private set; }

    public ClaveDeAutenticador NuevaClave()
    {
        ClavesGeneradas++;
        return new ClaveDeAutenticador($"cifrada-{ClavesGeneradas}", $"CLAVE{ClavesGeneradas}");
    }

    public long? Verificar(string claveCifrada, string codigo)
    {
        Verificado = (claveCifrada, codigo);
        return codigo == CodigoValido ? Paso : null;
    }
}

/// <summary>Códigos fijos que se "cifran" con un prefijo.</summary>
internal sealed class CodigosFalsos : ICodigosDeRecuperacion
{
    public static readonly IReadOnlyList<string> Generados = ["uno", "dos", "tres"];

    public IReadOnlyList<string> Generar() => Generados;

    public string Cifrar(string codigo) => $"cifrado:{codigo.Trim()}";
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
