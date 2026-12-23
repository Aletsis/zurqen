using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Certificados;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Dominio.Certificados;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-07, RF-NUC-08 y RF-NUC-05: subir, reemplazar y consultar el CSD y la e.firma.</summary>
public sealed class CertificadosManejadoresTests
{
    // Medianoche del 18 de diciembre en el centro de México.
    private static readonly DateTimeOffset Ahora = new(2026, 12, 18, 6, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Desde = Ahora.AddYears(-1);
    private static readonly DateTimeOffset Hasta = Ahora.AddYears(1);

    private readonly Empresa _empresa = Crear.Empresa();
    private readonly EmpresasEnMemoria _empresas = new();
    private readonly CertificadosEnMemoria _certificados = new();
    private readonly BitacoraEnMemoria _bitacora = new();
    private readonly CifradorFalso _cifrador = new();
    private readonly RelojFalso _reloj = new(Ahora);
    private readonly EmpresaActual _actual;
    private UnidadDeTrabajoFalsa _unidadDeTrabajo = new();

    public CertificadosManejadoresTests()
    {
        _empresas.Agregar(_empresa);
        _actual = BaseDePruebas.Empresa(_empresa.Id);
    }

    private static string Rfc => Crear.Empresa().Rfc.Valor;

    private static ArchivosDePrueba Csd(string numero = CertificadosDePrueba.Numero, DateTimeOffset? hasta = null) =>
        CertificadosDePrueba.Csd(Rfc, numero, Desde, hasta ?? Hasta);

    private Task<Resultado<CertificadoDto>> Subir(
        ArchivosDePrueba archivos, TipoDeCertificado tipo = TipoDeCertificado.Csd) =>
        Subir(new SubirCertificado(tipo, archivos.Certificado, archivos.Llave, archivos.Contrasena));

    private Task<Resultado<CertificadoDto>> Subir(SubirCertificado comando) =>
        new SubirCertificadoManejador(
            _actual, _empresas, _certificados, _cifrador, _bitacora, _unidadDeTrabajo, _reloj)
            .ManejarAsync(comando, default);

    private async Task<CertificadosDto> Obtener() =>
        (await new ObtenerCertificadosManejador(_actual, _empresas, _certificados, _reloj)
            .ManejarAsync(new ObtenerCertificados(), default)).Valor;

    private void NadaCambio()
    {
        Assert.Empty(_certificados.Guardados);
        Assert.Empty(_bitacora.Registros);
        Assert.Equal(0, _unidadDeTrabajo.Guardados);
    }

    [Fact]
    public async Task El_primer_CSD_se_guarda_con_su_llave_y_su_contrasena_cifradas_y_va_a_la_bitacora()
    {
        var archivos = Csd();

        var dto = (await Subir(archivos)).Valor;

        Assert.Equal(
            new CertificadoDto(CertificadosDePrueba.Numero, Rfc, Desde, Hasta, 365, EstadoDeCertificado.Vigente), dto);
        var guardado = Assert.Single(_certificados.Guardados);
        Assert.True(guardado.Activo);
        Assert.Equal(TipoDeCertificado.Csd, guardado.Tipo);
        Assert.Equal(archivos.Certificado, guardado.Contenido);
        var prefijo = $"certificado:{_empresa.Id}:{CertificadosDePrueba.Numero}";
        Assert.Equal(_cifrador.Cifrar(archivos.Llave, $"{prefijo}:llave").Sobre, guardado.LlavePrivada.Sobre);
        Assert.Equal(_cifrador.Cifrar("12345678a"u8, $"{prefijo}:contrasena").Sobre, guardado.Contrasena.Sobre);
        Assert.True(_certificados.LeidoConBloqueo);
        Assert.Equal(1, _unidadDeTrabajo.Guardados);

        var registro = Assert.Single(_bitacora.Registros);
        Assert.Equal(("csd.registrado", "certificado", guardado.Id), (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Null(registro.Antes);
        Assert.Equal(
            """{"numero":"30001000000500003416","rfc":"ABC010101AB1","vigenteDesde":"2025-12-18T06:00:00+00:00","vigenteHasta":"2027-12-18T06:00:00+00:00"}""",
            registro.Despues);
    }

    [Fact]
    public async Task Otro_CSD_reemplaza_al_anterior_que_se_conserva_inactivo_y_no_toca_la_e_firma()
    {
        var eFirma = (await Subir(CertificadosDePrueba.EFirma(Rfc), TipoDeCertificado.EFirma)).Valor;
        await Subir(Csd());
        await Subir(Csd("30001000000500009999"));

        Assert.Equal([true, false, true], _certificados.Guardados.Select(c => c.Activo));
        var enUso = await Obtener();
        Assert.Equal("30001000000500009999", enUso.Csd!.Numero);
        Assert.Equal(eFirma, enUso.EFirma);
        var registro = _bitacora.Registros[^1];
        Assert.Equal("csd.reemplazado", registro.Accion);
        Assert.Contains("30001000000500003416", registro.Antes);
        Assert.Contains("30001000000500009999", registro.Despues);
    }

    [Fact]
    public async Task La_e_firma_tiene_sus_propias_acciones_en_la_bitacora()
    {
        await Subir(CertificadosDePrueba.EFirma(Rfc), TipoDeCertificado.EFirma);
        await Subir(CertificadosDePrueba.EFirma(Rfc), TipoDeCertificado.EFirma);

        Assert.Equal(["efirma.registrada", "efirma.reemplazada"], _bitacora.Registros.Select(r => r.Accion));
    }

    [Fact]
    public async Task Los_archivos_y_la_contrasena_que_faltan_se_dicen_todos_juntos()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Subir(new SubirCertificado(TipoDeCertificado.Csd, default, default, ""))).Error);

        Assert.Equal(["Elige el archivo .cer."], error.Errores["certificado"]);
        Assert.Equal(["Elige el archivo .key."], error.Errores["llave"]);
        Assert.Equal(["Escribe la contraseña de la llave privada."], error.Errores["contrasena"]);
        Assert.Equal(3, error.Errores.Count);
        Assert.False(_certificados.Bloqueados);
        NadaCambio();
    }

    [Fact]
    public async Task Un_certificado_que_no_sirve_no_se_guarda()
    {
        var bueno = Csd();

        Error?[] errores =
        [
            (await Subir(CertificadosDePrueba.EFirma(Rfc))).Error,
            (await Subir(CertificadosDePrueba.Csd("XYZ010101AB1"))).Error,
            (await Subir(Csd(hasta: Ahora.AddSeconds(-1)))).Error,
            (await Subir(bueno with { Contrasena = "otra" })).Error,
            (await Subir(bueno with { Llave = CertificadosDePrueba.KeyDeOtroCertificado() })).Error,
        ];

        Assert.All(errores, e => Assert.IsType<ErrorDeRegla>(e));
        Assert.Equal(5, errores.Distinct().Count());
        NadaCambio();
    }

    [Fact]
    public async Task Si_no_se_puede_guardar_regresa_el_error()
    {
        _unidadDeTrabajo = new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe."));

        Assert.IsType<ErrorDeConflicto>((await Subir(Csd())).Error);
    }

    [Fact]
    public async Task Sin_certificados_no_hay_ninguno_en_uso() =>
        Assert.Equal(new CertificadosDto(null, null), await Obtener());

    [Theory]
    [InlineData(31, EstadoDeCertificado.Vigente)]
    [InlineData(30, EstadoDeCertificado.PorVencer)]
    [InlineData(0, EstadoDeCertificado.PorVencer)]
    public async Task RF_NUC_07_avisa_desde_30_dias_antes(int dias, EstadoDeCertificado estado)
    {
        // Vence a las 23:00 de ese día en el centro de México.
        await Subir(Csd(hasta: Ahora.AddDays(dias).AddHours(23)));

        var csd = (await Obtener()).Csd!;

        Assert.Equal((dias, estado), (csd.DiasParaVencer, csd.Estado));
    }

    [Fact]
    public async Task Despues_de_su_vigencia_esta_vencido()
    {
        await Subir(Csd(hasta: Ahora.AddDays(2)));
        _reloj.Avanzar(TimeSpan.FromDays(2));
        var alLimite = (await Obtener()).Csd!;
        _reloj.Avanzar(TimeSpan.FromDays(1));
        var despues = (await Obtener()).Csd!;

        Assert.Equal((0, EstadoDeCertificado.PorVencer), (alLimite.DiasParaVencer, alLimite.Estado));
        Assert.Equal((-1, EstadoDeCertificado.Vencido), (despues.DiasParaVencer, despues.Estado));
    }

    [Fact]
    public async Task Si_la_empresa_cambia_de_RFC_su_certificado_ya_no_corresponde()
    {
        await Subir(Csd());
        var datos = DatosFiscales.Crear(
            "XYZ010101AB1", "XYZ", "601", Crear.Capturada(), Claves.CodigoPostal("64000")).Valor;
        Assert.True(_empresa.ActualizarDatosFiscales(datos, Claves.Regimen601).Valor);

        var csd = (await Obtener()).Csd!;

        Assert.Equal(("ABC010101AB1", EstadoDeCertificado.DeOtroRfc), (csd.Rfc, csd.Estado));
    }

    [Fact]
    public void RNF_SEG_03_el_comando_y_la_respuesta_no_muestran_secretos()
    {
        var archivos = Csd();

        Assert.DoesNotContain(
            archivos.Contrasena,
            new SubirCertificado(TipoDeCertificado.Csd, archivos.Certificado, archivos.Llave, archivos.Contrasena).ToString());
        Assert.Equal(
            ["DiasParaVencer", "Estado", "Numero", "Rfc", "VigenteDesde", "VigenteHasta"],
            typeof(CertificadoDto).GetProperties().Select(p => p.Name).Order());
    }

    private Task<ErrorDeRegla?> RevisarCsd() =>
        new ConsultaCertificados(ParaSellar()).RevisarCsdAsync(default);

    private CsdParaSellar ParaSellar() => new(_actual, _empresas, _certificados, _reloj);

    [Fact]
    public async Task Los_demas_modulos_saben_por_que_no_se_puede_sellar()
    {
        await Subir(CertificadosDePrueba.EFirma(Rfc), TipoDeCertificado.EFirma);
        Assert.Equal("La empresa no tiene CSD. Súbelo en Configuración › CSD y e.firma.", (await RevisarCsd())!.Mensaje);

        // Por vencer todavía sella.
        await Subir(Csd(hasta: Ahora.AddDays(2)));
        Assert.Null(await RevisarCsd());

        _reloj.Avanzar(TimeSpan.FromDays(3));
        Assert.Equal(
            "El CSD de la empresa ya venció. Sube uno vigente en Configuración › CSD y e.firma.",
            (await RevisarCsd())!.Mensaje);

        var datos = DatosFiscales.Crear(
            "XYZ010101AB1", "XYZ", "601", Crear.Capturada(), Claves.CodigoPostal("64000")).Valor;
        Assert.True(_empresa.ActualizarDatosFiscales(datos, Claves.Regimen601).Valor);
        Assert.Equal(
            "El CSD es del RFC ABC010101AB1 y la empresa tiene el RFC XYZ010101AB1. Sube el que corresponde en "
            + "Configuración › CSD y e.firma.",
            (await RevisarCsd())!.Mensaje);
        Assert.Equal((await RevisarCsd())!.Mensaje, (await Sellar(_ => throw new InvalidOperationException())).Error!.Mensaje);
    }

    private Task<Resultado<SelloDeCsd>> Sellar(Func<string, string> cadena) =>
        new SelladorConCsd(ParaSellar(), _cifrador).SellarAsync(cadena, default);

    /// <summary>Como lo guarda la base: al cifrar ya se sabía de qué empresa es, y al guardar queda en la fila.</summary>
    private void Guardados() => _certificados.Guardados.ForEach(c => c.AsignarEmpresa(_empresa.Id));

    [Fact]
    public async Task RF_FAC_02_el_sello_se_verifica_con_el_certificado_que_va_en_el_CFDI()
    {
        await Subir(CertificadosDePrueba.EFirma(Rfc), TipoDeCertificado.EFirma);
        await Subir(Csd());
        Guardados();

        var sello = (await Sellar(numero => $"||4.0|{numero}|Peñón||")).Valor;

        Assert.Equal(CertificadosDePrueba.Numero, sello.NumeroDeCertificado);
        using var certificado = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(sello.Certificado));
        using var publica = certificado.GetRSAPublicKey()!;
        Assert.True(publica.VerifyData(
            Encoding.UTF8.GetBytes($"||4.0|{CertificadosDePrueba.Numero}|Peñón||"),
            Convert.FromBase64String(sello.Sello),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1));
        // RNF-SEG-03: ni la llave ni su contraseña se quedan en la memoria.
        Assert.Equal(2, _cifrador.Entregados.Count);
        Assert.All(_cifrador.Entregados, claro => Assert.All(claro, b => Assert.Equal(0, b)));
    }

    [Fact]
    public async Task Si_la_contrasena_guardada_no_abre_la_llave_no_sella()
    {
        var csd = Csd();
        await Subir(csd);
        var contexto = Certificado.ContextoDeLaContrasena(_empresa.Id, CertificadosDePrueba.Numero);
        typeof(Certificado).GetProperty(nameof(Certificado.Contrasena))!
            .SetValue(_certificados.Guardados[0], _cifrador.Cifrar("otra"u8, contexto));
        Guardados();

        var falla = await Assert.ThrowsAsync<CryptographicException>(() => Sellar(_ => "||"));

        Assert.Equal("La contraseña guardada no abre la llave del CSD.", falla.Message);
        Assert.All(_cifrador.Entregados, claro => Assert.All(claro, b => Assert.Equal(0, b)));
    }
}
