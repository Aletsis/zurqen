import type { DefinicionDeModulo } from '../../compartido/modulos/definicion.ts'
import FacturasPorAtender from './FacturasPorAtender.tsx'
import Facturacion from './paginas/Facturacion.tsx'
import { FACTURACION } from './textos.ts'

export const facturacion: DefinicionDeModulo = {
  ...FACTURACION,
  clave: 'facturacion',
  permisos: ['VerFacturas', 'Timbrar'],
  pagina: Facturacion,
  contador: FacturasPorAtender,
}
