using Microsoft.AspNetCore.Identity;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>Identity busca por el correo normalizado igual que el dominio: sin espacios y en minúsculas.</summary>
public sealed class NormalizadorDeCorreos : ILookupNormalizer
{
    public string? NormalizeName(string? name) => name is null ? null : CorreoElectronico.Normalizar(name);

    public string? NormalizeEmail(string? email) => NormalizeName(email);
}
