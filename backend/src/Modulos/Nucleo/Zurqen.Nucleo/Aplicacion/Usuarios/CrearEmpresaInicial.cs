using Zurqen.Compartido.Aplicacion;
using Zurqen.Compartido.Dominio;
using Zurqen.Nucleo.Aplicacion.Empresas;
using Zurqen.Nucleo.Aplicacion.Funciones;
using Zurqen.Nucleo.Aplicacion.Modulos;
using Zurqen.Nucleo.Aplicacion.Sesion;
using Zurqen.Nucleo.Aplicacion.Sucursales;
using Zurqen.Nucleo.Contratos.Bitacora;
using Zurqen.Nucleo.Dominio.Bitacora;
using Zurqen.Nucleo.Dominio.Empresas;
using Zurqen.Nucleo.Dominio.Funciones;
using Zurqen.Nucleo.Dominio.Modulos;
using Zurqen.Nucleo.Dominio.Sucursales;
using Zurqen.Nucleo.Dominio.Usuarios;

namespace Zurqen.Nucleo.Aplicacion.Usuarios;

/// <summary>
/// Alta de una empresa y de su primera persona de Dirección con una contraseña temporal (comando
/// <c>crear-empresa-inicial</c> del Worker, S1 D10). La empresa nace con sus funciones de sistema (Ventas,
/// Administración y Dirección) y con la sucursal "Matriz" (RF-NUC-14); las demás personas las da de alta Dirección (PR 7).
/// </summary>
/// <param name="Modulos">
/// Claves, separadas por comas, de los módulos que nacen activos además de los base (RF-NUC-13).
/// </param>
public sealed record CrearEmpresaInicial(
    string? Rfc,
    string? RazonSocial,
    string? RegimenFiscal,
    string? CodigoPostal,
    string? Correo,
    string? Nombre,
    string? ApellidoPaterno,
    string? ApellidoMaterno,
    string? Modulos = null);

/// <summary>La empresa recién creada y su persona de Dirección, para la bitácora (RF-NUC-05). Sin la contraseña.</summary>
public sealed record EmpresaEnBitacora(
    string Rfc,
    string RazonSocial,
    string RegimenFiscal,
    string CodigoPostal,
    SucursalEnBitacora Sucursal,
    IReadOnlyList<string> Modulos,
    PersonaDeDireccionEnBitacora Direccion);

public sealed record PersonaDeDireccionEnBitacora(
    Guid Id, string Nombre, string ApellidoPaterno, string? ApellidoMaterno, string Correo);

public sealed record EmpresaInicialCreada(Guid EmpresaId, Guid UsuarioId, string Correo, string ContrasenaTemporal);

public sealed class CrearEmpresaInicialManejador(
    IEmpresasRepositorio empresas,
    IUsuariosRepositorio usuarios,
    IMembresiasRepositorio membresias,
    IFuncionesRepositorio funciones,
    ISucursalesRepositorio sucursales,
    ReglasDeModulos reglasDeModulos,
    IModulosDeEmpresaRepositorio modulos,
    IModulosContratados contratados,
    IActivacionDeEmpresa activacion,
    IContrasenas contrasenas,
    IGeneradorDeContrasenas generador,
    IBitacora bitacora,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
    : IManejador<CrearEmpresaInicial, EmpresaInicialCreada>
{
    public async Task<Resultado<EmpresaInicialCreada>> ManejarAsync(CrearEmpresaInicial comando, CancellationToken ct)
    {
        var empresa = Empresa.Crear(comando.Rfc, comando.RazonSocial, comando.RegimenFiscal, comando.CodigoPostal);
        var usuario = Usuario.Crear(comando.Correo, comando.Nombre, comando.ApellidoPaterno, comando.ApellidoMaterno);
        var iniciales = reglasDeModulos.ParaEmpresaNueva(comando.Modulos);
        if (ErrorDeValidacion.Unir(empresa.Error, usuario.Error, iniciales.Error) is { } invalido)
        {
            return invalido;
        }

        foreach (var manifiesto in iniciales.Valor)
        {
            if (!await contratados.IncluyeAsync(manifiesto.Clave, ct))
            {
                return new ErrorDeRegla(MensajesDeModulos.NoContratado);
            }
        }

        if (await usuarios.ExisteCorreoAsync(usuario.Valor.Correo, ct))
        {
            return new ErrorDeConflicto($"Ya existe una persona con el correo {usuario.Valor.Correo}.");
        }

        var contrasenaTemporal = generador.Generar();
        usuario.Valor.AsignarContrasenaTemporal(contrasenas.Cifrar(usuario.Valor, contrasenaTemporal));
        var deSistema = Funcion.DeSistema();
        var membresia = Membresia.Crear(usuario.Valor.Id, deSistema.Where(f => f.EsDireccion).Select(f => f.Id)).Valor;

        // RLS exige que la empresa de cada fila nueva sea la activa, incluida la propia empresa.
        activacion.Activar(empresa.Valor.Id);
        empresas.Agregar(empresa.Valor);
        foreach (var funcion in deSistema)
        {
            funciones.Agregar(funcion);
        }

        var matriz = Sucursal.Matriz(empresa.Valor);
        sucursales.Agregar(matriz);
        foreach (var manifiesto in iniciales.Valor)
        {
            modulos.Agregar(ModuloDeEmpresa.Activar(manifiesto.Clave, reloj.GetUtcNow(), null));
        }

        usuarios.Agregar(usuario.Valor);
        membresias.Agregar(membresia);
        var e = empresa.Valor;
        var u = usuario.Valor;
        bitacora.Registrar(
            AccionesDelNucleo.EmpresaCreada,
            AccionesDelNucleo.EntidadEmpresa,
            e.Id,
            null,
            new EmpresaEnBitacora(
                e.Rfc.Valor, e.RazonSocial, e.RegimenFiscal, e.CodigoPostal, SucursalEnBitacora.De(matriz),
                iniciales.Valor.Select(m => m.Clave).ToList(),
                new PersonaDeDireccionEnBitacora(u.Id, u.Nombre, u.ApellidoPaterno, u.ApellidoMaterno, u.Correo.Valor)));

        var guardado = await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return guardado.Error switch
        {
            null => new EmpresaInicialCreada(
                empresa.Valor.Id, usuario.Valor.Id, usuario.Valor.Correo.Valor, contrasenaTemporal),
            ErrorDeConflicto => new ErrorDeConflicto(
                $"Ya existe una empresa con el RFC {empresa.Valor.Rfc} o una persona con el correo {usuario.Valor.Correo}."),
            var otro => otro,
        };
    }
}
