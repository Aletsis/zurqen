using Microsoft.AspNetCore.Identity;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Empresas;
using Zurqen.Nucleo.Infraestructura.Funciones;
using Zurqen.Nucleo.Infraestructura.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

public sealed class UsuariosRepositorioEfTests
{
    [Fact]
    public async Task Buscar_para_iniciar_sesion_fija_a_la_persona_y_la_deja_leer_su_fila()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa);
        var usuarioActual = new UsuarioActual();
        await using var db = BaseDePruebas.Contexto(new EmpresaActual(), usuarioActual);
        var repositorio = new UsuariosRepositorioEf(db, usuarioActual);

        var encontrada = await repositorio.ObtenerParaInicioDeSesionAsync(persona.Correo, default);

        Assert.Equal(persona.Id, encontrada!.Id);
        Assert.Equal(persona.Id, usuarioActual.UsuarioId);
    }

    [Fact]
    public async Task Buscar_un_correo_que_no_existe_no_fija_a_nadie()
    {
        var usuarioActual = new UsuarioActual();
        await using var db = BaseDePruebas.Contexto(new EmpresaActual(), usuarioActual);
        var repositorio = new UsuariosRepositorioEf(db, usuarioActual);

        var correo = CorreoElectronico.Crear(BaseDePruebas.CorreoAleatorio()).Valor;

        Assert.Null(await repositorio.ObtenerParaInicioDeSesionAsync(correo, default));
        Assert.Null(usuarioActual.UsuarioId);
        Assert.False(await repositorio.ExisteCorreoAsync(correo, default));
    }

    [Fact]
    public async Task Existe_correo_ve_a_personas_de_otras_empresas_sin_fijarlas()
    {
        var persona = await BaseDePruebas.CrearPersona(await BaseDePruebas.CrearEmpresa());
        var usuarioActual = new UsuarioActual();
        await using var db = BaseDePruebas.Contexto(new EmpresaActual(), usuarioActual);

        Assert.True(await new UsuariosRepositorioEf(db, usuarioActual).ExisteCorreoAsync(persona.Correo, default));
        Assert.Null(usuarioActual.UsuarioId);
    }

    [Fact]
    public async Task Alta_de_empresa_persona_y_membresia_en_una_sola_operacion()
    {
        var empresaActual = new EmpresaActual();
        var usuarioActual = new UsuarioActual();
        var empresa = Nucleo.Dominio.Empresas.Empresa.Crear(
            RfcDePrueba.Moral(), "ALTA CONJUNTA", "601", "64000").Valor;
        var persona = Usuario.Crear(BaseDePruebas.CorreoAleatorio(), "Nueva", "Pruebas", null).Valor;
        var funciones = Funcion.DeSistema();
        var membresia = Membresia.Crear(persona.Id, [funciones[2].Id]).Valor;

        await using (var db = BaseDePruebas.Contexto(empresaActual, usuarioActual))
        {
            new ActivacionDeEmpresa(empresaActual).Activar(empresa.Id);
            new EmpresasRepositorioEf(db).Agregar(empresa);
            foreach (var funcion in funciones)
            {
                new FuncionesRepositorioEf(db).Agregar(funcion);
            }

            new UsuariosRepositorioEf(db, usuarioActual).Agregar(persona);
            new MembresiasRepositorioEf(db).Agregar(membresia);
            await db.SaveChangesAsync();
        }

        await using var leer = BaseDePruebas.Contexto(empresa.Id);
        Assert.Equal(empresa.Id, (await new EmpresasRepositorioEf(leer).ObtenerAsync(empresa.Id, default))!.Id);
        Assert.Equal(persona.Id, (await new UsuariosRepositorioEf(leer, new UsuarioActual())
            .ObtenerAsync(persona.Id, default))!.Id);
        var leida = (await new MembresiasRepositorioEf(leer).ObtenerAsync(empresa.Id, persona.Id, default))!;
        Assert.Equal(empresa.Id, leida.EmpresaId);
        Assert.Equal([funciones[2].Id], leida.FuncionIds);
        Assert.Equal(
            ["Ventas", "Administración", "Dirección"],
            (await new FuncionesRepositorioEf(leer).ListarAsync(default)).Select(f => f.Nombre));
    }

    [Fact]
    public async Task Las_membresias_activas_de_la_persona_salen_en_orden_de_alta()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var c = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(a);
        await BaseDePruebas.AgregarMembresia(b, persona.Id);
        var inactiva = await BaseDePruebas.AgregarMembresia(c, persona.Id);
        await using (var dbC = BaseDePruebas.Contexto(c))
        {
            dbC.Attach(inactiva);
            inactiva.Desactivar();
            await dbC.SaveChangesAsync();
        }

        await using var db = BaseDePruebas.Contexto(null, persona.Id);
        var activas = await new MembresiasRepositorioEf(db).ListarActivasAsync(persona.Id, default);

        Assert.Equal([a, b], activas.Select(m => m.EmpresaId));
    }
}

/// <summary>El almacén de Identity sobre la función de búsqueda y EF con RLS.</summary>
public sealed class AlmacenDeUsuariosTests
{
    private static (AlmacenDeUsuarios Almacen, UsuarioActual UsuarioActual) Almacen()
    {
        var usuarioActual = new UsuarioActual();
        var db = BaseDePruebas.Contexto(new EmpresaActual(), usuarioActual);
        return (new AlmacenDeUsuarios(db, new UsuariosRepositorioEf(db, usuarioActual)), usuarioActual);
    }

    [Fact]
    public async Task Busca_por_correo_lee_y_guarda_el_estado_de_las_credenciales()
    {
        var persona = await BaseDePruebas.CrearPersona(await BaseDePruebas.CrearEmpresa());
        var (almacen, usuarioActual) = Almacen();
        var hasta = DateTimeOffset.UtcNow.AddMinutes(15);

        var encontrada = (await almacen.FindByNameAsync(persona.Correo.Valor, default))!;
        Assert.Equal(1, await almacen.IncrementAccessFailedCountAsync(encontrada, default));
        await almacen.SetLockoutEndDateAsync(encontrada, hasta, default);
        await almacen.SetSecurityStampAsync(encontrada, "sello-nuevo", default);
        await almacen.SetPasswordHashAsync(encontrada, "hash-nuevo", default);
        await almacen.SetNormalizedUserNameAsync(encontrada, "IGNORADO", default);
        Assert.Equal(IdentityResult.Success, await almacen.UpdateAsync(encontrada, default));

        var (otro, _) = Almacen();
        var leida = (await otro.FindByNameAsync(persona.Correo.Valor, default))!;
        Assert.Equal(persona.Id, usuarioActual.UsuarioId);
        Assert.Equal(persona.Id.ToString(), await otro.GetUserIdAsync(leida, default));
        Assert.Equal(persona.Correo.Valor, await otro.GetUserNameAsync(leida, default));
        Assert.Equal(persona.Correo.Valor, await otro.GetNormalizedUserNameAsync(leida, default));
        Assert.Equal(1, await otro.GetAccessFailedCountAsync(leida, default));
        Assert.Equal(hasta.ToUnixTimeMilliseconds(), (await otro.GetLockoutEndDateAsync(leida, default))!.Value.ToUnixTimeMilliseconds());
        Assert.Equal("sello-nuevo", await otro.GetSecurityStampAsync(leida, default));
        Assert.Equal("hash-nuevo", await otro.GetPasswordHashAsync(leida, default));
        Assert.True(await otro.HasPasswordAsync(leida, default));
        Assert.True(await otro.GetLockoutEnabledAsync(leida, default));

        await otro.ResetAccessFailedCountAsync(leida, default);
        await otro.SetLockoutEnabledAsync(leida, false, default);
        Assert.Equal(0, await otro.GetAccessFailedCountAsync(leida, default));
        Assert.True(await otro.GetLockoutEnabledAsync(leida, default));
    }

    [Theory]
    [InlineData("no-es-correo")]
    [InlineData("nadie-1@prueba.mx")]
    public async Task Un_correo_invalido_o_desconocido_no_encuentra_a_nadie(string correo)
    {
        var (almacen, usuarioActual) = Almacen();

        Assert.Null(await almacen.FindByNameAsync(correo, default));
        Assert.Null(usuarioActual.UsuarioId);
    }

    [Fact]
    public async Task Busca_por_id_solo_a_quien_RLS_deja_ver()
    {
        var persona = await BaseDePruebas.CrearPersona(await BaseDePruebas.CrearEmpresa());
        var (almacen, _) = Almacen();

        Assert.Null(await almacen.FindByIdAsync(persona.Id.ToString(), default));
        Assert.Null(await almacen.FindByIdAsync("no-es-id", default));

        var usuarioActual = new UsuarioActual();
        usuarioActual.Establecer(persona.Id);
        var db = BaseDePruebas.Contexto(new EmpresaActual(), usuarioActual);
        var conSesion = new AlmacenDeUsuarios(db, new UsuariosRepositorioEf(db, usuarioActual));
        Assert.Equal(persona.Id, (await conSesion.FindByIdAsync(persona.Id.ToString(), default))!.Id);
    }

    [Fact]
    public async Task Una_persona_sin_contrasena_no_tiene_contrasena()
    {
        var (almacen, _) = Almacen();
        var nueva = new UsuarioDeIdentidad(Usuario.Crear("nueva@empresa.mx", "Nueva", "Pruebas", null).Valor);

        Assert.False(await almacen.HasPasswordAsync(nueva, default));
        Assert.Null(await almacen.GetPasswordHashAsync(nueva, default));
    }

    [Fact]
    public async Task Altas_bajas_y_cambio_de_correo_van_por_los_casos_de_uso()
    {
        var (almacen, _) = Almacen();
        var usuario = new UsuarioDeIdentidad(Usuario.Crear("nueva@empresa.mx", "Nueva", "Pruebas", null).Valor);

        var alta = await Assert.ThrowsAsync<NotSupportedException>(() => almacen.CreateAsync(usuario, default));
        var baja = await Assert.ThrowsAsync<NotSupportedException>(() => almacen.DeleteAsync(usuario, default));
        var correo = await Assert.ThrowsAsync<NotSupportedException>(
            () => almacen.SetUserNameAsync(usuario, "otra@empresa.mx", default));

        Assert.Equal("Las personas se dan de alta y se borran con los casos de uso del Núcleo.", alta.Message);
        Assert.Equal(alta.Message, baja.Message);
        Assert.Equal("El correo se cambia con los casos de uso del Núcleo.", correo.Message);
        almacen.Dispose();
    }
}

public sealed class AutenticacionTests
{
    [Theory]
    [InlineData(" Ana@Empresa.MX ", "ana@empresa.mx")]
    [InlineData(null, null)]
    public void Identity_normaliza_el_correo_igual_que_el_dominio(string? correo, string? esperado)
    {
        var normalizador = new NormalizadorDeCorreos();

        Assert.Equal(esperado, normalizador.NormalizeName(correo));
        Assert.Equal(esperado, normalizador.NormalizeEmail(correo));
    }

    [Fact]
    public void La_contrasena_temporal_tiene_cuatro_grupos_de_caracteres_que_no_se_confunden()
    {
        var generador = new GeneradorDeContrasenas();

        var contrasena = generador.Generar();

        Assert.Matches("^[a-km-np-z2-9]{4}(-[a-km-np-z2-9]{4}){3}$", contrasena);
        Assert.DoesNotContain('l', GeneradorDeContrasenas.Alfabeto);
        Assert.DoesNotContain('o', GeneradorDeContrasenas.Alfabeto);
        Assert.DoesNotContain('i', GeneradorDeContrasenas.Alfabeto);
        Assert.DoesNotContain('0', GeneradorDeContrasenas.Alfabeto);
        Assert.DoesNotContain('1', GeneradorDeContrasenas.Alfabeto);
        Assert.NotEqual(contrasena, generador.Generar());
    }

    [Fact]
    public void Cifra_y_verifica_con_el_algoritmo_de_Identity()
    {
        var contrasenas = new ContrasenasDeIdentity(new PasswordHasher<UsuarioDeIdentidad>());
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;

        Assert.False(contrasenas.Verificar(usuario, "una frase de prueba"));
        usuario.CambiarContrasena(contrasenas.Cifrar(usuario, "una frase de prueba"));

        Assert.DoesNotContain("una frase de prueba", usuario.HashDeContrasena);
        Assert.True(contrasenas.Verificar(usuario, "una frase de prueba"));
        Assert.False(contrasenas.Verificar(usuario, "otra frase de prueba"));
    }
}
