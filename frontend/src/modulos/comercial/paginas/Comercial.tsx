import PaginaConSecciones, { type GrupoDeSecciones } from '../../../compartido/componentes/PaginaConSecciones.tsx'
import { COMERCIAL } from '../textos.ts'
import Clientes from './Clientes.tsx'
import Productos from './Productos.tsx'

const GRUPOS: readonly GrupoDeSecciones[] = [
  {
    nombre: 'Catálogos',
    secciones: [
      { ruta: 'clientes', nombre: 'Clientes', permisos: ['VerClientes', 'AdministrarClientes'], pagina: Clientes },
      {
        ruta: 'productos',
        nombre: 'Productos y servicios',
        permisos: ['VerProductos', 'AdministrarProductos', 'CambiarPrecios'],
        pagina: Productos,
      },
    ],
  },
]

/** Comercial: cada sección tiene su ruta y exige su permiso. */
export default function Comercial() {
  return <PaginaConSecciones {...COMERCIAL} grupos={GRUPOS} />
}
