import PaginaConSecciones, { type GrupoDeSecciones } from '../../../compartido/componentes/PaginaConSecciones.tsx'
import ConfiguracionDeTextos from '../../facturacion/paginas/ConfiguracionDeTextos.tsx'
import ConfiguracionDelPac from '../../facturacion/paginas/ConfiguracionDelPac.tsx'
import { CONFIGURACION } from '../textos.ts'
import Bitacora from './Bitacora.tsx'
import Certificados from './Certificados.tsx'
import Empresa from './Empresa.tsx'
import FuncionesYPermisos from './FuncionesYPermisos.tsx'
import Modulos from './Modulos.tsx'
import NumeroDeEmpleado from './NumeroDeEmpleado.tsx'
import Series from './Series.tsx'
import Sucursales from './Sucursales.tsx'
import Usuarios from './Usuarios.tsx'

const GRUPOS: readonly GrupoDeSecciones[] = [
  {
    nombre: 'Empresa',
    secciones: [
      { ruta: 'empresa', nombre: 'Datos fiscales y logotipo', permisos: ['ConfigurarEmpresa'], pagina: Empresa },
      { ruta: 'sucursales', nombre: 'Sucursales', permisos: ['ConfigurarEmpresa'], pagina: Sucursales },
    ],
  },
  {
    nombre: 'Facturación',
    secciones: [
      { ruta: 'certificados', nombre: 'CSD y e.firma', permisos: ['ConfigurarCertificados'], pagina: Certificados },
      { ruta: 'series', nombre: 'Series de folios', permisos: ['AdministrarSeries'], pagina: Series },
      // Los dos que siguen son de Facturación: sin el módulo activo, la sesión no trae su permiso.
      { ruta: 'pac', nombre: 'PAC', permisos: ['ConfigurarPac'], pagina: ConfiguracionDelPac },
      {
        ruta: 'textos-del-pdf',
        nombre: 'Textos del PDF',
        permisos: ['ConfigurarTextosDelPdf'],
        pagina: ConfiguracionDeTextos,
      },
    ],
  },
  {
    nombre: 'Personas y accesos',
    secciones: [
      {
        ruta: 'usuarios',
        nombre: 'Usuarios',
        permisos: ['AdministrarUsuarios', 'EditarDatosDePersonas'],
        pagina: Usuarios,
      },
      { ruta: 'permisos', nombre: 'Funciones y permisos', permisos: ['ConfigurarPermisos'], pagina: FuncionesYPermisos },
      {
        ruta: 'numero-de-empleado',
        nombre: 'Número de empleado obligatorio',
        permisos: ['ConfigurarEmpresa'],
        pagina: NumeroDeEmpleado,
      },
    ],
  },
  {
    nombre: 'Sistema',
    secciones: [
      { ruta: 'modulos', nombre: 'Módulos', permisos: ['AdministrarModulos'], pagina: Modulos },
      { ruta: 'bitacora', nombre: 'Bitácora', permisos: ['VerBitacora'], pagina: Bitacora },
    ],
  },
]

/** Configuración (RF-NUC-03): cada sección tiene su ruta y exige su permiso. */
export default function Configuracion() {
  return <PaginaConSecciones {...CONFIGURACION} grupos={GRUPOS} />
}
