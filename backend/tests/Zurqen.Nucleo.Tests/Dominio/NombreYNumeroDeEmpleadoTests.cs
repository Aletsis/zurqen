using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-11: nombre en tres partes, número de empleado por empresa y el ajuste que lo vuelve obligatorio.</summary>
public sealed class NombreYNumeroDeEmpleadoTests
{
    [Fact]
    public void El_nombre_se_guarda_sin_espacios_de_mas_y_el_materno_vacio_es_null()
    {
        var nombre = NombreDePersona.Crear("  José   Luis ", " de la  Garza ", "   ").Valor;

        Assert.Equal(("José Luis", "de la Garza", (string?)null), (nombre.Nombre, nombre.ApellidoPaterno, nombre.ApellidoMaterno));
        Assert.Equal("José Luis de la Garza", nombre.Completo);
        Assert.Equal("José Luis de la Garza", nombre.ToString());
    }

    [Fact]
    public void Nombre_y_apellido_paterno_son_obligatorios_y_salen_juntos()
    {
        var error = Assert.IsType<ErrorDeValidacion>(NombreDePersona.Crear(null, " ", null).Error);

        Assert.Equal(["El nombre es obligatorio y admite hasta 200 caracteres."], error.Errores["nombre"]);
        Assert.Equal(["El apellido paterno es obligatorio y admite hasta 100 caracteres."], error.Errores["apellidoPaterno"]);
        Assert.Equal(2, error.Errores.Count);
    }

    [Fact]
    public void Cada_parte_tiene_su_longitud_maxima()
    {
        string De(int n) => new('a', n);

        Assert.True(NombreDePersona.Crear(De(200), De(100), De(100)).EsExito);
        Assert.Equal(["nombre"], Errores(NombreDePersona.Crear(De(201), "López", null)));
        Assert.Equal(["apellidoPaterno"], Errores(NombreDePersona.Crear("Ana", De(101), null)));
        var materno = Assert.IsType<ErrorDeValidacion>(NombreDePersona.Crear("Ana", "López", De(101)).Error);
        Assert.Equal(["El apellido materno admite hasta 100 caracteres."], materno.Errores["apellidoMaterno"]);
    }

    [Theory]
    [InlineData("Ana López", "", null, "Ana López")]
    [InlineData("Ana", "López", null, "Ana López")]
    [InlineData("Ana", "López", "", "Ana López")]
    [InlineData("Ana", "López", "Paz", "Ana López Paz")]
    public void Unir_salta_las_partes_vacias(string nombre, string paterno, string? materno, string esperado) =>
        Assert.Equal(esperado, NombreDePersona.Unir(nombre, paterno, materno));

    [Theory]
    [InlineData(" e-0042 ", "E-0042")]
    [InlineData("123", "123")]
    [InlineData("abcdefghij0123456789", "ABCDEFGHIJ0123456789")]
    public void El_numero_de_empleado_se_guarda_en_mayusculas_y_sin_espacios_en_los_extremos(string texto, string esperado)
    {
        var numero = NumeroDeEmpleado.Crear(texto, obligatorio: true).Valor;

        Assert.Equal(esperado, numero!.Valor);
        Assert.Equal(esperado, numero.ToString());
    }

    [Theory]
    [InlineData("E 42")]
    [InlineData("E_42")]
    [InlineData("Ñ-1")]
    [InlineData("abcdefghij01234567890")]
    public void El_numero_de_empleado_solo_admite_hasta_20_letras_numeros_o_guiones(string texto)
    {
        var error = Assert.IsType<ErrorDeValidacion>(NumeroDeEmpleado.Crear(texto, obligatorio: false).Error);

        Assert.Equal([MensajesDeUsuarios.NumeroDeEmpleadoInvalido], error.Errores["numeroDeEmpleado"]);
        Assert.Equal(20, NumeroDeEmpleado.LongitudMaxima);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sin_numero_es_null_salvo_que_la_empresa_lo_exija(string? texto)
    {
        var opcional = NumeroDeEmpleado.Crear(texto, obligatorio: false);
        Assert.True(opcional.EsExito);
        Assert.Null(opcional.Valor);

        var error = Assert.IsType<ErrorDeValidacion>(NumeroDeEmpleado.Crear(texto, obligatorio: true).Error);
        Assert.Equal(["El número de empleado es obligatorio en esta empresa."], error.Errores["numeroDeEmpleado"]);
    }

    [Fact]
    public void La_membresia_nace_con_su_numero_y_cambiarlo_regresa_si_cambio()
    {
        var e1 = NumeroDeEmpleado.Crear("E-1", false).Valor;
        var membresia = Membresia.Crear(Guid.CreateVersion7(), [Guid.CreateVersion7()], e1).Valor;

        Assert.Equal(e1, membresia.NumeroDeEmpleado);
        Assert.False(membresia.CambiarNumeroDeEmpleado(NumeroDeEmpleado.Crear("e-1", false).Valor));
        Assert.True(membresia.CambiarNumeroDeEmpleado(null));
        Assert.Null(membresia.NumeroDeEmpleado);
        Assert.False(membresia.CambiarNumeroDeEmpleado(null));
        Assert.Null(Membresia.Crear(Guid.CreateVersion7(), [Guid.CreateVersion7()]).Valor.NumeroDeEmpleado);
    }

    [Fact]
    public void La_empresa_nace_sin_exigir_el_numero_y_el_ajuste_regresa_si_cambio()
    {
        var empresa = Empresa.Crear("ABC010101AB1", "ABC SA DE CV", "601", "64000").Valor;

        Assert.False(empresa.NumeroDeEmpleadoObligatorio);
        Assert.False(empresa.ExigirNumeroDeEmpleado(false));
        Assert.True(empresa.ExigirNumeroDeEmpleado(true));
        Assert.True(empresa.NumeroDeEmpleadoObligatorio);
        Assert.False(empresa.ExigirNumeroDeEmpleado(true));
        Assert.True(empresa.ExigirNumeroDeEmpleado(false));
        Assert.False(empresa.NumeroDeEmpleadoObligatorio);
    }

    private static IEnumerable<string> Errores(Resultado resultado) =>
        Assert.IsType<ErrorDeValidacion>(resultado.Error).Errores.Keys;
}
