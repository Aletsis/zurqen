using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Tests.Dominio;

public sealed class MembresiaTests
{
    private static readonly Guid Ventas = Guid.CreateVersion7();
    private static readonly Guid Direccion = Guid.CreateVersion7();

    [Fact]
    public void Las_funciones_quedan_sin_repetir_y_ordenadas()
    {
        var usuarioId = Guid.CreateVersion7();

        var membresia = Membresia.Crear(usuarioId, [Direccion, Ventas, Direccion]).Valor;

        Assert.Equal(usuarioId, membresia.UsuarioId);
        Assert.Equal(new[] { Ventas, Direccion }.Order(), membresia.FuncionIds);
        Assert.All(membresia.Funciones, f => Assert.Equal(membresia.Id, f.MembresiaId));
        Assert.Equal(2, membresia.Funciones.Count);
        Assert.True(membresia.Activa);
        Assert.True(membresia.Tiene(Direccion));
        Assert.False(membresia.Tiene(Guid.CreateVersion7()));
    }

    [Fact]
    public void Se_necesita_al_menos_una_funcion()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Membresia.Crear(Guid.CreateVersion7(), []).Error);

        Assert.Equal(["Elige al menos una función."], error.Errores["funciones"]);
    }

    [Fact]
    public void Una_funcion_sin_id_se_rechaza()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            Membresia.Crear(Guid.CreateVersion7(), [Ventas, Guid.Empty]).Error);

        Assert.Equal(["Una de las funciones no existe."], error.Errores["funciones"]);
    }

    [Fact]
    public void Sin_usuario_es_un_error_de_programacion()
    {
        Assert.Throws<ArgumentException>(() => Membresia.Crear(Guid.Empty, [Ventas]));
    }

    [Fact]
    public void Cambiar_funciones_deja_exactamente_las_pedidas_y_conserva_las_que_siguen()
    {
        var administracion = Guid.CreateVersion7();
        var membresia = Membresia.Crear(Guid.CreateVersion7(), [Ventas, Direccion]).Valor;
        var ventasOriginal = membresia.Funciones.Single(f => f.FuncionId == Ventas);

        var resultado = membresia.CambiarFunciones([Ventas, administracion, administracion]);

        Assert.True(resultado.EsExito);
        Assert.Equal(new[] { Ventas, administracion }.Order(), membresia.FuncionIds);
        Assert.Equal(2, membresia.Funciones.Count);
        Assert.Same(ventasOriginal, membresia.Funciones.Single(f => f.FuncionId == Ventas));
        Assert.All(membresia.Funciones, f => Assert.Equal(membresia.Id, f.MembresiaId));
    }

    [Theory]
    [InlineData(false, "Elige al menos una función.")]
    [InlineData(true, "Una de las funciones no existe.")]
    public void Cambiar_a_funciones_invalidas_no_cambia_nada(bool conVacia, string mensaje)
    {
        var membresia = Membresia.Crear(Guid.CreateVersion7(), [Ventas]).Valor;

        var error = Assert.IsType<ErrorDeValidacion>(
            membresia.CambiarFunciones(conVacia ? [Direccion, Guid.Empty] : []).Error);

        Assert.Equal([mensaje], error.Errores["funciones"]);
        Assert.Equal([Ventas], membresia.FuncionIds);
    }

    [Fact]
    public void Una_membresia_se_puede_desactivar()
    {
        var membresia = Membresia.Crear(Guid.CreateVersion7(), [Ventas]).Valor;

        membresia.Desactivar();

        Assert.False(membresia.Activa);
    }
}

/// <summary>Contraseñas de al menos 12 caracteres, sin reglas de composición (S1, PR 3).</summary>
public sealed class ReglasDeContrasenaTests
{
    [Theory]
    [InlineData("doce caracte")]
    [InlineData("aaaaaaaaaaaa")]
    [InlineData("una frase larga y fácil de recordar")]
    public void Doce_caracteres_bastan_sin_simbolos_ni_mayusculas(string contrasena)
    {
        Assert.True(ReglasDeContrasena.Validar(contrasena, "contrasena").EsExito);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("once caract")]
    public void Menos_de_doce_caracteres_se_rechaza_en_el_campo_indicado(string? contrasena)
    {
        var error = Assert.IsType<ErrorDeValidacion>(ReglasDeContrasena.Validar(contrasena, "nueva").Error);

        Assert.Equal(["La contraseña debe tener al menos 12 caracteres."], error.Errores["nueva"]);
    }

    [Fact]
    public void Admite_hasta_128_caracteres()
    {
        Assert.True(ReglasDeContrasena.Validar(new string('a', 128), "c").EsExito);
        var error = Assert.IsType<ErrorDeValidacion>(ReglasDeContrasena.Validar(new string('a', 129), "c").Error);
        Assert.Equal(["La contraseña admite hasta 128 caracteres."], error.Errores["c"]);
    }
}
