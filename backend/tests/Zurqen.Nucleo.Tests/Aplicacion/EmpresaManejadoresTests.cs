using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Compartido.Dominio.CatalogosSat;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Tests.Soporte;

namespace Zurqen.Nucleo.Tests.Aplicacion;

/// <summary>RF-NUC-06, RF-NUC-10 y RF-NUC-05: datos fiscales y logotipo de la empresa activa.</summary>
public sealed class EmpresaManejadoresTests
{
    private readonly Empresa empresa = Crear.Empresa();
    private readonly EmpresasEnMemoria empresas = new();
    private readonly BitacoraEnMemoria bitacora = new();
    private readonly CatalogosFalsos catalogos = new();
    private readonly ArchivosEnMemoria archivos = new();
    private readonly ContextoFijo contexto;

    public EmpresaManejadoresTests()
    {
        empresas.Agregar(empresa);
        contexto = new ContextoFijo(empresa.Id, Guid.CreateVersion7());
    }

    private Task<Resultado<EmpresaDto>> Cambiar(CambiarDatosFiscales comando, IUnidadDeTrabajo unidad) =>
        new CambiarDatosFiscalesManejador(
                contexto, empresas, catalogos, bitacora, unidad,
                new RelojFalso(new DateTimeOffset(2027, 1, 1, 5, 0, 0, TimeSpan.Zero)))
            .ManejarAsync(comando, default);

    private Task<Resultado<EmpresaDto>> Subir(byte[] contenido, IUnidadDeTrabajo unidad) =>
        new CambiarLogotipoManejador(contexto, empresas, archivos, bitacora, unidad)
            .ManejarAsync(new CambiarLogotipo(contenido), default);

    private Task<Resultado<ImagenDeLogotipo>> Imagen() =>
        new ObtenerLogotipoManejador(contexto, empresas, archivos).ManejarAsync(new ObtenerLogotipo(), default);

    [Fact]
    public async Task Obtener_regresa_los_datos_de_la_empresa_activa()
    {
        empresas.Agregar(Crear.Empresa());
        var manejador = new ObtenerEmpresaManejador(contexto, empresas);

        var sinLogotipo = (await manejador.ManejarAsync(new ObtenerEmpresa(), default)).Valor;
        var logotipo = Logotipo.Crear(Imagenes.Png).Valor;
        empresa.CambiarLogotipo(logotipo);
        var conLogotipo = (await manejador.ManejarAsync(new ObtenerEmpresa(), default)).Valor;

        Assert.Equal(new EmpresaDto("ABC010101AB1", "ABC SA DE CV", "601", "64000", null, false, EstimuloFronterizo.Ninguno, null), sinLogotipo);
        Assert.Equal(new LogotipoDto(logotipo.Version, "image/png", Imagenes.Png.Length), conLogotipo.Logotipo);
    }

    [Fact]
    public async Task Sin_empresa_activa_o_sin_la_empresa_en_la_base_es_un_error_de_programacion()
    {
        var sinEmpresa = new ObtenerEmpresaManejador(new ContextoFijo(null, null), empresas);
        var inexistente = new ObtenerEmpresaManejador(new ContextoFijo(Guid.CreateVersion7(), null), empresas);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sinEmpresa.ManejarAsync(new ObtenerEmpresa(), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => inexistente.ManejarAsync(new ObtenerEmpresa(), default));
    }

    [Fact]
    public async Task Cambiar_los_datos_fiscales_guarda_y_registra_antes_y_despues()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var dto = (await Cambiar(new("xyzw850630ab1", " ANA LÓPEZ ", "612", Crear.Capturada("06600")), unidad)).Valor;

        Assert.Equal(new EmpresaDto(
            "XYZW850630AB1", "ANA LÓPEZ", "612", "06600", DireccionDto.De(Crear.Direccion("06600")), false, EstimuloFronterizo.Ninguno, null), dto);
        Assert.Equal("XYZW850630AB1", empresa.Rfc.Valor);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("empresa.datos-fiscales-cambiados", "empresa", (Guid?)empresa.Id),
            (registro.Accion, registro.Entidad, registro.EntidadId));
        Assert.Equal(
            """{"rfc":"ABC010101AB1","razonSocial":"ABC SA DE CV","regimenFiscal":"601","codigoPostal":"64000","sinRetencionDeIsr":false,"estimuloFronterizo":"Ninguno"}""",
            registro.Antes);
        Assert.Contains("\"rfc\":\"XYZW850630AB1\"", registro.Despues);
        Assert.Contains("\"regimenFiscal\":\"612\",\"codigoPostal\":\"06600\",\"domicilio\":{\"calle\":\"Av. Ju\\u00E1rez\"", registro.Despues);
    }

    [Fact]
    public async Task RF_FIS_03_la_marca_sin_retencion_de_ISR_se_guarda_se_registra_y_la_leen_los_demas_modulos()
    {
        CambiarDatosFiscales resico = new("XYZW850630AB1", "ANA LÓPEZ", "626", Crear.Capturada());
        Assert.False((await Cambiar(resico, new UnidadDeTrabajoFalsa())).Valor.SinRetencionDeIsr);

        var dto = (await Cambiar(resico with { SinRetencionDeIsr = true }, new UnidadDeTrabajoFalsa())).Valor;

        Assert.True(dto.SinRetencionDeIsr);
        Assert.Contains("\"sinRetencionDeIsr\":false", bitacora.Registros[1].Antes);
        Assert.Contains("\"sinRetencionDeIsr\":true", bitacora.Registros[1].Despues);
        Assert.True((await new ConsultaEmpresa(empresas, contexto, archivos).ObtenerEmisorAsync(default)).SinRetencionDeIsr);
    }

    [Fact]
    public async Task RF_FIS_05_el_estimulo_fronterizo_se_guarda_se_registra_y_lo_leen_los_demas_modulos()
    {
        CambiarDatosFiscales datos = new("ABC010101AB1", "ABC SA DE CV", "601", Crear.Capturada());
        Assert.Equal(EstimuloFronterizo.Ninguno, (await Cambiar(datos, new UnidadDeTrabajoFalsa())).Valor.EstimuloFronterizo);

        var dto = (await Cambiar(datos with { EstimuloFronterizo = EstimuloFronterizo.Norte }, new UnidadDeTrabajoFalsa())).Valor;

        Assert.Equal(EstimuloFronterizo.Norte, dto.EstimuloFronterizo);
        Assert.Contains("\"estimuloFronterizo\":\"Ninguno\"", bitacora.Registros[1].Antes);
        Assert.Contains("\"estimuloFronterizo\":\"Norte\"", bitacora.Registros[1].Despues);
        Assert.Equal(
            EstimuloFronterizo.Norte,
            (await new ConsultaEmpresa(empresas, contexto, archivos).ObtenerEmisorAsync(default)).EstimuloFronterizo);
    }

    [Fact]
    public async Task La_vigencia_se_revisa_con_la_fecha_del_centro_de_Mexico()
    {
        // A las 5:00 UTC del 1 de enero todavía es 31 de diciembre en el centro de México.
        await Cambiar(new("ABC010101AB1", "ABC", "601", Crear.Capturada("64000")), new UnidadDeTrabajoFalsa());

        Assert.Equal([new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 31)], catalogos.Fechas);
    }

    [Fact]
    public async Task Sin_cambios_no_guarda_ni_registra()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        CambiarDatosFiscales comando = new("ABC010101AB1", "ABC SA DE CV", "601", Crear.Capturada());
        await Cambiar(comando, new UnidadDeTrabajoFalsa());

        var dto = (await Cambiar(comando, unidad)).Valor;

        Assert.Equal("ABC010101AB1", dto.Rfc);
        Assert.Equal(0, unidad.Guardados);
        Assert.Single(bitacora.Registros);
    }

    [Fact]
    public async Task Datos_mal_formados_se_rechazan_juntos_sin_buscar_lo_que_no_tiene_forma()
    {
        var error = Assert.IsType<ErrorDeValidacion>(
            (await Cambiar(new("ABC", null, "601", Crear.Capturada("640")), new UnidadDeTrabajoFalsa())).Error);

        Assert.Equal(["rfc", "razonSocial", "domicilio.codigoPostal"], error.Errores.Keys);
        Assert.Empty(catalogos.Fechas);
    }

    [Fact]
    public async Task Claves_que_no_estan_en_los_catalogos_o_no_aplican_no_se_guardan()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var sinVigencia = Assert.IsType<ErrorDeValidacion>(
            (await Cambiar(new("ABC010101AB1", "ABC", "601", Crear.Capturada("99999")), unidad)).Error);
        var sinDomicilio = Assert.IsType<ErrorDeValidacion>(
            (await Cambiar(new("ABC010101AB1", "ABC", "601", null), unidad)).Error);
        var inexistente = Assert.IsType<ErrorDeValidacion>(
            (await Cambiar(new("ABC010101AB1", "ABC", "999", Crear.Capturada()), unidad)).Error);
        var deFisica = Assert.IsType<ErrorDeValidacion>(
            (await Cambiar(new("ABC010101AB1", "ABC", "612", Crear.Capturada("64000")), unidad)).Error);

        Assert.Equal(["domicilio.codigoPostal"], sinVigencia.Errores.Keys);
        Assert.Contains("domicilio.calle", sinDomicilio.Errores.Keys);
        Assert.Equal(["regimenFiscal"], inexistente.Errores.Keys);
        Assert.Equal(["regimenFiscal"], deFisica.Errores.Keys);
        Assert.Equal(0, unidad.Guardados);
        Assert.Empty(bitacora.Registros);
    }

    [Fact]
    public async Task Un_RFC_de_otra_empresa_es_un_conflicto_que_lo_dice_y_otro_error_se_regresa_tal_cual()
    {
        var regla = new ErrorDeRegla("Otra cosa.");

        var repetido = await Cambiar(
            new("XYZ010101AB1", "ABC", "601", Crear.Capturada("64000")),
            new UnidadDeTrabajoFalsa(new ErrorDeConflicto("El registro ya existe.")));
        var otro = await Cambiar(new("XYZ010101AB2", "ABC", "601", Crear.Capturada("64000")), new UnidadDeTrabajoFalsa(regla));

        Assert.Equal(new ErrorDeConflicto("Ya hay otra empresa registrada con el RFC XYZ010101AB1."), repetido.Error);
        Assert.Same(regla, otro.Error);
    }

    [Fact]
    public async Task Subir_un_logotipo_guarda_su_archivo_y_lo_registra_sin_la_imagen()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var dto = (await Subir(Imagenes.Png, unidad)).Valor;

        var logotipo = empresa.Logotipo!;
        Assert.Equal(new LogotipoDto(logotipo.Version, "image/png", Imagenes.Png.Length), dto.Logotipo);
        Assert.Equal(Imagenes.Png, archivos.Guardados[logotipo.Archivo]);
        Assert.Equal(1, unidad.Guardados);
        var registro = Assert.Single(bitacora.Registros);
        Assert.Equal(
            ("empresa.logotipo-cambiado", "empresa", (Guid?)empresa.Id, (string?)null),
            (registro.Accion, registro.Entidad, registro.EntidadId, registro.Antes));
        Assert.Equal(
            $$"""{"archivo":"{{logotipo.Archivo}}","tipoDeContenido":"image/png","bytes":{{Imagenes.Png.Length}}}""",
            registro.Despues);
        var imagen = (await Imagen()).Valor;
        Assert.Equal(Imagenes.Png, imagen.Contenido);
        Assert.Equal("image/png", imagen.TipoDeContenido);
    }

    [Fact]
    public async Task Reemplazarlo_borra_el_archivo_anterior_y_registra_los_dos()
    {
        await Subir(Imagenes.Png, new UnidadDeTrabajoFalsa());
        var anterior = empresa.Logotipo!.Archivo;

        await Subir(Imagenes.Jpeg, new UnidadDeTrabajoFalsa());

        Assert.Equal([empresa.Logotipo.Archivo], archivos.Guardados.Keys);
        Assert.Contains(anterior, bitacora.Registros[1].Antes);
    }

    [Fact]
    public async Task Si_el_cambio_no_se_guarda_borra_el_archivo_nuevo_y_conserva_el_anterior()
    {
        await Subir(Imagenes.Png, new UnidadDeTrabajoFalsa());
        var anterior = empresa.Logotipo!.Archivo;
        var falla = new ErrorDeRegla("No se guardó.");

        var resultado = await Subir(Imagenes.Jpeg, new UnidadDeTrabajoFalsa(falla));

        Assert.Same(falla, resultado.Error);
        Assert.Equal([anterior], archivos.Guardados.Keys);
    }

    [Fact]
    public async Task Un_archivo_que_no_es_imagen_no_se_guarda()
    {
        var unidad = new UnidadDeTrabajoFalsa();

        var error = Assert.IsType<ErrorDeValidacion>((await Subir(Imagenes.Svg, unidad)).Error);

        Assert.Equal(["archivo"], error.Errores.Keys);
        Assert.Empty(archivos.Guardados);
        Assert.Equal(0, unidad.Guardados);
        Assert.Null(empresa.Logotipo);
    }

    [Fact]
    public async Task Sin_logotipo_o_sin_su_archivo_es_no_encontrado_y_dice_por_que()
    {
        var sinLogotipo = await Imagen();
        await Subir(Imagenes.Png, new UnidadDeTrabajoFalsa());
        archivos.Guardados.Clear();
        var sinArchivo = await Imagen();

        Assert.Equal(new ErrorNoEncontrado("La empresa todavía no tiene logotipo."), sinLogotipo.Error);
        Assert.Equal(
            new ErrorNoEncontrado("No se encontró la imagen del logotipo en el servidor; vuelve a subirla."),
            sinArchivo.Error);
    }

    [Fact]
    public async Task Los_demas_modulos_leen_los_datos_del_emisor()
    {
        var empresa = Crear.Empresa();
        var empresas = new EmpresasEnMemoria();
        empresas.Agregar(empresa);

        Assert.Equal(
            new EmisorDeEmpresa(empresa.Rfc, "ABC SA DE CV", "601"),
            await new ConsultaEmpresa(empresas, BaseDePruebas.Empresa(empresa.Id), archivos).ObtenerEmisorAsync(default));
    }

    [Fact]
    public async Task Los_demas_modulos_leen_el_logotipo_de_hoy_si_lo_hay()
    {
        var consulta = new ConsultaEmpresa(empresas, contexto, archivos);
        Assert.Null(await consulta.ObtenerLogotipoAsync(default));

        await Subir(Imagenes.Jpeg, new UnidadDeTrabajoFalsa());
        var logotipo = (await consulta.ObtenerLogotipoAsync(default))!;
        Assert.Equal("jpg", logotipo.Extension);
        Assert.Equal(Imagenes.Jpeg, logotipo.Contenido);

        archivos.Guardados.Clear();
        Assert.Null(await consulta.ObtenerLogotipoAsync(default));
    }
}
