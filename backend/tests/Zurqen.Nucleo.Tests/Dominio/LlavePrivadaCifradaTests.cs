using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-07 y RF-NUC-08: el .key del SAT.</summary>
public sealed class LlavePrivadaCifradaTests
{
    private static string ErrorDe(byte[] archivo)
    {
        var error = Assert.IsType<ErrorDeValidacion>(LlavePrivadaCifrada.Leer(archivo).Error);
        return Assert.Single(error.Errores["llave"]);
    }

    [Fact]
    public void Abre_una_llave_con_el_cifrado_que_usa_el_SAT()
    {
        var llave = LlavePrivadaCifrada.Leer(Convert.FromBase64String(CertificadosDePrueba.LlaveComoLasDelSat)).Valor;

        using var abierta = llave.Abrir(CertificadosDePrueba.Contrasena);

        Assert.Equal(1024, abierta!.KeySize);
        Assert.Null(llave.Abrir("otra"));
        Assert.Null(llave.Abrir(""));
    }

    [Fact]
    public void Conserva_el_archivo_tal_cual()
    {
        var archivo = CertificadosDePrueba.Key();

        Assert.Equal(archivo, LlavePrivadaCifrada.Leer(archivo).Valor.Contenido.ToArray());
    }

    [Fact]
    public void Lo_que_no_es_una_llave_cifrada_se_rechaza_antes_de_probar_la_contrasena()
    {
        const string NoEsLlave = "El archivo no es una llave privada del SAT; elige el .key.";
        var muyGrande = new byte[LlavePrivadaCifrada.BytesMaximos + 1];
        CertificadosDePrueba.Key().CopyTo(muyGrande, 0);

        Assert.Equal("Elige el archivo .key.", ErrorDe([]));
        Assert.Equal(NoEsLlave, ErrorDe([1, 2, 3]));
        Assert.Equal(NoEsLlave, ErrorDe(CertificadosDePrueba.Cer("ABC010101AB1")));
        Assert.Equal(NoEsLlave, ErrorDe(muyGrande));
    }
}
