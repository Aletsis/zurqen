import type { DefinicionDeModulo } from '../../compartido/modulos/definicion.ts'
import Configuracion from './paginas/Configuracion.tsx'
import { CONFIGURACION } from './textos.ts'

export const configuracion: DefinicionDeModulo = {
  ...CONFIGURACION,
  clave: 'nucleo',
  // Quien no tiene ninguno no ve Configuración en el menú (RF-NUC-03).
  permisos: [
    'ConfigurarEmpresa',
    'ConfigurarCertificados',
    'AdministrarModulos',
    'AdministrarUsuarios',
    'EditarDatosDePersonas',
    'ConfigurarPermisos',
    'AdministrarSeries',
    'ConfigurarPac',
    'ConfigurarTextosDelPdf',
    'VerBitacora',
  ],
  pagina: Configuracion,
}
