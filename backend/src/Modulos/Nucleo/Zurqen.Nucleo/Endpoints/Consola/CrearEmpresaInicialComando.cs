using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Nucleo.Aplicacion.Usuarios;

namespace Zurqen.Nucleo.Endpoints.Consola;

/// <summary>
/// <c>crear-empresa-inicial --rfc … --razon-social … --regimen-fiscal … --codigo-postal … --correo … --nombre …
/// --apellido-paterno … [--apellido-materno …] [--modulos comercial,…]</c>
/// </summary>
internal sealed class CrearEmpresaInicialComando : IComandoDeConsola
{
    public string Nombre => "crear-empresa-inicial";

    public string Descripcion =>
        "Da de alta una empresa y a su primera persona de Dirección con una contraseña temporal. Argumentos: "
        + "--rfc, --razon-social, --regimen-fiscal, --codigo-postal, --correo, --nombre, --apellido-paterno; opcionales: "
        + "--apellido-materno y --modulos, con las claves de los que nacen activos, separadas por comas.";

    public async Task<int> EjecutarAsync(
        IServiceProvider servicios, IConfiguration argumentos, TextWriter salida, TextWriter errores, CancellationToken ct)
    {
        var manejador = servicios.GetRequiredService<IManejador<CrearEmpresaInicial, EmpresaInicialCreada>>();
        var resultado = await manejador.ManejarAsync(
            new CrearEmpresaInicial(
                argumentos["rfc"],
                argumentos["razon-social"],
                argumentos["regimen-fiscal"],
                argumentos["codigo-postal"],
                argumentos["correo"],
                argumentos["nombre"],
                argumentos["apellido-paterno"],
                argumentos["apellido-materno"],
                argumentos["modulos"]),
            ct);

        if (resultado.Error is { } error)
        {
            await errores.WriteLineAsync(TextoDeConsola.Error(error));
            return 1;
        }

        var creada = resultado.Valor;
        await salida.WriteLineAsync($"Empresa creada: {creada.EmpresaId}");
        await salida.WriteLineAsync($"Persona de Dirección: {creada.Correo}");
        await salida.WriteLineAsync($"Contraseña temporal: {creada.ContrasenaTemporal}");
        await salida.WriteLineAsync("Entrégala por un medio seguro; ZURQEN pedirá cambiarla al entrar.");
        return 0;
    }
}
