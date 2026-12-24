import type { DefinicionDeModulo } from '../../compartido/modulos/definicion.ts'
import FacturasPorAtender from './FacturasPorAtender.tsx'
import Facturacion from './paginas/Facturacion.tsx'
import { FACTURACION } from './textos.ts'

export const facturacion: DefinicionDeModulo = {
  ...FACTURACION,
  clave: 'facturacion',
  version: 'V1',
  sprints: 'S3 a S5',
  permisos: ['VerFacturas', 'Timbrar', 'ConfigurarPac'],
  pagina: Facturacion,
  contador: FacturasPorAtender,
}
