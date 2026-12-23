import type { ReactNode } from 'react'
import { NavLink } from 'react-router-dom'
import type { DefinicionDeModulo } from '../modulos/definicion.ts'

type Props = {
  modulos: readonly DefinicionDeModulo[]
  /** Lo que va al final del menú, por ejemplo la sesión. */
  pie?: ReactNode
}

export default function Navegacion({ modulos, pie }: Props) {
  return (
    <nav className="sidebar" aria-label="Módulos">
      <div className="brand">ZURQEN</div>
      <NavLink to="/" end className="nav-link">
        Inicio
      </NavLink>
      {modulos.map(({ ruta, nombre, version, contador: Contador }) => (
        <NavLink key={ruta} to={ruta} className="nav-link">
          {nombre}
          {version === 'V2' && <span className="etiqueta">V2</span>}
          {Contador && <Contador />}
        </NavLink>
      ))}
      {pie}
    </nav>
  )
}
