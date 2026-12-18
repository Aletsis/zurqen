using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Zurqen.Compartido.Endpoints;
using Zurqen.Compartido.Infraestructura;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Infraestructura.Autenticacion;

/// <summary>
/// Sesión con ASP.NET Core Identity y cookie (S1, D3): <c>HttpOnly</c>, <c>SameSite=Strict</c>, <c>Secure</c> fuera de
/// desarrollo (RNF-SEG-01), 60 minutos de inactividad y bloqueo de 15 minutos tras 5 intentos de contraseña o de
/// código (RNF-SEG-04). Con segundo factor (D6), la contraseña solo abre un inicio pendiente de 5 minutos.
/// </summary>
public static class RegistroDeAutenticacion
{
    /// <summary>Solo exige sesión: para consultar la sesión y cambiar la contraseña temporal.</summary>
    public const string PoliticaDeSesion = "Sesion";

    /// <summary>Sesión sin contraseña temporal, aunque falte el segundo factor obligatorio: para activarlo (D6).</summary>
    public const string PoliticaDeActivacion = "ActivarSegundoFactor";

    /// <summary>Límite de peticiones por IP para iniciar sesión y cambiar la contraseña.</summary>
    public const string LimiteDeCredenciales = "credenciales";

    /// <summary>Peticiones por minuto y por IP a <see cref="LimiteDeCredenciales"/>; 10 si no se configura.</summary>
    public const string ClaveDeLimitePorMinuto = "Zurqen:Sesion:IntentosPorMinutoPorIp";

    public const string NombreDeCookie = "zurqen_sesion";

    /// <summary>Cookie del inicio que espera el segundo factor: solo lleva a la persona, la empresa y su sello.</summary>
    public const string NombreDeCookieDelSegundoFactor = "zurqen_segundo_factor";

    /// <summary>Tiempo para escribir el código después de la contraseña.</summary>
    public static readonly TimeSpan InicioPendiente = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan Inactividad = TimeSpan.FromMinutes(60);

    public static readonly TimeSpan Bloqueo = TimeSpan.FromMinutes(15);

    public const int IntentosAntesDelBloqueo = 5;

    /// <summary>Cada cuánto se revisa el sello de seguridad de la cookie contra la base de datos.</summary>
    public static readonly TimeSpan RevisionDelSello = TimeSpan.FromMinutes(5);

    public const string MensajeDeLimite =
        "Hiciste demasiados intentos seguidos. Espera un minuto y vuelve a intentarlo.";

    public static void AgregarAutenticacion(this IServiceCollection servicios)
    {
        servicios.AddIdentityCore<UsuarioDeIdentidad>(o =>
            {
                o.Password.RequiredLength = ReglasDeContrasena.LongitudMinima;
                o.Password.RequireDigit = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Password.RequiredUniqueChars = 1;
                o.Lockout.MaxFailedAccessAttempts = IntentosAntesDelBloqueo;
                o.Lockout.DefaultLockoutTimeSpan = Bloqueo;
                o.Lockout.AllowedForNewUsers = true;
                // El correo lo valida el dominio; Identity no debe rechazar caracteres válidos en un correo.
                o.User.AllowedUserNameCharacters = string.Empty;
            })
            .AddUserStore<AlmacenDeUsuarios>()
            .AddSignInManager();
        servicios.Replace(ServiceDescriptor.Scoped<ILookupNormalizer, NormalizadorDeCorreos>());

        servicios.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        servicios.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
            .Configure<IHostEnvironment>((o, entorno) =>
            {
                o.Cookie.Name = NombreDeCookie;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.Cookie.SecurePolicy = entorno.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                o.ExpireTimeSpan = Inactividad;
                o.SlidingExpiration = true;
                o.Events.OnValidatePrincipal = ValidarSesionAsync;
            });
        servicios.AddOptions<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme)
            .Configure<IHostEnvironment>((o, entorno) =>
            {
                o.Cookie.Name = NombreDeCookieDelSegundoFactor;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.Cookie.SecurePolicy = entorno.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                o.ExpireTimeSpan = InicioPendiente;
                o.SlidingExpiration = false;
            });
        servicios.Configure<SecurityStampValidatorOptions>(o =>
        {
            o.ValidationInterval = RevisionDelSello;
            o.OnRefreshingPrincipal = ConservarClaimsDeSesion;
        });

        var sesionCompleta = new AuthorizationPolicyBuilder()
            .AddRequirements(new RequisitoDeSesion(), new RequisitoSinContrasenaTemporal(), new RequisitoDeSegundoFactor())
            .Build();
        // Solo las políticas: el evaluador HTTP lo agrega la API (el Worker no tiene endpoints ni enrutamiento).
        servicios.AddAuthorizationCore(o =>
        {
            o.DefaultPolicy = sesionCompleta;
            // Lo que no declara otra cosa exige sesión: un endpoint nuevo nace protegido.
            o.FallbackPolicy = sesionCompleta;
            o.AddPolicy(PoliticaDeSesion, p => p.RequireAuthenticatedUser());
            o.AddPolicy(PoliticaDeActivacion, p => p.AddRequirements(
                new RequisitoDeSesion(), new RequisitoSinContrasenaTemporal()));
        });
        servicios.Replace(ServiceDescriptor.Singleton<IAuthorizationPolicyProvider, ProveedorDePoliticas>());
        servicios.AddSingleton<IAuthorizationHandler, RequisitoDeSesion>();
        servicios.AddSingleton<IAuthorizationHandler, RequisitoSinContrasenaTemporal>();
        // Por petición: lee a la persona y su membresía con RLS.
        servicios.AddScoped<IAuthorizationHandler, ManejadorDelSegundoFactor>();
        // Después del segundo factor: si faltan los dos, el 403 explica primero que hay que activarlo. El módulo inactivo
        // va antes que el permiso: no tiene caso pedir un permiso de un módulo que la empresa no usa.
        servicios.AddScoped<IAuthorizationHandler, ManejadorDeModuloActivo>();
        servicios.AddScoped<IAuthorizationHandler, ManejadorDePermisos>();
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddSingleton<IAuthorizationMiddlewareResultHandler, RespuestasDeAutorizacion>();

        servicios.AddRateLimiter(_ => { });
        servicios.AddOptions<RateLimiterOptions>().Configure<IConfiguration>((o, configuracion) =>
        {
            var porMinuto = configuracion.GetValue(ClaveDeLimitePorMinuto, 10);
            o.AddPolicy(LimiteDeCredenciales, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1) }));
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (contexto, _) => new ValueTask(TypedResults.Problem(
                    title: "Demasiados intentos",
                    detail: MensajeDeLimite,
                    statusCode: StatusCodes.Status429TooManyRequests)
                .ExecuteAsync(contexto.HttpContext));
        });
    }

    /// <summary>
    /// Antes de revisar el sello, fija a la persona de la cookie como usuario actual: RLS solo le deja leer su propia
    /// fila. Si la cookie ya no vale, la petición sigue como anónima.
    /// </summary>
    public static async Task ValidarSesionAsync(CookieValidatePrincipalContext contexto)
    {
        var usuarioActual = contexto.HttpContext.RequestServices.GetRequiredService<UsuarioActual>();
        if (Guid.TryParse(contexto.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            usuarioActual.Establecer(usuarioId);
        }

        await SecurityStampValidator.ValidatePrincipalAsync(contexto);
        if (contexto.Principal is null)
        {
            usuarioActual.Olvidar();
        }
    }

    /// <summary>Al renovar la cookie, Identity arma claims nuevos: se conservan la empresa y la contraseña temporal.</summary>
    public static Task ConservarClaimsDeSesion(SecurityStampRefreshingPrincipalContext contexto)
    {
        var identidad = (ClaimsIdentity)contexto.NewPrincipal!.Identity!;
        identidad.AddClaims(contexto.CurrentPrincipal!.Claims
            .Where(c => c.Type is ClaimsDeSesion.Empresa or ClaimsDeSesion.DebeCambiarContrasena));
        return Task.CompletedTask;
    }
}
