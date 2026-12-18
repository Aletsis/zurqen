using Microsoft.EntityFrameworkCore;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Usuarios;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Empresas;
using Zurqen.Nucleo.Infraestructura.Usuarios;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Integracion;

/// <summary>
/// RF-NUC-03, RF-NUC-11 y RNF-SEG-02 (S1, PRs 7 y 10): lo que Configuración › Usuarios lee y guarda en PostgreSQL con
/// el rol de la app.
/// </summary>
public sealed class PersonasDeLaEmpresaTests
{
    private static async Task<Guid> DireccionDe(NucleoDbContext db) =>
        await db.Funciones.Where(f => f.Plantilla == Plantilla.Direccion).Select(f => f.Id).SingleAsync();

    [Fact]
    public async Task Lista_solo_las_personas_de_la_empresa_activa_por_paginas()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        var beto = await BaseDePruebas.CrearPersona(a);
        var deB = await BaseDePruebas.CrearPersona(b);
        await BaseDePruebas.AgregarMembresia(b, ana.Id);

        await using var db = BaseDePruebas.Contexto(a, ana.Id);
        var repositorio = new MembresiasRepositorioEf(db);
        var primera = await repositorio.ListarPersonasAsync(a, SolicitudDePagina.Crear(null, 1).Valor, default);
        var todas = await repositorio.ListarPersonasAsync(a, SolicitudDePagina.Crear(null, 10).Valor, default);
        var despues = await repositorio.ListarPersonasAsync(
            a,
            SolicitudDePagina.Crear(CursorDePagina.Codificar(todas[0].Usuario.Id), 10).Valor, default);

        var enOrden = new[] { ana.Id, beto.Id }.Order().ToList();
        Assert.Equal(2, primera.Count); // uno de más para saber si hay otra página
        Assert.Equal(enOrden, todas.Select(p => p.Usuario.Id));
        Assert.All(todas, p => Assert.Equal((a, p.Usuario.Id), (p.Membresia.EmpresaId, p.Membresia.UsuarioId)));
        Assert.DoesNotContain(deB.Id, todas.Select(p => p.Usuario.Id));
        Assert.Equal([enOrden[1]], despues.Select(p => p.Usuario.Id));
        Assert.Equal(EntityState.Detached, db.Entry(todas[0].Membresia).State);
    }

    [Fact]
    public async Task Cambiar_las_funciones_de_una_membresia_guardada_inserta_las_nuevas_y_borra_las_que_sobran()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var beto = await BaseDePruebas.CrearPersona(a, Plantilla.Ventas);
        List<Guid> nuevas;

        await using (var db = BaseDePruebas.Contexto(a))
        {
            nuevas = await BaseDePruebas.FuncionIds(db, Plantilla.Administracion, Plantilla.Direccion);
            var membresia = await new MembresiasRepositorioEf(db).ObtenerAsync(a, beto.Id, default);
            membresia!.CambiarFunciones(nuevas);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        }

        await using var lectura = BaseDePruebas.Contexto(a);
        var guardada = await lectura.Membresias.SingleAsync(m => m.UsuarioId == beto.Id);
        Assert.Equal(nuevas.Order(), guardada.FuncionIds);
    }

    private static NumeroDeEmpleado Numero(string texto) => NumeroDeEmpleado.Crear(texto, false).Valor!;

    private static async Task AsignarNumero(Guid empresaId, Guid usuarioId, string? numero, bool desactivar = false)
    {
        await using var db = BaseDePruebas.Contexto(empresaId);
        var membresia = await db.Membresias.SingleAsync(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId);
        membresia.CambiarNumeroDeEmpleado(numero is null ? null : Numero(numero));
        if (desactivar)
        {
            membresia.Desactivar();
        }

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task RF_NUC_11_el_numero_de_empleado_es_unico_en_la_empresa_aunque_la_persona_este_desactivada()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var beto = await BaseDePruebas.CrearPersona(a);
        var carla = await BaseDePruebas.CrearPersona(a);
        await AsignarNumero(a, beto.Id, "E-1", desactivar: true);

        await using var db = BaseDePruebas.Contexto(a);
        var membresia = await db.Membresias.SingleAsync(m => m.UsuarioId == carla.Id);
        membresia.CambiarNumeroDeEmpleado(Numero("E-1"));
        var guardado = await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default);

        Assert.IsType<ErrorDeConflicto>(guardado.Error);
    }

    [Fact]
    public async Task RF_NUC_11_varias_personas_pueden_no_tener_numero_y_otra_empresa_puede_repetirlo()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        await BaseDePruebas.CrearPersona(a);
        await BaseDePruebas.CrearPersona(a);
        var deA = await BaseDePruebas.CrearPersona(a);
        var deB = await BaseDePruebas.CrearPersona(b);

        await AsignarNumero(a, deA.Id, "E-1");
        await AsignarNumero(b, deB.Id, "E-1");

        await using var db = BaseDePruebas.Contexto(a);
        Assert.Equal(2, await db.Membresias.CountAsync(m => m.EmpresaId == a && m.NumeroDeEmpleado == null));
        Assert.Equal("E-1", (await db.Membresias.SingleAsync(m => m.UsuarioId == deA.Id)).NumeroDeEmpleado!.Valor);
    }

    [Fact]
    public async Task RF_NUC_11_sabe_si_otra_persona_de_la_empresa_tiene_el_numero_sin_ver_las_de_otra_empresa()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        var beto = await BaseDePruebas.CrearPersona(a);
        var deB = await BaseDePruebas.CrearPersona(b);
        await AsignarNumero(a, beto.Id, "E-1", desactivar: true);
        await AsignarNumero(b, deB.Id, "E-2");

        await using var db = BaseDePruebas.Contexto(a, ana.Id);
        var repositorio = new MembresiasRepositorioEf(db);

        Assert.True(await repositorio.ExisteNumeroDeEmpleadoAsync(a, Numero("E-1"), null, default));
        Assert.True(await repositorio.ExisteNumeroDeEmpleadoAsync(a, Numero("E-1"), ana.Id, default));
        Assert.False(await repositorio.ExisteNumeroDeEmpleadoAsync(a, Numero("E-1"), beto.Id, default));
        Assert.False(await repositorio.ExisteNumeroDeEmpleadoAsync(a, Numero("E-2"), null, default));
        Assert.False(await repositorio.ExisteNumeroDeEmpleadoAsync(b, Numero("E-2"), null, default));
    }

    [Fact]
    public async Task RF_NUC_11_guarda_el_ajuste_de_la_empresa_y_el_nombre_en_tres_partes()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);

        await using (var db = BaseDePruebas.Contexto(a, ana.Id))
        {
            var empresa = await new EmpresasRepositorioEf(db).ObtenerParaCambiarAsync(a, default);
            empresa!.ExigirNumeroDeEmpleado(true);
            var usuario = await db.Usuarios.SingleAsync(u => u.Id == ana.Id);
            usuario.CambiarNombre(NombreDePersona.Crear("Ana", "López", "Paz").Valor);
            Assert.True((await new UnidadDeTrabajoEf(db.Transaccion).GuardarCambiosAsync(default)).EsExito);
        }

        await using var lectura = BaseDePruebas.Contexto(a, ana.Id);
        Assert.True((await new EmpresasRepositorioEf(lectura).ObtenerAsync(a, default))!.NumeroDeEmpleadoObligatorio);
        var guardada = await lectura.Usuarios.SingleAsync(u => u.Id == ana.Id);
        Assert.Equal(("Ana", "López", (string?)"Paz"), (guardada.Nombre, guardada.ApellidoPaterno, guardada.ApellidoMaterno));
    }

    [Fact]
    public async Task Sabe_si_una_persona_de_la_empresa_tambien_pertenece_a_otra()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        var soloDeA = await BaseDePruebas.CrearPersona(a);
        var enAmbas = await BaseDePruebas.CrearPersona(a);
        await BaseDePruebas.AgregarMembresia(b, enAmbas.Id);
        var soloDeB = await BaseDePruebas.CrearPersona(b);
        await BaseDePruebas.AgregarMembresia(await BaseDePruebas.CrearEmpresa(), soloDeB.Id);

        await using var db = BaseDePruebas.Contexto(a, ana.Id);
        var repositorio = new MembresiasRepositorioEf(db);

        Assert.True(await repositorio.TieneOtrasEmpresasAsync(enAmbas.Id, default));
        Assert.False(await repositorio.TieneOtrasEmpresasAsync(soloDeA.Id, default));
        // De quien no es de la empresa activa no responde nada, aunque tenga varias empresas.
        Assert.False(await repositorio.TieneOtrasEmpresasAsync(soloDeB.Id, default));
    }

    [Fact]
    public async Task Sin_empresa_activa_la_funcion_no_responde_por_nadie()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var b = await BaseDePruebas.CrearEmpresa();
        var enAmbas = await BaseDePruebas.CrearPersona(a);
        await BaseDePruebas.AgregarMembresia(b, enAmbas.Id);

        await using var db = BaseDePruebas.Contexto(null, enAmbas.Id);

        Assert.False(await new MembresiasRepositorioEf(db).TieneOtrasEmpresasAsync(enAmbas.Id, default));
    }

    [Fact]
    public async Task Direccion_activa_excluye_membresias_desactivadas_y_otras_funciones()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        var carla = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion, Plantilla.Ventas);
        var desactivada = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        await BaseDePruebas.CrearPersona(a, Plantilla.Administracion);
        await using (var cambio = BaseDePruebas.Contexto(a))
        {
            (await cambio.Membresias.SingleAsync(m => m.UsuarioId == desactivada.Id)).Desactivar();
            await cambio.SaveChangesAsync();
        }

        await using var db = BaseDePruebas.Contexto(a, ana.Id);
        var activas = await new MembresiasRepositorioEf(db).BloquearDireccionAsync(await DireccionDe(db), default);

        Assert.Equal(new[] { ana.Id, carla.Id }.Order(), activas.Order());
        Assert.NotNull(db.Database.CurrentTransaction);
    }

    [Fact]
    public async Task El_bloqueo_hace_esperar_a_otro_cambio_hasta_guardar_y_este_lee_lo_guardado()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        var beto = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);

        await using var primero = BaseDePruebas.Contexto(a, ana.Id);
        await using var segundo = BaseDePruebas.Contexto(a, beto.Id);
        var direccion = await DireccionDe(primero);
        await new MembresiasRepositorioEf(primero).BloquearDireccionAsync(direccion, default);

        var espera = new MembresiasRepositorioEf(segundo).BloquearDireccionAsync(direccion, default);
        await Task.Delay(500);
        Assert.False(espera.IsCompleted);

        (await primero.Membresias.SingleAsync(m => m.UsuarioId == beto.Id)).Desactivar();
        Assert.True((await new UnidadDeTrabajoEf(primero.Transaccion).GuardarCambiosAsync(default)).EsExito);
        Assert.Null(primero.Database.CurrentTransaction);

        Assert.Equal([ana.Id], await espera.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Sin_guardar_el_bloqueo_se_revierte_al_liberar_el_contexto()
    {
        var a = await BaseDePruebas.CrearEmpresa();
        var ana = await BaseDePruebas.CrearPersona(a, Plantilla.Direccion);
        var beto = await BaseDePruebas.CrearPersona(a, Plantilla.Ventas);
        Guid direccion;

        await using (var abandonado = BaseDePruebas.Contexto(a, ana.Id))
        {
            direccion = await DireccionDe(abandonado);
            var repositorio = new MembresiasRepositorioEf(abandonado);
            await repositorio.BloquearDireccionAsync(direccion, default);
            // Una segunda llamada en el mismo contexto reutiliza la transacción.
            await repositorio.BloquearDireccionAsync(direccion, default);
            (await abandonado.Membresias.SingleAsync(m => m.UsuarioId == beto.Id)).Desactivar();
            await abandonado.SaveChangesAsync();
        }

        await using var db = BaseDePruebas.Contexto(a, ana.Id);
        var activas = await new MembresiasRepositorioEf(db)
            .BloquearDireccionAsync(direccion, default).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal([ana.Id], activas);
        Assert.True((await db.Membresias.SingleAsync(m => m.UsuarioId == beto.Id)).Activa);
    }
}
