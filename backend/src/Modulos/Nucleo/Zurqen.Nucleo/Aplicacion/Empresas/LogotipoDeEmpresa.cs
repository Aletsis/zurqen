using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Empresas;

namespace Zurqen.Nucleo.Aplicacion.Empresas;

/// <summary>Sube o reemplaza el logotipo de la empresa activa (RF-NUC-10).</summary>
public sealed record CambiarLogotipo(ReadOnlyMemory<byte> Contenido);

/// <summary>El logotipo en la bitácora (RF-NUC-05): qué archivo es, no la imagen.</summary>
public sealed record LogotipoEnBitacora(string Archivo, string TipoDeContenido, int Bytes)
{
    internal static LogotipoEnBitacora? De(Logotipo? l) =>
        l is null ? null : new(l.Archivo, l.TipoDeContenido, l.Bytes);
}

/// <summary>
/// Guarda primero el archivo, con un nombre nuevo, y después el cambio: si el archivo no se pudo guardar, la empresa
/// conserva su logotipo. El archivo anterior se borra hasta que el cambio quedó confirmado.
/// </summary>
public sealed class CambiarLogotipoManejador(
    IEmpresaActual empresaActual,
    IEmpresasRepositorio empresas,
    IAlmacenArchivos archivos,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo)
    : IManejador<CambiarLogotipo, EmpresaDto>
{
    public async Task<Resultado<EmpresaDto>> ManejarAsync(CambiarLogotipo comando, CancellationToken ct)
    {
        var logotipo = Logotipo.Crear(comando.Contenido.Span);
        if (logotipo.Error is { } invalido)
        {
            return invalido;
        }

        var empresa = await empresas.ObtenerActivaParaCambiarAsync(empresaActual, ct);
        await archivos.GuardarAsync(logotipo.Valor.Archivo, comando.Contenido, ct);

        var anterior = empresa.CambiarLogotipo(logotipo.Valor);
        bitacora.Registrar(
            AccionesDelNucleo.LogotipoCambiado,
            AccionesDelNucleo.EntidadEmpresa,
            empresa.Id,
            LogotipoEnBitacora.De(anterior),
            LogotipoEnBitacora.De(logotipo.Valor));

        // Si guardar lanza una excepción no se sabe si el cambio quedó, así que no se borra nada: un archivo de más no
        // estorba y uno de menos sí. Los borrados no se cancelan con la petición: la operación ya terminó.
        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        if (guardado.Error is { } error)
        {
            await archivos.BorrarAsync(logotipo.Valor.Archivo, CancellationToken.None);
            return error;
        }

        if (anterior is not null)
        {
            await archivos.BorrarAsync(anterior.Archivo, CancellationToken.None);
        }

        return EmpresaDto.De(empresa);
    }
}

public sealed record ObtenerLogotipo;

public sealed record ImagenDeLogotipo(byte[] Contenido, string TipoDeContenido);

public sealed class ObtenerLogotipoManejador(
    IEmpresaActual empresaActual, IEmpresasRepositorio empresas, IAlmacenArchivos archivos)
    : IManejador<ObtenerLogotipo, ImagenDeLogotipo>
{
    public const string SinLogotipo = "La empresa todavía no tiene logotipo.";

    public const string SinArchivo = "No se encontró la imagen del logotipo en el servidor; vuelve a subirla.";

    public async Task<Resultado<ImagenDeLogotipo>> ManejarAsync(ObtenerLogotipo solicitud, CancellationToken ct)
    {
        var empresa = await empresas.ObtenerActivaAsync(empresaActual, ct);
        if (empresa.Logotipo is not { } logotipo)
        {
            return new ErrorNoEncontrado(SinLogotipo);
        }

        return await archivos.LeerAsync(logotipo.Archivo, ct) is { } contenido
            ? new ImagenDeLogotipo(contenido, logotipo.TipoDeContenido)
            : new ErrorNoEncontrado(SinArchivo);
    }
}
