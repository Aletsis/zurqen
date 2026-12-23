import type { ComponentType } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { useSesion } from '../sesion/contexto.ts'
import { type Permiso, tieneAlguno } from '../sesion/permisos.ts'

export type Seccion = {
  ruta: string
  nombre: string
  /** La ve quien tiene al menos uno. */
  permisos: readonly Permiso[]
  pagina: ComponentType
}

/** Secciones del mismo tema, juntas en el submenú. */
export type GrupoDeSecciones = { nombre: string; secciones: readonly Seccion[] }

/**
 * El submenú de un módulo, siempre a la vista: una lista por grupos y, en una ventana angosta, un selector con lo mismo
 * (los estilos muestran solo uno de los dos).
 */
function Submenu({ ruta, nombre, grupos }: { ruta: string; nombre: string; grupos: readonly GrupoDeSecciones[] }) {
  const { pathname } = useLocation()
  const navegar = useNavigate()

  return (
    <>
      <nav className="submenu" aria-label={nombre}>
        {grupos.map((g) => (
          <section key={g.nombre} aria-label={g.nombre}>
            <h2>{g.nombre}</h2>
            <ul>
              {g.secciones.map((s) => (
                <li key={s.ruta}>
                  <NavLink to={`${ruta}/${s.ruta}`} className="nav-link">
                    {s.nombre}
                  </NavLink>
                </li>
              ))}
            </ul>
          </section>
        ))}
      </nav>
      <label className="campo submenu-angosto">
        Sección de {nombre}
        <select value={pathname} onChange={(e) => void navegar(e.target.value)}>
          {grupos.map((g) => (
            <optgroup key={g.nombre} label={g.nombre}>
              {g.secciones.map((s) => (
                <option key={s.ruta} value={`${ruta}/${s.ruta}`}>
                  {s.nombre}
                </option>
              ))}
            </optgroup>
          ))}
        </select>
      </label>
    </>
  )
}

/**
 * Un módulo con varias pantallas (RF-NUC-03): cada una tiene su ruta y exige su permiso. El submenú solo muestra las que
 * la persona puede abrir, y no aparece si es una sola. La raíz del módulo, una ruta que no existe o una sin permiso
 * llevan a la primera.
 */
export default function PaginaConSecciones(props: {
  ruta: string
  nombre: string
  grupos: readonly GrupoDeSecciones[]
}) {
  const { ruta, nombre, grupos } = props
  const { estado } = useSesion()
  if (estado.tipo !== 'con-sesion') return null

  const visibles = grupos
    .map((g) => ({ ...g, secciones: g.secciones.filter((s) => tieneAlguno(estado.sesion, s.permisos)) }))
    .filter((g) => g.secciones.length > 0)
  const secciones = visibles.flatMap((g) => g.secciones)
  if (secciones.length === 0) {
    return (
      <>
        <h1>{nombre}</h1>
        <p className="subtitle">
          Tus funciones no te dan acceso a nada de {nombre}. Si lo necesitas, pídelo a alguien de Dirección.
        </p>
      </>
    )
  }

  const rutas = (
    <Routes>
      {secciones.map(({ ruta: propia, pagina: Pagina }) => (
        <Route key={propia} path={propia} element={<Pagina />} />
      ))}
      <Route path="*" element={<Navigate to={`${ruta}/${secciones[0].ruta}`} replace />} />
    </Routes>
  )
  if (secciones.length === 1) return rutas

  return (
    <div className="con-submenu">
      <Submenu ruta={ruta} nombre={nombre} grupos={visibles} />
      <div>{rutas}</div>
    </div>
  )
}
