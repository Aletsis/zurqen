import type { Permiso } from '../compartido/sesion/permisos.ts'
import type { MatrizDePermisos } from '../modulos/configuracion/api.ts'

type Plantilla = 'Ventas' | 'Administracion' | 'Direccion'

/** Catálogo como lo regresa la API (el orden en que se muestra). */
export const CATALOGO: MatrizDePermisos['catalogo'] = [
  { permiso: 'ConfigurarEmpresa', grupo: 'Empresa', nombre: 'Configurar la empresa', descripcion: 'Datos fiscales.' },
  {
    permiso: 'ConfigurarCertificados',
    grupo: 'Empresa',
    nombre: 'Configurar CSD y e.firma',
    descripcion: 'Certificados del SAT.',
  },
  {
    permiso: 'AdministrarModulos',
    grupo: 'Empresa',
    nombre: 'Administrar módulos',
    descripcion: 'Activar y desactivar módulos.',
  },
  {
    permiso: 'AdministrarUsuarios',
    grupo: 'Usuarios y seguridad',
    nombre: 'Administrar usuarios',
    descripcion: 'Altas y bajas.',
  },
  {
    permiso: 'EditarDatosDePersonas',
    grupo: 'Usuarios y seguridad',
    nombre: 'Editar datos de personas',
    descripcion: 'Nombre, número de empleado y funciones.',
  },
  {
    permiso: 'ConfigurarPermisos',
    grupo: 'Usuarios y seguridad',
    nombre: 'Configurar funciones y permisos',
    descripcion: 'Esta pantalla.',
  },
  { permiso: 'VerBitacora', grupo: 'Usuarios y seguridad', nombre: 'Ver la bitácora', descripcion: 'Quién hizo qué.' },
  {
    permiso: 'AdministrarSeries',
    grupo: 'Facturación',
    nombre: 'Administrar series de folios',
    descripcion: 'Series y folios.',
  },
  { permiso: 'VerFacturas', grupo: 'Facturación', nombre: 'Ver facturas', descripcion: 'Consultar facturas.' },
  { permiso: 'Timbrar', grupo: 'Facturación', nombre: 'Timbrar facturas', descripcion: 'Enviar al PAC.' },
  { permiso: 'Cancelar', grupo: 'Facturación', nombre: 'Cancelar facturas', descripcion: 'Cancelar ante el SAT.' },
  { permiso: 'ConfigurarPac', grupo: 'Facturación', nombre: 'Configurar PAC', descripcion: 'Con qué se timbra.' },
  {
    permiso: 'ConfigurarTextosDelPdf',
    grupo: 'Facturación',
    nombre: 'Configurar textos del PDF',
    descripcion: 'Qué dicen las facturas.',
  },
]

export const FUNCIONES: Readonly<Record<Plantilla, { id: string; nombre: string }>> = {
  Ventas: { id: '01a27fb5-0000-7000-8000-000000000001', nombre: 'Ventas' },
  Administracion: { id: '01a27fb5-0000-7000-8000-000000000002', nombre: 'Administración' },
  Direccion: { id: '01a27fb5-0000-7000-8000-000000000003', nombre: 'Dirección' },
}

const CANDADOS: readonly Permiso[] = [
  'ConfigurarEmpresa',
  'ConfigurarCertificados',
  'AdministrarModulos',
  'AdministrarUsuarios',
  'ConfigurarPermisos',
]
const DE_ADMINISTRACION: readonly Permiso[] = [
  'VerBitacora',
  'AdministrarSeries',
  'VerFacturas',
  'Timbrar',
  'Cancelar',
  'ConfigurarTextosDelPdf',
]

const predeterminado = (plantilla: Plantilla | null, permiso: Permiso) =>
  plantilla === 'Direccion' || (plantilla === 'Administracion' && DE_ADMINISTRACION.includes(permiso))

const funcion = (
  id: string,
  nombre: string,
  plantilla: Plantilla | null,
  extra: readonly Permiso[] = [],
  segundoFactor = false,
): MatrizDePermisos['funciones'][number] => ({
  id,
  nombre,
  plantilla,
  permisos: CATALOGO.map(({ permiso }) => ({
    permiso,
    concedido: predeterminado(plantilla, permiso) || extra.includes(permiso),
    predeterminado: predeterminado(plantilla, permiso),
    conCandado: plantilla === 'Direccion' && CANDADOS.includes(permiso),
  })),
  segundoFactor: { obligatorio: plantilla === 'Direccion' || segundoFactor, conCandado: plantilla === 'Direccion' },
})

/** Una función que la empresa agregó sin plantilla. */
export const ALMACEN = { id: '01a27fb5-0000-7000-8000-000000000004', nombre: 'Almacén' }

/**
 * Matriz como la regresa la API: las tres funciones de sistema con lo que da su plantilla, más lo que se indique
 * concedido de más. Con `conAlmacen`, agrega una función sin plantilla.
 */
export function matrizDePrueba(
  extra: Partial<Record<Plantilla, readonly Permiso[]>> = {},
  segundoFactor: Partial<Record<Plantilla, boolean>> = {},
  conAlmacen = false,
): MatrizDePermisos {
  const plantillas: Plantilla[] = ['Ventas', 'Administracion', 'Direccion']
  return {
    catalogo: CATALOGO,
    funciones: [
      ...plantillas.map((p) => funcion(FUNCIONES[p].id, FUNCIONES[p].nombre, p, extra[p], segundoFactor[p])),
      ...(conAlmacen ? [funcion(ALMACEN.id, ALMACEN.nombre, null)] : []),
    ],
  }
}
