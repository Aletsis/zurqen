import PaginaConSecciones, { type GrupoDeSecciones } from '../../../compartido/componentes/PaginaConSecciones.tsx'
import { FACTURACION } from '../textos.ts'
import Facturas from './Facturas.tsx'

const GRUPOS: readonly GrupoDeSecciones[] = [
  {
    nombre: 'Facturas',
    secciones: [
      {
        ruta: 'facturas',
        nombre: 'Facturas',
        permisos: ['VerFacturas', 'Timbrar'],
        pagina: Facturas,
        conSubrutas: true,
      },
    ],
  },
]

/** Facturación: cada sección tiene su ruta y exige su permiso. */
export default function Facturacion() {
  return <PaginaConSecciones {...FACTURACION} grupos={GRUPOS} />
}
