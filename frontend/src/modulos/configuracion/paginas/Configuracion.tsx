import PaginaConSecciones, { type Seccion } from '../../../compartido/componentes/PaginaConSecciones.tsx'
import { CONFIGURACION } from '../textos.ts'
import Bitacora from './Bitacora.tsx'
import Certificados from './Certificados.tsx'
import Empresa from './Empresa.tsx'
import FuncionesYPermisos from './FuncionesYPermisos.tsx'
import Modulos from './Modulos.tsx'
import Series from './Series.tsx'
import Sucursales from './Sucursales.tsx'
import Usuarios from './Usuarios.tsx'

const SECCIONES: readonly Seccion[] = [
  {
    ruta: 'empresa',
    nombre: 'Empresa',
    descripcion: 'Datos fiscales como en la constancia, logotipo y ajustes de la empresa.',
    permisos: ['ConfigurarEmpresa'],
    pagina: Empresa,
  },
  {
    ruta: 'sucursales',
    nombre: 'Sucursales',
    descripcion: 'Desde dónde opera la empresa y el código postal de expedición de cada lugar.',
    permisos: ['ConfigurarEmpresa'],
    pagina: Sucursales,
  },
  {
    ruta: 'series',
    nombre: 'Series de folios',
    descripcion: 'Cómo se numeran las cotizaciones, facturas, notas de crédito y pagos de cada sucursal.',
    permisos: ['AdministrarSeries'],
    pagina: Series,
  },
  {
    ruta: 'certificados',
    nombre: 'CSD y e.firma',
    descripcion: 'Los certificados del SAT con los que la empresa factura y descarga sus comprobantes.',
    permisos: ['ConfigurarCertificados'],
    pagina: Certificados,
  },
  {
    ruta: 'usuarios',
    nombre: 'Usuarios',
    descripcion: 'Quién entra a la empresa, sus datos, con qué funciones, y sus contraseñas temporales.',
    permisos: ['AdministrarUsuarios', 'EditarDatosDePersonas'],
    pagina: Usuarios,
  },
  {
    ruta: 'permisos',
    nombre: 'Funciones y permisos',
    descripcion: 'Qué puede hacer cada función en la empresa y a cuáles se exige segundo factor.',
    permisos: ['ConfigurarPermisos'],
    pagina: FuncionesYPermisos,
  },
  {
    ruta: 'modulos',
    nombre: 'Módulos',
    descripcion: 'Qué módulos usa la empresa: actívalos o desactívalos sin perder datos.',
    permisos: ['AdministrarModulos'],
    pagina: Modulos,
  },
  {
    ruta: 'bitacora',
    nombre: 'Bitácora',
    descripcion: 'Quién hizo qué y cuándo: cada entrada, salida y cambio de datos de la empresa.',
    permisos: ['VerBitacora'],
    pagina: Bitacora,
  },
]

/** Configuración (RF-NUC-03): cada sección tiene su ruta y exige su permiso. */
export default function Configuracion() {
  return <PaginaConSecciones {...CONFIGURACION} secciones={SECCIONES} />
}
