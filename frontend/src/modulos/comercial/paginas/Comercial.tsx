import PaginaConSecciones, { type Seccion } from '../../../compartido/componentes/PaginaConSecciones.tsx'
import { COMERCIAL } from '../textos.ts'
import Clientes from './Clientes.tsx'

const SECCIONES: readonly Seccion[] = [
  {
    ruta: 'clientes',
    nombre: 'Clientes',
    descripcion: 'A quién le cotizas y facturas, con los datos de su constancia de situación fiscal.',
    permisos: ['VerClientes', 'AdministrarClientes'],
    pagina: Clientes,
  },
]

/** Comercial: cada sección tiene su ruta y exige su permiso. */
export default function Comercial() {
  return <PaginaConSecciones {...COMERCIAL} secciones={SECCIONES} />
}
