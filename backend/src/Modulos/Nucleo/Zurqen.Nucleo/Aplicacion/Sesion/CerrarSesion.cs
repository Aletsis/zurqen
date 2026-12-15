using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;

namespace Zurqen.Nucleo.Aplicacion.Sesion;

public sealed record CerrarSesion;

/// <summary>Cierra la sesión del navegador. Sin sesión no hace nada: cerrar dos veces no es un error.</summary>
public sealed class CerrarSesionManejador(IAutenticador autenticador) : IManejador<CerrarSesion, SinContenido>
{
    public async Task<Resultado<SinContenido>> ManejarAsync(CerrarSesion comando, CancellationToken ct)
    {
        await autenticador.CerrarSesionAsync();
        return SinContenido.Valor;
    }
}
