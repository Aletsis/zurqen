import { type ComponentType, useEffect, useId, useRef, useState } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { useSesion } from '../sesion/contexto.ts'
import { type Permiso, tieneAlguno } from '../sesion/permisos.ts'

export type Seccion = {
  ruta: string
  nombre: string
  /** La ve quien tiene al menos uno. */
  permisos: readonly Permiso[]
  pagina: ComponentType
  /** La página tiene sus propias rutas debajo de la suya, como "facturas/nueva". */
  conSubrutas?: boolean
}

/** Secciones del mismo tema, juntas en el submenú. */
export type GrupoDeSecciones = { nombre: string; secciones: readonly Seccion[] }

function Enlace({ ruta, seccion }: { ruta: string; seccion: Seccion }) {
  return (
    <li>
      <NavLink to={`${ruta}/${seccion.ruta}`} className="nav-link">
        {seccion.nombre}
      </NavLink>
    </li>
  )
}

/**
 * El submenú de un módulo, arriba de su contenido: un botón por grupo que despliega sus secciones. Con un solo grupo, sus
 * secciones van directo en la barra; así no hay que abrir nada para llegar a ellas.
 */
function Submenu({ ruta, nombre, grupos }: { ruta: string; nombre: string; grupos: readonly GrupoDeSecciones[] }) {
  const { pathname } = useLocation()
  const [abierto, setAbierto] = useState<string | null>(null)
  const barra = useRef<HTMLElement>(null)
  const id = useId()

  useEffect(() => {
    if (abierto === null) return
    const cerrarSiEsFuera = (e: Event) => {
      if (!barra.current?.contains(e.target as Node)) setAbierto(null)
    }
    document.addEventListener('pointerdown', cerrarSiEsFuera)
    document.addEventListener('focusin', cerrarSiEsFuera)
    return () => {
      document.removeEventListener('pointerdown', cerrarSiEsFuera)
      document.removeEventListener('focusin', cerrarSiEsFuera)
    }
  }, [abierto])

  if (grupos.length === 1) {
    return (
      <nav className="submenu" aria-label={nombre}>
        <ul>
          {grupos[0].secciones.map((s) => (
            <Enlace key={s.ruta} ruta={ruta} seccion={s} />
          ))}
        </ul>
      </nav>
    )
  }

  return (
    <nav className="submenu" aria-label={nombre} ref={barra}>
      <ul>
        {grupos.map((g, i) => {
          const desplegado = abierto === g.nombre
          const actual = g.secciones.some((s) => pathname.startsWith(`${ruta}/${s.ruta}`))
          return (
            <li
              key={g.nombre}
              onKeyDown={(e) => {
                if (e.key !== 'Escape' || !desplegado) return
                setAbierto(null)
                e.currentTarget.querySelector('button')?.focus()
              }}
            >
              <button
                type="button"
                className={actual ? 'nav-link active' : 'nav-link'}
                aria-expanded={desplegado}
                aria-controls={`${id}-${i}`}
                onClick={() => setAbierto(desplegado ? null : g.nombre)}
              >
                {g.nombre}
              </button>
              {/* Al elegir una sección se cierra, aunque sea la que ya se está viendo. */}
              <ul id={`${id}-${i}`} aria-label={g.nombre} hidden={!desplegado} onClick={() => setAbierto(null)}>
                {g.secciones.map((s) => (
                  <Enlace key={s.ruta} ruta={ruta} seccion={s} />
                ))}
              </ul>
            </li>
          )
        })}
      </ul>
    </nav>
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
      {secciones.map(({ ruta: propia, pagina: Pagina, conSubrutas }) => (
        <Route key={propia} path={conSubrutas ? `${propia}/*` : propia} element={<Pagina />} />
      ))}
      <Route path="*" element={<Navigate to={`${ruta}/${secciones[0].ruta}`} replace />} />
    </Routes>
  )
  if (secciones.length === 1) return rutas

  return (
    <>
      <Submenu ruta={ruta} nombre={nombre} grupos={visibles} />
      {rutas}
    </>
  )
}
