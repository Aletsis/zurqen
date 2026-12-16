using System.Net;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Bitacora;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-05: un registro de la bitácora.</summary>
public sealed class RegistroDeBitacoraTests
{
    [Fact]
    public void Guarda_lo_que_paso_sin_espacios_de_mas()
    {
        var usuario = Guid.CreateVersion7();
        var entidad = Guid.CreateVersion7();
        var ip = IPAddress.Parse("203.0.113.7");

        var registro = RegistroDeBitacora.Crear(
            usuario, OrigenDeRegistro.Web, " sesion.iniciada ", " usuario ", entidad, "{}", """{"a":1}""", ip).Valor;

        Assert.Equal(usuario, registro.UsuarioId);
        Assert.Equal(OrigenDeRegistro.Web, registro.Origen);
        Assert.Equal("sesion.iniciada", registro.Accion);
        Assert.Equal("usuario", registro.Entidad);
        Assert.Equal(entidad, registro.EntidadId);
        Assert.Equal("{}", registro.Antes);
        Assert.Equal("""{"a":1}""", registro.Despues);
        Assert.Equal(ip, registro.Ip);
        Assert.False(registro.TieneEmpresa);
    }

    [Theory]
    [InlineData(null, "usuario", "accion")]
    [InlineData("  ", "usuario", "accion")]
    [InlineData("sesion.iniciada", "", "entidad")]
    public void Accion_y_entidad_son_obligatorias(string? accion, string? entidad, string campo)
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            RegistroDeBitacora.Crear(null, OrigenDeRegistro.Consola, accion, entidad, null, null, null, null).Error);

        Assert.Equal([campo], error.Errores.Keys);
        Assert.Equal([$"El campo {campo} es obligatorio y admite hasta 100 caracteres."], error.Errores[campo]);
    }

    [Fact]
    public void Accion_y_entidad_admiten_hasta_100_caracteres()
    {
        var cien = new string('a', 100);

        var valido = RegistroDeBitacora.Crear(null, OrigenDeRegistro.Consola, cien, cien, null, null, null, null);
        var largo = RegistroDeBitacora.Crear(null, OrigenDeRegistro.Consola, cien + "a", cien + "a", null, null, null, null);

        Assert.True(valido.EsExito);
        Assert.Equal(["accion", "entidad"], Assert.IsType<ErrorDeValidacion>(largo.Error).Errores.Keys.Order());
    }
}
