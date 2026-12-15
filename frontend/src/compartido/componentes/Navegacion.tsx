import { NavLink } from 'react-router-dom'
import type { DefinicionDeModulo } from '../modulos/definicion.ts'

type Props = { modulos: readonly DefinicionDeModulo[] }

export default function Navegacion({ modulos }: Props) {
  return (
    <nav className="sidebar" aria-label="Módulos">
      <div className="brand">ZURQEN</div>
      <NavLink to="/" end className="nav-link">
        Inicio
      </NavLink>
      {modulos.map((m) => (
        <NavLink key={m.ruta} to={m.ruta} className="nav-link">
          {m.nombre}
          {m.version === 'V2' && <span className="etiqueta">V2</span>}
        </NavLink>
      ))}
    </nav>
  )
}
