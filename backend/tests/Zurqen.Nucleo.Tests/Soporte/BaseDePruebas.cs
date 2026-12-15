using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Datos;

namespace Zurqen.Nucleo.Tests.Soporte;

/// <summary>
/// Acceso a la base zurqen_test con el rol de la app (sin BYPASSRLS): así una fuga entre empresas
/// haría fallar las pruebas en lugar de quedar oculta.
/// </summary>
internal static class BaseDePruebas
{
    public const string Contrasena = "una frase de prueba larga";

    public static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("ZURQEN_TEST_CS")
        ?? "Host=localhost;Database=zurqen_test;Username=zurqen_app;Password=zurqen_app_dev";

    public static NucleoDbContext Contexto(Guid? empresaId, Guid? usuarioId = null) =>
        Contexto(Empresa(empresaId), Usuario(usuarioId));

    public static NucleoDbContext Contexto(EmpresaActual empresa, UsuarioActual usuario)
    {
        var builder = new DbContextOptionsBuilder<NucleoDbContext>();
        builder.UsarZurqen(ConnectionString, empresa, NucleoDbContext.Esquema, usuario);
        return new NucleoDbContext(builder.Options);
    }

    public static EmpresaActual Empresa(Guid? empresaId)
    {
        var empresa = new EmpresaActual();
        if (empresaId is { } id)
        {
            empresa.Establecer(id);
        }

        return empresa;
    }

    public static UsuarioActual Usuario(Guid? usuarioId)
    {
        var usuario = new UsuarioActual();
        if (usuarioId is { } id)
        {
            usuario.Establecer(id);
        }

        return usuario;
    }

    /// <summary>Da de alta una empresa nueva dentro de su propio contexto (RLS exige que sea la activa).</summary>
    public static async Task<Guid> CrearEmpresa()
    {
        var empresa = Nucleo.Dominio.Empresas.Empresa.Crear(RfcAleatorio(), "EMPRESA DE PRUEBA", "626", "06600").Valor;
        await using var db = Contexto(empresa.Id);
        db.Empresas.Add(empresa);
        await db.SaveChangesAsync();
        return empresa.Id;
    }

    /// <summary>Da de alta a una persona con membresía en la empresa y con <see cref="Contrasena"/>.</summary>
    public static async Task<Usuario> CrearPersona(Guid empresaId, params Funcion[] funciones)
    {
        var usuario = Nucleo.Dominio.Usuarios.Usuario.Crear(CorreoAleatorio(), "Persona de prueba").Valor;
        usuario.CambiarContrasena(new ContrasenasDeIdentity(new PasswordHasher<UsuarioDeIdentidad>())
            .Cifrar(usuario, Contrasena));
        var membresia = Membresia.Crear(usuario.Id, funciones.Length > 0 ? funciones : [Funcion.Ventas]).Valor;

        await using var db = Contexto(empresaId);
        db.Usuarios.Add(usuario);
        db.Membresias.Add(membresia);
        await db.SaveChangesAsync();
        return usuario;
    }

    /// <summary>Agrega una membresía de una persona existente en otra empresa.</summary>
    public static async Task<Membresia> AgregarMembresia(Guid empresaId, Guid usuarioId, params Funcion[] funciones)
    {
        var membresia = Membresia.Crear(usuarioId, funciones.Length > 0 ? funciones : [Funcion.Ventas]).Valor;
        await using var db = Contexto(empresaId);
        db.Membresias.Add(membresia);
        await db.SaveChangesAsync();
        return membresia;
    }

    public static string CorreoAleatorio() => $"persona-{Guid.NewGuid():N}@prueba.mx";

    private static string RfcAleatorio() => "TST" + Guid.NewGuid().ToString("N")[..9].ToUpperInvariant();
}
