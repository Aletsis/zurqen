import { API_URL, api } from '../../compartido/api/cliente.ts'
import { exigir } from '../../compartido/api/errores.ts'
import type { components } from '../../compartido/api/esquema.ts'
import type { Certificado } from '../../compartido/certificados/api.ts'

export type MatrizDePermisos = components['schemas']['MatrizDePermisosDto']
export type PermisosDeFuncion = components['schemas']['PermisosDeFuncion']

/** Catálogo de permisos y funciones de la empresa activa con sus permisos (RF-NUC-03); exige ConfigurarPermisos. */
export const obtenerPermisos = (signal?: AbortSignal): Promise<MatrizDePermisos> =>
  exigir(api.GET('/api/v1/nucleo/permisos', { signal }))

/** Cada función indicada (por id) queda con exactamente esos permisos; regresa la matriz resultante. */
export const cambiarPermisos = (funciones: PermisosDeFuncion[]): Promise<MatrizDePermisos> =>
  exigir(api.PUT('/api/v1/nucleo/permisos', { body: { funciones } }))

export type NuevaFuncion = components['schemas']['CrearFuncion']

/** Con `plantilla` null empieza sin permisos. Las tres de abajo también regresan la matriz resultante. */
export const crearFuncion = (nueva: NuevaFuncion): Promise<MatrizDePermisos> =>
  exigir(api.POST('/api/v1/nucleo/permisos/funciones', { body: nueva }))

export const renombrarFuncion = (id: string, nombre: string): Promise<MatrizDePermisos> =>
  exigir(api.PUT('/api/v1/nucleo/permisos/funciones/{id}', { params: { path: { id } }, body: { nombre } }))

/** El servidor la niega (422) si es Dirección o si alguien la tiene. */
export const eliminarFuncion = (id: string): Promise<MatrizDePermisos> =>
  exigir(api.DELETE('/api/v1/nucleo/permisos/funciones/{id}', { params: { path: { id } } }))

export type UsuarioDeEmpresa = components['schemas']['UsuarioDeEmpresaDto']
export type FuncionAsignable = components['schemas']['FuncionAsignableDto']
export type PaginaDeUsuarios = components['schemas']['PaginaOfUsuarioDeEmpresaDto']
export type UsuarioCreado = components['schemas']['UsuarioCreadoDto']
export type NuevoUsuario = components['schemas']['CrearUsuario']
export type DatosDeUsuario = components['schemas']['DatosDeUsuario']
export type AjustesDeEmpresa = components['schemas']['AjustesDeEmpresaDto']

/**
 * Personas de la empresa activa, activas o no, en orden de alta (RF-NUC-03); exige AdministrarUsuarios o
 * EditarDatosDePersonas.
 */
export const listarUsuarios = (cursor?: string, signal?: AbortSignal): Promise<PaginaDeUsuarios> =>
  exigir(api.GET('/api/v1/nucleo/usuarios', { params: { query: { cursor } }, signal }))

/** Funciones de la empresa que se pueden asignar, sin exigir ConfigurarPermisos. */
export const listarFuncionesAsignables = (signal?: AbortSignal): Promise<FuncionAsignable[]> =>
  exigir(api.GET('/api/v1/nucleo/usuarios/funciones', { signal }))

/** Alta con contraseña temporal: la respuesta es la única vez que se puede ver. */
export const crearUsuario = (nuevo: NuevoUsuario): Promise<UsuarioCreado> =>
  exigir(api.POST('/api/v1/nucleo/usuarios', { body: nuevo }))

/**
 * Nombre, apellidos, número de empleado y exactamente estas funciones (RF-NUC-11); exige EditarDatosDePersonas. Se
 * mandan todos los datos: un campo vacío borra el apellido materno o el número.
 */
export const editarUsuario = (id: string, datos: DatosDeUsuario): Promise<UsuarioDeEmpresa> =>
  exigir(api.PUT('/api/v1/nucleo/usuarios/{id}', { params: { path: { id } }, body: datos }))

export type Empresa = components['schemas']['EmpresaDto']
export type EstimuloFronterizo = components['schemas']['EstimuloFronterizo']
export type DatosFiscales = components['schemas']['CambiarDatosFiscales']

/** Datos fiscales y logotipo de la empresa activa (RF-NUC-06, RF-NUC-10); exige ConfigurarEmpresa. */
export const obtenerEmpresa = (signal?: AbortSignal): Promise<Empresa> =>
  exigir(api.GET('/api/v1/nucleo/empresa', { signal }))

/** El servidor revisa el RFC, el domicilio, y el régimen y el código postal en los catálogos del SAT (400 por campo). */
export const cambiarDatosFiscales = (datos: DatosFiscales): Promise<Empresa> =>
  exigir(api.PUT('/api/v1/nucleo/empresa', { body: datos }))

/** Sube o reemplaza el logotipo: PNG o JPEG de hasta 1 MB. */
export const cambiarLogotipo = (archivo: File): Promise<Empresa> =>
  exigir(
    api.PUT('/api/v1/nucleo/empresa/logotipo', {
      // El tipo generado describe un binario como texto; lo que viaja es el archivo, en multipart/form-data.
      body: { archivo: archivo as unknown as string },
      bodySerializer: () => {
        const formulario = new FormData()
        formulario.append('archivo', archivo)
        return formulario
      },
    }),
  )

/** Dirección de la imagen; la versión hace que el navegador pida la nueva al cambiarla. */
export const urlDelLogotipo = (version: string): string =>
  `${API_URL}/api/v1/nucleo/empresa/logotipo?v=${encodeURIComponent(version)}`

/** Como lo nombra la ruta de la API. */
export type TipoDeCertificado = 'csd' | 'efirma'

/**
 * Sube o reemplaza el CSD o la e.firma (RF-NUC-07, RF-NUC-08); exige ConfigurarCertificados. 400 por campo si falta un
 * archivo o no es lo que dice ser, y 422 si no sirve para la empresa o la contraseña no abre la llave.
 */
export const subirCertificado = (
  tipo: TipoDeCertificado,
  certificado: File | undefined,
  llave: File | undefined,
  contrasena: string,
): Promise<Certificado> =>
  exigir(
    api.POST(`/api/v1/nucleo/certificados/${tipo}` as const, {
      // El tipo generado describe un binario como texto; lo que viaja son los archivos, en multipart/form-data.
      body: { contrasena },
      bodySerializer: () => {
        const formulario = new FormData()
        if (certificado) formulario.append('certificado', certificado)
        if (llave) formulario.append('llave', llave)
        formulario.append('contrasena', contrasena)
        return formulario
      },
    }),
  )

/** Enciende o apaga "El número de empleado es obligatorio" en la empresa activa; exige ConfigurarEmpresa. */
export const cambiarNumeroDeEmpleadoObligatorio = (obligatorio: boolean): Promise<AjustesDeEmpresa> =>
  exigir(api.PUT('/api/v1/nucleo/empresa/numero-de-empleado-obligatorio', { body: { obligatorio } }))

/** Le quita el acceso a la empresa y cierra sus sesiones. */
export const desactivarUsuario = (id: string): Promise<UsuarioDeEmpresa> =>
  exigir(api.POST('/api/v1/nucleo/usuarios/{id}/desactivar', { params: { path: { id } } }))

/** Genera una contraseña temporal; la anterior deja de servir. */
export const restablecerContrasena = (id: string): Promise<string> =>
  exigir(api.POST('/api/v1/nucleo/usuarios/{id}/restablecer-contrasena', { params: { path: { id } } })).then(
    (r) => r.contrasenaTemporal,
  )

/** Quita el segundo factor de otra persona y cierra sus sesiones (RF-NUC-02). */
export const restablecerSegundoFactor = (id: string): Promise<UsuarioDeEmpresa> =>
  exigir(api.POST('/api/v1/nucleo/usuarios/{id}/restablecer-segundo-factor', { params: { path: { id } } }))

export type RegistroDeBitacora = components['schemas']['RegistroDeBitacoraDto']
export type PaginaDeBitacora = components['schemas']['PaginaOfRegistroDeBitacoraDto']
export type FiltrosDeBitacora = components['schemas']['FiltrosDeBitacoraDto']
/** Filtros de la consulta: `desde` se incluye y `hasta` no, en ISO 8601; los ausentes no filtran. */
export type FiltroDeBitacora = { usuario?: string; accion?: string; desde?: string; hasta?: string }

/** Bitácora de la empresa activa, del más reciente al más antiguo (RF-NUC-05); exige VerBitacora. */
export const listarBitacora = (
  filtro: FiltroDeBitacora,
  cursor?: string,
  signal?: AbortSignal,
): Promise<PaginaDeBitacora> =>
  exigir(api.GET('/api/v1/nucleo/bitacora', { params: { query: { ...filtro, cursor } }, signal }))

/** Personas de la empresa y acciones registradas, para los filtros; exige VerBitacora. */
export const obtenerFiltrosDeBitacora = (signal?: AbortSignal): Promise<FiltrosDeBitacora> =>
  exigir(api.GET('/api/v1/nucleo/bitacora/filtros', { signal }))

export type Modulo = components['schemas']['ModuloDto']

/** Módulos de la plataforma con su estado en la empresa activa (RF-NUC-13); exige AdministrarModulos. */
export const listarModulos = (signal?: AbortSignal): Promise<Modulo[]> =>
  exigir(api.GET('/api/v1/nucleo/modulos', { signal }))

/**
 * Activa o desactiva un módulo; regresa todos con su estado nuevo. El servidor exige las dependencias activas para
 * activar y ningún dependiente activo para desactivar (422 con la lista).
 */
export const cambiarModulo = (clave: string, activo: boolean): Promise<Modulo[]> =>
  exigir(api.PUT('/api/v1/nucleo/modulos/{clave}', { params: { path: { clave } }, body: { activo } }))

export type Sucursal = components['schemas']['SucursalDto']
export type PaginaDeSucursales = components['schemas']['PaginaOfSucursalDto']
/** Lo que se captura de una sucursal; el servidor valida y pasa la clave a mayúsculas. */
export type DatosDeSucursal = components['schemas']['CrearSucursal']

/** Sucursales de la empresa activa, activas o no, en orden de alta (RF-NUC-14); exige ConfigurarEmpresa. */
export const listarSucursales = (cursor?: string, signal?: AbortSignal): Promise<PaginaDeSucursales> =>
  exigir(api.GET('/api/v1/nucleo/sucursales', { params: { query: { cursor } }, signal }))

export const crearSucursal = (datos: DatosDeSucursal): Promise<Sucursal> =>
  exigir(api.POST('/api/v1/nucleo/sucursales', { body: datos }))

export const editarSucursal = (id: string, datos: DatosDeSucursal): Promise<Sucursal> =>
  exigir(api.PUT('/api/v1/nucleo/sucursales/{id}', { params: { path: { id } }, body: datos }))

/** El servidor la niega si es la única activa (422). */
export const desactivarSucursal = (id: string): Promise<Sucursal> =>
  exigir(api.POST('/api/v1/nucleo/sucursales/{id}/desactivar', { params: { path: { id } } }))

export const activarSucursal = (id: string): Promise<Sucursal> =>
  exigir(api.POST('/api/v1/nucleo/sucursales/{id}/activar', { params: { path: { id } } }))

/** Todas las sucursales, para elegir una; las lee quien tiene ConfigurarEmpresa o AdministrarSeries. */
export async function listarTodasLasSucursales(signal?: AbortSignal): Promise<Sucursal[]> {
  const todas: Sucursal[] = []
  let cursor: string | undefined
  do {
    const pagina = await listarSucursales(cursor, signal)
    todas.push(...pagina.elementos)
    cursor = pagina.siguienteCursor ?? undefined
  } while (cursor)
  return todas
}

export type Serie = components['schemas']['SerieDto']
export type TipoDeDocumento = components['schemas']['TipoDocumento']
export type PaginaDeSeries = components['schemas']['PaginaOfSerieDto']
/** Lo que se captura de una serie nueva; el servidor valida y pasa el prefijo a mayúsculas. */
export type DatosDeSerie = { sucursalId: string; tipoDocumento: TipoDeDocumento; prefijo: string }

/** Series de la empresa activa, activas o no, en orden de alta (RF-NUC-09); exige AdministrarSeries. */
export const listarSeries = (sucursalId?: string, cursor?: string, signal?: AbortSignal): Promise<PaginaDeSeries> =>
  exigir(api.GET('/api/v1/nucleo/series', { params: { query: { sucursalId, cursor } }, signal }))

export const crearSerie = (datos: DatosDeSerie): Promise<Serie> =>
  exigir(api.POST('/api/v1/nucleo/series', { body: datos }))

/** El servidor lo niega si la serie ya tiene folios tomados (422). */
export const cambiarPrefijoDeSerie = (id: string, prefijo: string): Promise<Serie> =>
  exigir(api.PUT('/api/v1/nucleo/series/{id}', { params: { path: { id } }, body: { prefijo } }))

/** La que se propone para su tipo de documento en su sucursal; la anterior deja de serlo. */
export const elegirSeriePredeterminada = (id: string): Promise<Serie> =>
  exigir(api.POST('/api/v1/nucleo/series/{id}/predeterminada', { params: { path: { id } } }))

/** El servidor la niega si es la predeterminada y hay otra activa de su tipo en la sucursal (422). */
export const desactivarSerie = (id: string): Promise<Serie> =>
  exigir(api.POST('/api/v1/nucleo/series/{id}/desactivar', { params: { path: { id } } }))

export const activarSerie = (id: string): Promise<Serie> =>
  exigir(api.POST('/api/v1/nucleo/series/{id}/activar', { params: { path: { id } } }))
