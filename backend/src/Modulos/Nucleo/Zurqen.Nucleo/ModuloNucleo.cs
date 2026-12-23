using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Composicion;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Aplicacion.Bitacora;
using Zurqen.Nucleo.Aplicacion.Certificados;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Instalacion;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Aplicacion.Permisos;
using Zurqen.Nucleo.Aplicacion.SegundoFactor;
using Zurqen.Nucleo.Aplicacion.Series;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Aplicacion.Tareas;
using Zurqen.Nucleo.Aplicacion.Usuarios;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Contratos.Certificados;
using Zurqen.Nucleo.Contratos.Empresas;
using Zurqen.Nucleo.Contratos.Folios;
using Zurqen.Nucleo.Contratos.Modulos;
using Zurqen.Nucleo.Contratos.Permisos;
using Zurqen.Nucleo.Contratos.Sucursales;
using Zurqen.Nucleo.Endpoints.Consola;
using Zurqen.Nucleo.Endpoints;
using Zurqen.Nucleo.Infraestructura.Autenticacion;
using Zurqen.Nucleo.Infraestructura.Bitacora;
using Zurqen.Nucleo.Infraestructura.Certificados;
using Zurqen.Nucleo.Infraestructura.Datos;
using Zurqen.Nucleo.Infraestructura.Empresas;
using Zurqen.Nucleo.Infraestructura.Funciones;
using Zurqen.Nucleo.Infraestructura.Instalacion;
using Zurqen.Nucleo.Infraestructura.Modulos;
using Zurqen.Nucleo.Infraestructura.Permisos;
using Zurqen.Nucleo.Infraestructura.Series;
using Zurqen.Nucleo.Infraestructura.Sucursales;
using Zurqen.Nucleo.Infraestructura.Tareas;
using Zurqen.Nucleo.Infraestructura.Usuarios;
using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Dominio.Permisos;

namespace Zurqen.Nucleo;

/// <summary>Núcleo: empresas, sucursales, CSD y e.firma, series, multiempresa, usuarios, funciones, sesión, segundo factor, permisos y bitácora.</summary>
public sealed class ModuloNucleo : IModulo
{
    public ManifiestoDeModulo Manifiesto { get; } = new(
        "nucleo",
        "Núcleo",
        "Empresas, sucursales, CSD y e.firma, personas, funciones y permisos, sesión segura y bitácora.",
        EsBase: true,
        Dependencias: [],
        Permisos: DeclaracionesDelNucleo.Todas);

    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        servicios.AgregarContexto<NucleoDbContext>(configuracion, NucleoDbContext.Esquema);

        // RNF-SEG-06: el host no arranca si la base se instaló con otro modo.
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<IInstalacionRepositorio, InstalacionRepositorioEf>();
        servicios.AddScoped<IManejador<ComprobarInstalacion, SinContenido>, ComprobarInstalacionManejador>();
        servicios.AddScoped<IManejador<CambiarModoDeInstalacion, ModoDeInstalacionCambiado>,
            CambiarModoDeInstalacionManejador>();
        servicios.AddScoped<IManejador<ObtenerInstalacion, InstalacionDto>, ObtenerInstalacionManejador>();
        servicios.AddHostedService<CandadoDeInstalacion>();

        // RF-NUC-09: series por sucursal y toma de folios.
        servicios.AddScoped<ISeriesRepositorio, SeriesRepositorioEf>();
        servicios.AddScoped<IFoliador, FoliadorEf>();
        servicios.AddScoped<IConsultaSeries, ConsultaSeries>();
        servicios.AddScoped<IManejador<CrearSerie, SerieDto>, CrearSerieManejador>();
        servicios.AddScoped<IManejador<EditarSerie, SerieDto>, EditarSerieManejador>();
        servicios.AddScoped<IManejador<CambiarEstadoDeSerie, SerieDto>, CambiarEstadoDeSerieManejador>();
        servicios.AddScoped<IManejador<ElegirSeriePredeterminada, SerieDto>, ElegirSeriePredeterminadaManejador>();
        servicios.AddScoped<IManejador<ListarSeries, Pagina<SerieDto>>, ListarSeriesManejador>();
        servicios.AddScoped<IManejador<ObtenerSerie, SerieDto>, ObtenerSerieManejador>();

        // Sin petición HTTP (Worker), HttpContext es null y la bitácora registra el origen como consola.
        servicios.AddHttpContextAccessor();
        servicios.AddScoped<IBitacora, BitacoraEf>();
        servicios.AddScoped<IBitacoraRepositorio, BitacoraRepositorioEf>();
        servicios.AddScoped<BitacoraDeSesion>();
        servicios.AddScoped<IManejador<ListarBitacora, Pagina<RegistroDeBitacoraDto>>, ListarBitacoraManejador>();
        servicios.AddScoped<IManejador<ObtenerFiltrosDeBitacora, FiltrosDeBitacoraDto>,
            ObtenerFiltrosDeBitacoraManejador>();

        servicios.AgregarAutenticacion();
        servicios.AddScoped<IEmpresasRepositorio, EmpresasRepositorioEf>();
        servicios.AddScoped<IActivacionDeEmpresa, ActivacionDeEmpresa>();
        servicios.AddScoped<IConsultaEmpresa, ConsultaEmpresa>();

        // RF-NUC-06 y RF-NUC-10. ICatalogosSat lo implementa Fiscal (S2, D2) e IAlmacenArchivos lo registra el host (D6).
        servicios.AddScoped<IManejador<ObtenerEmpresa, EmpresaDto>, ObtenerEmpresaManejador>();
        servicios.AddScoped<IManejador<CambiarDatosFiscales, EmpresaDto>, CambiarDatosFiscalesManejador>();
        servicios.AddScoped<IManejador<CambiarLogotipo, EmpresaDto>, CambiarLogotipoManejador>();
        servicios.AddScoped<IManejador<ObtenerLogotipo, ImagenDeLogotipo>, ObtenerLogotipoManejador>();

        // RF-NUC-14: sucursales y su código postal de expedición.
        servicios.AddScoped<ISucursalesRepositorio, SucursalesRepositorioEf>();
        servicios.AddScoped<IConsultaSucursales, ConsultaSucursales>();
        servicios.AddScoped<IManejador<ListarSucursales, Pagina<SucursalDto>>, ListarSucursalesManejador>();
        servicios.AddScoped<IManejador<CrearSucursal, SucursalDto>, CrearSucursalManejador>();
        servicios.AddScoped<IManejador<EditarSucursal, SucursalDto>, EditarSucursalManejador>();
        servicios.AddScoped<IManejador<CambiarEstadoDeSucursal, SucursalDto>, CambiarEstadoDeSucursalManejador>();

        // RF-NUC-07 y RF-NUC-08: CSD y e.firma. ICifradorDeSecretos lo registra el host, con la llave maestra (S2, D5).
        servicios.AddScoped<ICertificadosRepositorio, CertificadosRepositorioEf>();
        servicios.AddScoped<CsdParaSellar>();
        servicios.AddScoped<IConsultaCertificados, ConsultaCertificados>();
        servicios.AddScoped<ISelladorConCsd, SelladorConCsd>();
        servicios.AddScoped<IManejador<ObtenerCertificados, CertificadosDto>, ObtenerCertificadosManejador>();
        servicios.AddScoped<IManejador<SubirCertificado, CertificadoDto>, SubirCertificadoManejador>();

        servicios.AddScoped<IUsuariosRepositorio, UsuariosRepositorioEf>();
        servicios.AddScoped<IMembresiasRepositorio, MembresiasRepositorioEf>();
        servicios.AddScoped<IFuncionesRepositorio, FuncionesRepositorioEf>();
        servicios.AddScoped<IAjustesDePermisoRepositorio, AjustesDePermisoRepositorioEf>();
        servicios.AddSingleton(sp => CatalogoDePermisos.De(sp.GetRequiredService<ModulosCompuestos>().Manifiestos
            .Select(m => new PermisosDeModulo(m.Clave, m.EsBase, m.Permisos))));
        servicios.AddScoped<IPermisosDisponibles, PermisosDisponibles>();

        // RF-NUC-13 y RF-NUC-16: módulos activos por empresa.
        servicios.AddSingleton(sp => new ReglasDeModulos(sp.GetRequiredService<ModulosCompuestos>().Manifiestos));
        servicios.AddScoped<IModulosDeEmpresaRepositorio, ModulosDeEmpresaRepositorioEf>();
        servicios.TryAddSingleton<IModulosContratados, TodosLosModulosContratados>();
        servicios.AddScoped<IModulosActivos, ModulosActivos>();
        servicios.AddScoped<IManejador<ListarModulos, IReadOnlyList<ModuloDto>>, ListarModulosManejador>();
        servicios.AddScoped<IManejador<CambiarModulo, IReadOnlyList<ModuloDto>>, CambiarModuloManejador>();

        // S3, D4: las tareas de los módulos, que ejecuta el Worker.
        servicios.AddScoped<IEmpresasConModulo, EmpresasConModuloEf>();
        servicios.AddScoped<TareaActual>();

        servicios.AddScoped<IAccesoActual, AccesoActual>();
        servicios.AddScoped<IPermisosDeLaSesion, PermisosDeLaSesion>();
        servicios.AddScoped<IManejador<ObtenerPermisos, MatrizDePermisosDto>, ObtenerPermisosManejador>();
        servicios.AddScoped<IManejador<CambiarPermisos, MatrizDePermisosDto>, CambiarPermisosManejador>();
        servicios.AddScoped<IManejador<CrearFuncion, MatrizDePermisosDto>, CrearFuncionManejador>();
        servicios.AddScoped<IManejador<RenombrarFuncion, MatrizDePermisosDto>, RenombrarFuncionManejador>();
        servicios.AddScoped<IManejador<EliminarFuncion, MatrizDePermisosDto>, EliminarFuncionManejador>();
        servicios.AddScoped<IAutenticador, AutenticadorDeIdentity>();
        servicios.AddScoped<IContrasenas, ContrasenasDeIdentity>();
        servicios.AddSingleton<IGeneradorDeContrasenas, GeneradorDeContrasenas>();
        servicios.AddScoped<IManejador<IniciarSesion, SesionIniciada>, IniciarSesionManejador>();
        servicios.AddScoped<IManejador<ObtenerSesion, SesionDto>, ObtenerSesionManejador>();
        servicios.AddScoped<IManejador<CerrarSesion, SinContenido>, CerrarSesionManejador>();
        servicios.AddScoped<IManejador<CambiarContrasena, SinContenido>, CambiarContrasenaManejador>();
        servicios.AddScoped<IManejador<CrearEmpresaInicial, EmpresaInicialCreada>, CrearEmpresaInicialManejador>();
        servicios.AddScoped<IManejador<RestablecerContrasena, ContrasenaRestablecida>, RestablecerContrasenaManejador>();

        servicios.AddScoped<PersonasDeLaEmpresa>();
        servicios.AddScoped<IManejador<ListarUsuarios, Pagina<UsuarioDeEmpresaDto>>, ListarUsuariosManejador>();
        servicios.AddScoped<IManejador<ObtenerUsuario, UsuarioDeEmpresaDto>, ObtenerUsuarioManejador>();
        servicios.AddScoped<IManejador<ListarFuncionesAsignables, IReadOnlyList<FuncionAsignableDto>>,
            ListarFuncionesAsignablesManejador>();
        servicios.AddScoped<IManejador<CrearUsuario, UsuarioCreadoDto>, CrearUsuarioManejador>();
        servicios.AddScoped<IManejador<EditarUsuario, UsuarioDeEmpresaDto>, EditarUsuarioManejador>();
        servicios.AddScoped<IManejador<CambiarNumeroDeEmpleadoObligatorio, AjustesDeEmpresaDto>,
            CambiarNumeroDeEmpleadoObligatorioManejador>();
        servicios.AddScoped<IManejador<DesactivarUsuario, UsuarioDeEmpresaDto>, DesactivarUsuarioManejador>();
        servicios.AddScoped<IManejador<RestablecerContrasenaDeUsuario, ContrasenaTemporalDto>,
            RestablecerContrasenaDeUsuarioManejador>();
        servicios.AddScoped<IManejador<RestablecerSegundoFactorDeUsuario, UsuarioDeEmpresaDto>,
            RestablecerSegundoFactorDeUsuarioManejador>();

        servicios.AddScoped<IAutenticadorTotp, AutenticadorTotp>();
        servicios.AddSingleton<ICodigosDeRecuperacion, CodigosDeRecuperacionAleatorios>();
        servicios.AddScoped<CompletarInicioDeSesion>();
        servicios.AddScoped<IManejador<IniciarActivacion, ActivacionIniciada>, IniciarActivacionManejador>();
        servicios.AddScoped<IManejador<ConfirmarActivacion, ActivacionConfirmada>, ConfirmarActivacionManejador>();
        servicios.AddScoped<IManejador<VerificarSegundoFactor, SinContenido>, VerificarSegundoFactorManejador>();
        servicios.AddScoped<IManejador<UsarCodigoDeRecuperacion, SinContenido>, UsarCodigoDeRecuperacionManejador>();
        servicios.AddScoped<IManejador<RestablecerSegundoFactor, SegundoFactorRestablecido>,
            RestablecerSegundoFactorManejador>();

        servicios.AddSingleton<IComandoDeConsola, CrearEmpresaInicialComando>();
        servicios.AddSingleton<IComandoDeConsola, CambiarModoDeInstalacionComando>();
        servicios.AddSingleton<IComandoDeConsola, RestablecerContrasenaComando>();
        servicios.AddSingleton<IComandoDeConsola, RestablecerSegundoFactorComando>();
    }

    public void MapearEndpoints(IEndpointRouteBuilder rutas)
    {
        rutas.MapearInstalacion();
        rutas.MapearSesion();
        rutas.MapearSeries();
        rutas.MapearBitacora();
        rutas.MapearPermisos();
        rutas.MapearModulos();
        rutas.MapearUsuarios();
        rutas.MapearEmpresa();
        rutas.MapearSucursales();
        rutas.MapearCertificados();
    }
}
