using System.Security.Cryptography.X509Certificates;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Dominio;

/// <summary>RF-NUC-07 y RF-NUC-08: qué dice el .cer y cuándo no sirve.</summary>
public sealed class CertificadoDelSatTests
{
    private const string Moral = "ABC010101AB1";
    private static readonly DateTimeOffset Desde = new(2025, 3, 1, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Hasta = new(2029, 3, 1, 18, 0, 0, TimeSpan.Zero);

    private static Rfc RfcDe(string valor) => Rfc.Crear(valor).Valor;

    private static CertificadoDelSat Leido(X509KeyUsageFlags usos = CertificadosDePrueba.UsosDeCsd) =>
        CertificadoDelSat.Leer(CertificadosDePrueba.Cer(Moral, usos, desde: Desde, hasta: Hasta)).Valor;

    private static string ErrorDe(byte[] archivo)
    {
        var error = Assert.IsType<ErrorDeValidacion>(CertificadoDelSat.Leer(archivo).Error);
        return Assert.Single(error.Errores["certificado"]);
    }

    [Fact]
    public void Lee_el_numero_el_RFC_y_la_vigencia()
    {
        var archivo = CertificadosDePrueba.Cer(Moral + " / LOAA800101AB1", desde: Desde, hasta: Hasta);

        var leido = CertificadoDelSat.Leer(archivo).Valor;

        Assert.Equal(
            ("30001000000500003416", RfcDe(Moral), Desde, Hasta),
            (leido.Numero, leido.Rfc, leido.VigenteDesde, leido.VigenteHasta));
        Assert.Equal(TimeSpan.Zero, leido.VigenteHasta.Offset);
        Assert.Equal(archivo, leido.Contenido);
    }

    [Theory]
    [InlineData(CertificadosDePrueba.UsosDeCsd, TipoDeCertificado.Csd)]
    [InlineData(CertificadosDePrueba.UsosDeEFirma, TipoDeCertificado.EFirma)]
    [InlineData(CertificadosDePrueba.UsosDeCsd | X509KeyUsageFlags.DataEncipherment, TipoDeCertificado.EFirma)]
    [InlineData(CertificadosDePrueba.UsosDeCsd | X509KeyUsageFlags.KeyAgreement, TipoDeCertificado.EFirma)]
    public void Distingue_el_CSD_de_la_e_firma_por_el_uso_de_su_llave(X509KeyUsageFlags usos, TipoDeCertificado tipo) =>
        Assert.Equal(tipo, Leido(usos).Tipo);

    [Theory]
    [InlineData("SERVICIO DE ADMINISTRACION TRIBUTARIA")]
    [InlineData("Servicio de Administración Tributaria")]
    public void Reconoce_al_SAT_como_lo_escriben_sus_distintas_autoridades(string emisor) =>
        Assert.True(CertificadoDelSat.Leer(CertificadosDePrueba.Cer(Moral, emisor: emisor)).EsExito);

    [Fact]
    public void Un_certificado_que_no_es_del_SAT_se_rechaza()
    {
        byte[][] ajenos =
        [
            CertificadosDePrueba.Cer(Moral, emisor: "Otra autoridad"),
            CertificadosDePrueba.Cer(Moral, emisor: null),
            CertificadosDePrueba.Cer(null),
            CertificadosDePrueba.Cer("NO ES UN RFC"),
            CertificadosDePrueba.Cer(Moral, usos: null),
            CertificadosDePrueba.Cer(Moral, X509KeyUsageFlags.DigitalSignature),
            CertificadosDePrueba.Cer(Moral, X509KeyUsageFlags.NonRepudiation),
            CertificadosDePrueba.Cer(Moral, numero: "3000100000050000341"),
            CertificadosDePrueba.Cer(Moral, numero: "3000100000050000341A"),
            CertificadosDePrueba.CerDeCurvaEliptica(),
        ];

        Assert.All(ajenos, a => Assert.Equal("El certificado no es un CSD ni una e.firma emitidos por el SAT.", ErrorDe(a)));
    }

    [Fact]
    public void Un_archivo_que_no_es_certificado_se_rechaza()
    {
        const string NoEsCertificado = "El archivo no es un certificado; elige el .cer que descargaste del SAT.";

        Assert.Equal("Elige el archivo .cer.", ErrorDe([]));
        Assert.Equal(NoEsCertificado, ErrorDe([1, 2, 3]));
        Assert.Equal(NoEsCertificado, ErrorDe(CertificadosDePrueba.Key()));
        Assert.Equal(NoEsCertificado, ErrorDe(new byte[CertificadoDelSat.BytesMaximos + 1]));
    }

    [Fact]
    public void Sirve_si_es_del_tipo_del_RFC_y_esta_vigente()
    {
        Assert.Null(Leido().RevisarPara(TipoDeCertificado.Csd, RfcDe(Moral), Desde));
        Assert.Null(Leido().RevisarPara(TipoDeCertificado.Csd, RfcDe(Moral), Hasta));
        Assert.Null(Leido(CertificadosDePrueba.UsosDeEFirma)
            .RevisarPara(TipoDeCertificado.EFirma, RfcDe(Moral), Desde));
    }

    [Fact]
    public void Un_tipo_por_otro_se_rechaza_y_dice_cual_subir()
    {
        Assert.Equal(
            new ErrorDeRegla("Estos archivos son de una e.firma; para facturar sube el CSD."),
            Leido(CertificadosDePrueba.UsosDeEFirma).RevisarPara(TipoDeCertificado.Csd, RfcDe(Moral), Desde));
        Assert.Equal(
            new ErrorDeRegla("Estos archivos son de un CSD; para los servicios del SAT sube la e.firma."),
            Leido().RevisarPara(TipoDeCertificado.EFirma, RfcDe(Moral), Desde));
    }

    [Fact]
    public void El_de_otro_RFC_se_rechaza() => Assert.Equal(
        new ErrorDeRegla("El certificado es del RFC ABC010101AB1 y la empresa tiene el RFC XYZ010101AB1."),
        Leido().RevisarPara(TipoDeCertificado.Csd, RfcDe("XYZ010101AB1"), Desde));

    [Fact]
    public void Vencido_o_todavia_no_vigente_se_rechaza()
    {
        Assert.Equal(
            new ErrorDeRegla("El certificado ya venció; sube uno vigente."),
            Leido().RevisarPara(TipoDeCertificado.Csd, RfcDe(Moral), Hasta.AddSeconds(1)));
        Assert.Equal(
            new ErrorDeRegla("El certificado todavía no está vigente."),
            Leido().RevisarPara(TipoDeCertificado.Csd, RfcDe(Moral), Desde.AddSeconds(-1)));
    }

    [Fact]
    public void La_llave_debe_abrir_con_la_contrasena_y_ser_la_del_certificado()
    {
        var suya = LlavePrivadaCifrada.Leer(CertificadosDePrueba.Key()).Valor;
        var otra = LlavePrivadaCifrada.Leer(CertificadosDePrueba.KeyDeOtroCertificado()).Valor;

        Assert.Null(Leido().RevisarLlave(suya, CertificadosDePrueba.Contrasena));
        Assert.Equal(
            new ErrorDeRegla("La contraseña no abre la llave privada; revisa que sea la de estos archivos."),
            Leido().RevisarLlave(suya, "otra"));
        Assert.Equal(
            new ErrorDeRegla("La llave privada no corresponde al certificado; elige el .cer y el .key del mismo trámite."),
            Leido().RevisarLlave(otra, CertificadosDePrueba.Contrasena));
    }
}
