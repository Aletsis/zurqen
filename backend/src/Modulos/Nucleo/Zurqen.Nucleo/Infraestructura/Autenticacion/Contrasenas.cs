using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>Cifra con el algoritmo de Identity (PBKDF2), el mismo con el que se verifica al iniciar sesión.</summary>
public sealed class ContrasenasDeIdentity(IPasswordHasher<UsuarioDeIdentidad> cifrador) : IContrasenas
{
    public string Cifrar(Usuario usuario, string contrasena) =>
        cifrador.HashPassword(new UsuarioDeIdentidad(usuario), contrasena);

    public bool Verificar(Usuario usuario, string contrasena) =>
        usuario.HashDeContrasena is { } hash
        && cifrador.VerifyHashedPassword(new UsuarioDeIdentidad(usuario), hash, contrasena)
            != PasswordVerificationResult.Failed;
}

/// <summary>
/// Contraseña temporal de 16 caracteres al azar en cuatro grupos (<c>k7mp-x2qd-…</c>), sin caracteres que se
/// confundan al dictarla (0/o, 1/l/i).
/// </summary>
public sealed class GeneradorDeContrasenas : IGeneradorDeContrasenas
{
    public const string Alfabeto = "abcdefghjkmnpqrstuvwxyz23456789";

    public string Generar() => string.Join('-', RandomNumberGenerator.GetString(Alfabeto, 16).Chunk(4)
        .Select(grupo => new string(grupo)));
}
