using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-01 y RF-NUC-11: la persona, su nombre y el estado de sus credenciales.</summary>
public sealed class UsuarioTests
{
    [Theory]
    [InlineData("  Ana@Empresa.MX ", "ana@empresa.mx")]
    [InlineData("a@b.co", "a@b.co")]
    public void El_correo_se_guarda_sin_espacios_y_en_minusculas(string texto, string esperado)
    {
        Assert.Equal(esperado, CorreoElectronico.Crear(texto).Valor.Valor);
        Assert.Equal(esperado, CorreoElectronico.Crear(texto).Valor.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ana")]
    [InlineData("ana@empresa")]
    [InlineData("@empresa.mx")]
    [InlineData("ana@@empresa.mx")]
    [InlineData("ana lopez@empresa.mx")]
    public void Un_correo_sin_forma_de_correo_se_rechaza(string? texto)
    {
        var error = Assert.IsType<ErrorDeValidacion>(CorreoElectronico.Crear(texto).Error);

        Assert.Equal(["Escribe un correo válido, por ejemplo ana@empresa.mx."], error.Errores["correo"]);
    }

    [Fact]
    public void El_correo_admite_hasta_254_caracteres()
    {
        var dominio = "@empresa.mx";
        var justo = new string('a', CorreoElectronico.LongitudMaxima - dominio.Length) + dominio;

        Assert.True(CorreoElectronico.Crear(justo).EsExito);
        Assert.False(CorreoElectronico.Crear("a" + justo).EsExito);
        Assert.Equal(254, CorreoElectronico.LongitudMaxima);
    }

    [Fact]
    public void Normalizar_sin_texto_es_vacio()
    {
        Assert.Equal(string.Empty, CorreoElectronico.Normalizar(null));
    }

    [Fact]
    public void Una_persona_nueva_esta_activa_sin_contrasena_ni_bloqueo()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "  Ana   María  ", " López ", " Paz ").Valor;

        Assert.Equal("ana@empresa.mx", usuario.Correo.Valor);
        Assert.Equal(("Ana María", "López", (string?)"Paz"), (usuario.Nombre, usuario.ApellidoPaterno, usuario.ApellidoMaterno));
        Assert.Equal("Ana María López Paz", usuario.NombreCompleto);
        Assert.True(usuario.Activo);
        Assert.Null(usuario.HashDeContrasena);
        Assert.False(usuario.DebeCambiarContrasena);
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Null(usuario.BloqueadoHasta);
        Assert.Equal(32, usuario.SelloDeSeguridad.Length);
        Assert.NotEqual(usuario.SelloDeSeguridad, Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor.SelloDeSeguridad);
    }

    [Fact]
    public void Un_correo_invalido_impide_crear_a_la_persona()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Usuario.Crear("no-es-correo", "Ana", "Pruebas", null).Error);

        Assert.Equal(["correo"], error.Errores.Keys);
    }

    [Fact]
    public void Los_errores_del_correo_y_del_nombre_salen_juntos()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Usuario.Crear("no-es-correo", "Ana", " ", null).Error);

        Assert.Equal(["correo", "apellidoPaterno"], error.Errores.Keys);
    }

    [Fact]
    public void Cambiar_el_nombre_regresa_si_algo_cambio()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "López", null).Valor;
        var sello = usuario.SelloDeSeguridad;

        Assert.False(usuario.CambiarNombre(NombreDePersona.Crear(" Ana ", "López", "").Valor));
        Assert.True(usuario.CambiarNombre(NombreDePersona.Crear("Ana", "López", "Paz").Valor));
        Assert.Equal("Ana López Paz", usuario.NombreCompleto);
        Assert.True(usuario.CambiarNombre(NombreDePersona.Crear("Ana", "Pérez", "Paz").Valor));
        Assert.True(usuario.CambiarNombre(NombreDePersona.Crear("Ana María", "Pérez", "Paz").Valor));
        Assert.True(usuario.CambiarNombre(NombreDePersona.Crear("Ana María", "Pérez", null).Valor));
        Assert.Equal(("Ana María", "Pérez", (string?)null), (usuario.Nombre, usuario.ApellidoPaterno, usuario.ApellidoMaterno));
        Assert.Equal(sello, usuario.SelloDeSeguridad);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void El_nombre_es_obligatorio(string? nombre)
    {
        var error = Assert.IsType<ErrorDeValidacion>(Usuario.Crear("ana@empresa.mx", nombre, "Pruebas", null).Error);

        Assert.Equal(["El nombre es obligatorio y admite hasta 200 caracteres."], error.Errores["nombre"]);
    }

    [Fact]
    public void El_nombre_admite_hasta_200_caracteres()
    {
        Assert.True(Usuario.Crear("ana@empresa.mx", new string('a', 200), "Pruebas", null).EsExito);
        Assert.False(Usuario.Crear("ana@empresa.mx", new string('a', 201), "Pruebas", null).EsExito);
    }

    [Fact]
    public void Una_contrasena_temporal_obliga_a_cambiarla_desbloquea_y_cierra_las_sesiones()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;
        usuario.RegistrarIntentoFallido();
        usuario.BloquearHasta(DateTimeOffset.UtcNow.AddMinutes(15));
        var sello = usuario.SelloDeSeguridad;

        usuario.AsignarContrasenaTemporal("hash-temporal");

        Assert.Equal("hash-temporal", usuario.HashDeContrasena);
        Assert.True(usuario.DebeCambiarContrasena);
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Null(usuario.BloqueadoHasta);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
    }

    [Fact]
    public void Cambiar_la_contrasena_la_vuelve_definitiva_y_cierra_las_otras_sesiones()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;
        usuario.AsignarContrasenaTemporal("hash-temporal");
        var sello = usuario.SelloDeSeguridad;

        usuario.CambiarContrasena("hash-propio");

        Assert.Equal("hash-propio", usuario.HashDeContrasena);
        Assert.False(usuario.DebeCambiarContrasena);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
    }

    [Fact]
    public void Actualizar_el_cifrado_no_cambia_nada_mas()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;
        usuario.AsignarContrasenaTemporal("hash-viejo");
        var sello = usuario.SelloDeSeguridad;

        usuario.ActualizarCifrado("hash-nuevo");

        Assert.Equal("hash-nuevo", usuario.HashDeContrasena);
        Assert.True(usuario.DebeCambiarContrasena);
        Assert.Equal(sello, usuario.SelloDeSeguridad);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Un_cifrado_vacio_es_un_error_de_programacion(string? hash)
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;

        Assert.ThrowsAny<ArgumentException>(() => usuario.AsignarContrasenaTemporal(hash!));
        Assert.ThrowsAny<ArgumentException>(() => usuario.CambiarContrasena(hash!));
        Assert.ThrowsAny<ArgumentException>(() => usuario.ActualizarCifrado(hash!));
        Assert.ThrowsAny<ArgumentException>(() => usuario.EstablecerSello(hash!));
        Assert.Null(usuario.HashDeContrasena);
    }

    [Fact]
    public void El_sello_se_puede_fijar_o_renovar()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;

        usuario.EstablecerSello("sello-fijo");
        Assert.Equal("sello-fijo", usuario.SelloDeSeguridad);

        usuario.RenovarSello();
        Assert.NotEqual("sello-fijo", usuario.SelloDeSeguridad);
    }

    [Fact]
    public void Los_intentos_fallidos_se_cuentan_y_se_reinician()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;

        Assert.Equal(1, usuario.RegistrarIntentoFallido());
        Assert.Equal(2, usuario.RegistrarIntentoFallido());
        Assert.Equal(2, usuario.IntentosFallidos);

        usuario.ReiniciarIntentosFallidos();
        Assert.Equal(0, usuario.IntentosFallidos);
    }

    [Fact]
    public void El_bloqueo_se_fija_y_se_quita()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;
        var hasta = DateTimeOffset.UtcNow.AddMinutes(15);

        usuario.BloquearHasta(hasta);
        Assert.Equal(hasta, usuario.BloqueadoHasta);

        usuario.BloquearHasta(null);
        Assert.Null(usuario.BloqueadoHasta);
    }

    [Fact]
    public void Desactivar_cierra_las_sesiones()
    {
        var usuario = Usuario.Crear("ana@empresa.mx", "Ana", "Pruebas", null).Valor;
        var sello = usuario.SelloDeSeguridad;

        usuario.Desactivar();

        Assert.False(usuario.Activo);
        Assert.NotEqual(sello, usuario.SelloDeSeguridad);
    }
}
