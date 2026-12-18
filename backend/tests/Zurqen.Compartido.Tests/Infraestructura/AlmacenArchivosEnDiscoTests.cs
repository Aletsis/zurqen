using System.Text;
using Microsoft.Extensions.Logging;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Infraestructura;

namespace Zurqen.Compartido.Tests.Infraestructura;

/// <summary>RF-NUC-10 (S2, D6) y RNF-SEG-02: archivos en disco, separados por empresa.</summary>
public sealed class AlmacenArchivosEnDiscoTests : IDisposable
{
    private const string Clave = "logotipo/abc-1.png";

    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("zurqen-almacen-");
    private readonly Guid _empresa = Guid.CreateVersion7();
    private readonly Registro _registro = new();

    public void Dispose() => _carpeta.Delete(recursive: true);

    private AlmacenArchivosEnDisco Almacen(Guid? empresa) =>
        new(new CarpetaDeArchivos(Path.Combine(_carpeta.FullName, "raiz")), new EmpresaFija(empresa), _registro);

    private string Ruta(string clave = Clave) =>
        Path.Combine(_carpeta.FullName, "raiz", _empresa.ToString(), clave.Replace('/', Path.DirectorySeparatorChar));

    private static byte[] Bytes(string texto) => Encoding.UTF8.GetBytes(texto);

    [Fact]
    public async Task Lo_que_se_guarda_se_lee_en_la_carpeta_de_la_empresa()
    {
        await Almacen(_empresa).GuardarAsync(Clave, Bytes("uno"), default);

        Assert.Equal(Bytes("uno"), await Almacen(_empresa).LeerAsync(Clave, default));
        Assert.Equal(Bytes("uno"), await File.ReadAllBytesAsync(Ruta()));
    }

    [Fact]
    public async Task Guardar_otra_vez_reemplaza_y_no_deja_temporales()
    {
        await Almacen(_empresa).GuardarAsync(Clave, Bytes("un contenido largo"), default);
        await Almacen(_empresa).GuardarAsync(Clave, Bytes("dos"), default);

        Assert.Equal(Bytes("dos"), await Almacen(_empresa).LeerAsync(Clave, default));
        Assert.Equal([Ruta()], Directory.GetFiles(Path.GetDirectoryName(Ruta())!));
    }

    [Fact]
    public async Task Si_se_cancela_a_la_mitad_no_queda_nada()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Almacen(_empresa).GuardarAsync(Clave, Bytes("uno"), new CancellationToken(true)));

        Assert.Empty(_carpeta.GetFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task RNF_SEG_02_una_empresa_no_lee_ni_borra_los_archivos_de_otra()
    {
        var otra = Almacen(Guid.CreateVersion7());
        await Almacen(_empresa).GuardarAsync(Clave, Bytes("uno"), default);

        Assert.Null(await otra.LeerAsync(Clave, default));
        await otra.BorrarAsync(Clave, default);

        Assert.True(File.Exists(Ruta()));
    }

    [Fact]
    public async Task Sin_empresa_activa_no_hay_archivos()
    {
        var sinEmpresa = Almacen(null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sinEmpresa.GuardarAsync(Clave, Bytes("x"), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => sinEmpresa.LeerAsync(Clave, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => sinEmpresa.BorrarAsync(Clave, default));
    }

    [Theory]
    [InlineData("../otra/logotipo.png")]
    [InlineData("logotipo/../../x.png")]
    [InlineData("/etc/passwd.txt")]
    [InlineData("logotipo//x.png")]
    [InlineData("logotipo\\x.png")]
    [InlineData("logotipo/x")]
    [InlineData("logotipo/X.png")]
    [InlineData("logotipo/x.png\n")]
    [InlineData("")]
    public async Task Una_clave_que_podria_salir_de_la_carpeta_se_rechaza(string clave)
    {
        var almacen = Almacen(_empresa);

        var error = await Assert.ThrowsAsync<ArgumentException>(() => almacen.GuardarAsync(clave, Bytes("x"), default));
        await Assert.ThrowsAsync<ArgumentException>(() => almacen.LeerAsync(clave, default));
        await Assert.ThrowsAsync<ArgumentException>(() => almacen.BorrarAsync(clave, default));

        Assert.Equal("clave", error.ParamName);
        Assert.Empty(_carpeta.GetFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Borrar_quita_el_archivo_y_si_no_existe_no_pasa_nada()
    {
        var almacen = Almacen(_empresa);
        await almacen.BorrarAsync(Clave, default);
        await almacen.GuardarAsync(Clave, Bytes("uno"), default);

        await almacen.BorrarAsync(Clave, default);

        Assert.False(File.Exists(Ruta()));
        Assert.Null(await almacen.LeerAsync(Clave, default));
        Assert.Empty(_registro.Avisos);
    }

    [Fact]
    public async Task En_Linux_y_macOS_solo_el_usuario_del_servicio_lee_los_archivos()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        await Almacen(_empresa).GuardarAsync(Clave, Bytes("uno"), default);

        const UnixFileMode Archivo = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        Assert.Equal(Archivo, File.GetUnixFileMode(Ruta()));
        var carpeta = Path.GetDirectoryName(Ruta())!;
        Assert.Equal(Archivo | UnixFileMode.UserExecute, File.GetUnixFileMode(carpeta));
        Assert.Equal(Archivo | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.GetDirectoryName(carpeta)!));
    }

    [Fact]
    public async Task Si_el_sistema_no_deja_borrar_lo_registra_y_sigue()
    {
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
        {
            return; // root puede borrar aunque la carpeta sea de solo lectura.
        }

        var almacen = Almacen(_empresa);
        await almacen.GuardarAsync(Clave, Bytes("uno"), default);
        var carpeta = Path.GetDirectoryName(Ruta())!;
        File.SetUnixFileMode(carpeta, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            await almacen.BorrarAsync(Clave, default);
        }
        finally
        {
            File.SetUnixFileMode(carpeta, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.True(File.Exists(Ruta()));
        Assert.Equal([$"No se pudo borrar el archivo {Ruta()}; queda huérfano."], _registro.Avisos);
    }

    private sealed class EmpresaFija(Guid? id) : IEmpresaActual
    {
        public Guid? EmpresaId => id;
    }

    private sealed class Registro : ILogger<AlmacenArchivosEnDisco>
    {
        public List<string> Avisos { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel nivel, EventId id, TState estado, Exception? causa, Func<TState, Exception?, string> formato)
        {
            Assert.Equal(LogLevel.Warning, nivel);
            Assert.NotNull(causa);
            Avisos.Add(formato(estado, causa));
        }
    }
}
