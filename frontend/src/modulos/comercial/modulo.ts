import type { DefinicionDeModulo } from '../../compartido/modulos/definicion.ts'
import Comercial from './paginas/Comercial.tsx'
import { COMERCIAL } from './textos.ts'

export const comercial: DefinicionDeModulo = {
  ...COMERCIAL,
  clave: 'comercial',
  // Quien no tiene ninguno no ve Comercial en el menú (RF-NUC-03).
  permisos: ['VerClientes', 'AdministrarClientes', 'VerProductos', 'AdministrarProductos', 'CambiarPrecios'],
  pagina: Comercial,
}
