using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Empresas;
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

public sealed class EmpresaTests
{
    [Fact]
    public void Una_empresa_valida_se_guarda_limpia()
    {
        var empresa = Empresa.Crear(" abc010101ab1 ", "  ABC SA DE CV ", " 601 ", " 64000 ").Valor;

        Assert.Equal("ABC010101AB1", empresa.Rfc);
        Assert.Equal("ABC SA DE CV", empresa.RazonSocial);
        Assert.Equal("601", empresa.RegimenFiscal);
        Assert.Equal("64000", empresa.CodigoPostal);
    }

    [Theory]
    [InlineData("ABC010101AB1")]
    [InlineData("ABCD010101AB1")]
    public void El_RFC_tiene_12_o_13_caracteres(string rfc)
    {
        Assert.True(Empresa.Crear(rfc, "ABC", "601", "64000").EsExito);
    }

    [Fact]
    public void Todos_los_datos_invalidos_se_informan_a_la_vez()
    {
        var error = Assert.IsType<ErrorDeValidacion>(Empresa.Crear("ABC", " ", "6O1", "6400").Error);

        Assert.Equal(["El RFC debe tener 12 caracteres (persona moral) o 13 (persona física)."], error.Errores["rfc"]);
        Assert.Equal(["La razón social es obligatoria y admite hasta 300 caracteres."], error.Errores["razonSocial"]);
        Assert.Equal(
            ["El régimen fiscal es la clave de 3 dígitos del catálogo del SAT, por ejemplo 601."],
            error.Errores["regimenFiscal"]);
        Assert.Equal(["El código postal debe tener 5 dígitos."], error.Errores["codigoPostal"]);
    }

    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData("ABC010101AB12X", "ABC", "6010", "640000")]
    [InlineData("ABC010101AB1", "ABC", "60", "6400A")]
    public void Datos_ausentes_o_de_otro_largo_se_rechazan(string? rfc, string? razon, string? regimen, string? cp)
    {
        var error = Assert.IsType<ErrorDeValidacion>(Empresa.Crear(rfc, razon, regimen, cp).Error);

        Assert.Contains("regimenFiscal", error.Errores.Keys);
        Assert.Contains("codigoPostal", error.Errores.Keys);
        Assert.Equal(razon is null, error.Errores.ContainsKey("razonSocial"));
    }

    [Fact]
    public void La_razon_social_no_pasa_de_300_caracteres()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            Empresa.Crear("ABC010101AB1", new string('a', 301), "601", "64000").Error);

        Assert.Equal(["razonSocial"], error.Errores.Keys);
    }

    [Fact]
    public void La_razon_social_admite_hasta_300_caracteres()
    {
        Assert.True(Empresa.Crear("ABC010101AB1", new string('a', 300), "601", "64000").EsExito);
    }
}
