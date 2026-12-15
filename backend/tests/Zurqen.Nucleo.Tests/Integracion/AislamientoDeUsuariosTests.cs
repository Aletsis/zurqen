using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RNF-SEG-02 y S1 D4: usuarios es global con RLS propio y membresias lleva la política de empresa. Una persona de la
/// empresa A no ve ni cambia a las personas de la empresa B. Contra PostgreSQL real con el rol de la app.
/// </summary>
public sealed class AislamientoDeUsuariosTests
{
    private static async Task<(Guid Empresa, Usuario Persona)> EmpresaConPersona()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        return (empresa, await BaseDePruebas.CrearPersona(empresa));
    }

    [Fact]
    public async Task En_una_empresa_solo_se_ven_sus_personas_y_sus_membresias()
    {
        var a = await EmpresaConPersona();
        var otraDeA = await BaseDePruebas.CrearPersona(a.Empresa);
        var b = await EmpresaConPersona();

        await using var db = BaseDePruebas.Contexto(a.Empresa);
        var personas = await db.Usuarios.Select(u => u.Id).ToListAsync();
        var membresias = await db.Membresias.Select(m => m.EmpresaId).Distinct().ToListAsync();

        Assert.Equal([a.Persona.Id, otraDeA.Id], personas.Order());
        Assert.DoesNotContain(b.Persona.Id, personas);
        Assert.Equal([a.Empresa], membresias);
    }

    [Fact]
    public async Task Sin_empresa_ni_usuario_no_se_ve_a_nadie()
    {
        await EmpresaConPersona();

        await using var db = BaseDePruebas.Contexto(null);

        Assert.Equal(0, await db.Usuarios.CountAsync());
        Assert.Equal(0, await db.Membresias.CountAsync());
    }

    [Fact]
    public async Task Sin_empresa_la_persona_ve_su_fila_y_todas_sus_membresias()
    {
        var a = await EmpresaConPersona();
        var b = await EmpresaConPersona();
        await BaseDePruebas.AgregarMembresia(b.Empresa, a.Persona.Id, Funcion.Administracion);

        await using var db = BaseDePruebas.Contexto(null, a.Persona.Id);
        var personas = await db.Usuarios.Select(u => u.Id).ToListAsync();
        var empresas = await db.Membresias.Select(m => m.EmpresaId).ToListAsync();

        Assert.Equal([a.Persona.Id], personas);
        Assert.Equal([a.Empresa, b.Empresa], empresas.Order());
    }

    [Fact]
    public async Task Con_empresa_y_usuario_no_se_ven_las_membresias_de_otros_en_otras_empresas()
    {
        var a = await EmpresaConPersona();
        var b = await EmpresaConPersona();

        await using var db = BaseDePruebas.Contexto(a.Empresa, a.Persona.Id);

        Assert.False(await db.Membresias.AnyAsync(m => m.EmpresaId == b.Empresa));
        Assert.False(await db.Usuarios.AnyAsync(u => u.Id == b.Persona.Id));
    }

    [Fact]
    public async Task No_se_puede_dar_membresia_en_otra_empresa()
    {
        var a = await EmpresaConPersona();
        var b = await EmpresaConPersona();
        var ajena = Membresia.Crear(a.Persona.Id, [Funcion.Direccion]).Valor;
        ajena.AsignarEmpresa(b.Empresa);

        // Ni desde la empresa A ni desde la propia persona: el WITH CHECK exige la empresa activa.
        await using var db = BaseDePruebas.Contexto(a.Empresa, a.Persona.Id);
        db.Membresias.Add(ajena);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task No_se_puede_cambiar_ni_borrar_a_personas_o_membresias_de_otra_empresa()
    {
        var a = await EmpresaConPersona();
        var b = await EmpresaConPersona();

        await using (var db = BaseDePruebas.Contexto(a.Empresa, a.Persona.Id))
        {
            Assert.Equal(0, await db.Usuarios.Where(u => u.Id == b.Persona.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Nombre, "Cambiado")));
            Assert.Equal(0, await db.Membresias.Where(m => m.EmpresaId == b.Empresa)
                .ExecuteUpdateAsync(m => m.SetProperty(x => x.Activa, false)));
            Assert.Equal(0, await db.Membresias.Where(m => m.EmpresaId == b.Empresa).ExecuteDeleteAsync());
        }

        await using var dbB = BaseDePruebas.Contexto(b.Empresa);
        Assert.Equal("Persona de prueba", (await dbB.Usuarios.SingleAsync(u => u.Id == b.Persona.Id)).Nombre);
        Assert.True((await dbB.Membresias.SingleAsync()).Activa);
    }

    [Fact]
    public async Task La_persona_puede_actualizar_su_propia_fila_sin_empresa()
    {
        var a = await EmpresaConPersona();

        await using (var db = BaseDePruebas.Contexto(null, a.Persona.Id))
        {
            var propia = await db.Usuarios.SingleAsync();
            propia.RegistrarIntentoFallido();
            await db.SaveChangesAsync();
        }

        await using var dbA = BaseDePruebas.Contexto(a.Empresa);
        Assert.Equal(1, (await dbA.Usuarios.SingleAsync(u => u.Id == a.Persona.Id)).IntentosFallidos);
    }

    [Fact]
    public async Task Sin_empresa_no_se_puede_dar_de_alta_a_una_persona()
    {
        await using var db = BaseDePruebas.Contexto(null);
        db.Usuarios.Add(Usuario.Crear(BaseDePruebas.CorreoAleatorio(), "Sin empresa").Valor);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task La_app_no_puede_borrar_personas()
    {
        var a = await EmpresaConPersona();

        await using var db = BaseDePruebas.Contexto(a.Empresa, a.Persona.Id);

        var ex = await Assert.ThrowsAsync<PostgresException>(
            () => db.Usuarios.Where(u => u.Id == a.Persona.Id).ExecuteDeleteAsync());
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
    }

    [Fact]
    public async Task El_correo_es_unico_entre_todas_las_empresas()
    {
        var a = await EmpresaConPersona();
        var b = await BaseDePruebas.CrearEmpresa();

        await using var db = BaseDePruebas.Contexto(b);
        db.Usuarios.Add(Usuario.Crear(a.Persona.Correo.Valor, "Duplicada").Valor);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task Las_funciones_se_guardan_como_texto()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa, Funcion.Direccion, Funcion.Administracion);

        await using var db = BaseDePruebas.Contexto(empresa);
        var membresia = await db.Membresias.SingleAsync(m => m.UsuarioId == persona.Id);
        var texto = await db.Database
            .SqlQuery<string>($"SELECT array_to_string(funciones, ',') AS \"Value\" FROM nucleo.membresias WHERE usuario_id = {persona.Id}")
            .SingleAsync();

        Assert.Equal([Funcion.Administracion, Funcion.Direccion], membresia.Funciones);
        Assert.Equal("Administracion,Direccion", texto);
    }
}

/// <summary>
/// S1 D4: la búsqueda por correo antes de iniciar sesión pasa solo por la función SECURITY DEFINER, que regresa una
/// fila con el id (o ninguna) y tiene search_path fijo.
/// </summary>
public sealed class BusquedaParaInicioDeSesionTests
{
    private static async Task<List<Guid>> Buscar(string correo)
    {
        await using var db = BaseDePruebas.Contexto(null);
        return await db.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM nucleo.buscar_usuario_para_inicio_de_sesion({correo})")
            .ToListAsync();
    }

    [Fact]
    public async Task Sin_empresa_ni_usuario_regresa_solo_el_id_de_la_persona()
    {
        var empresa = await BaseDePruebas.CrearEmpresa();
        var persona = await BaseDePruebas.CrearPersona(empresa);
        await BaseDePruebas.CrearPersona(empresa);

        Assert.Equal([persona.Id], await Buscar(persona.Correo.Valor));
        Assert.Equal([persona.Id], await Buscar($"  {persona.Correo.Valor.ToUpperInvariant()} "));
    }

    [Fact]
    public async Task Con_un_correo_que_no_existe_no_regresa_nada()
    {
        Assert.Empty(await Buscar(BaseDePruebas.CorreoAleatorio()));
    }

    [Fact]
    public async Task Es_SECURITY_DEFINER_con_search_path_fijo_y_solo_la_ejecuta_la_app()
    {
        await using var db = BaseDePruebas.Contexto(null);
        var definicion = await db.Database.SqlQuery<string>($"""
            SELECT p.prosecdef::text || '|' || array_to_string(p.proconfig, ',') || '|'
                   || has_function_privilege('zurqen_app', p.oid, 'EXECUTE')::text || '|'
                   || coalesce(array_to_string(p.proacl, ','), '') AS "Value"
            FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE n.nspname = 'nucleo' AND p.proname = 'buscar_usuario_para_inicio_de_sesion'
            """).SingleAsync();

        var partes = definicion.Split('|');
        Assert.Equal("true", partes[0]);
        Assert.Equal("search_path=pg_catalog, pg_temp", partes[1]);
        Assert.Equal("true", partes[2]);
        // Sin privilegio para PUBLIC: en el ACL no hay una entrada que empiece con "=".
        Assert.DoesNotContain(partes[3].Split(','), entrada => entrada.StartsWith('='));
    }
}
