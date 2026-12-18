import type { ComponentType, ReactNode } from 'react'
import { Link, Navigate, Route, Routes } from 'react-router-dom'
import { useSesion } from '../sesion/contexto.ts'
import { type Permiso, tieneAlguno } from '../sesion/permisos.ts'

export type Seccion = {
  ruta: string
  nombre: string
  descripcion: string
  /** La ve quien tiene al menos uno. */
  permisos: readonly Permiso[]
  pagina: ComponentType
}

/** Solo muestra la sección a quien tiene su permiso; a los demás los regresa al inicio del módulo. */
function ConPermiso(props: { permisos: readonly Permiso[]; inicio: string; children: ReactNode }) {
  const { estado } = useSesion()
  const puede = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, props.permisos)
  return puede ? props.children : <Navigate to={props.inicio} replace />
}

function Inicio({ nombre, descripcion, secciones }: { nombre: string; descripcion: string; secciones: readonly Seccion[] }) {
  const { estado } = useSesion()
  const visibles = secciones.filter((s) => estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, s.permisos))

  return (
    <>
      <h1>{nombre}</h1>
      <p className="subtitle">{descripcion}</p>
      <ul className="secciones">
        {visibles.map((s) => (
          <li key={s.ruta} className="card">
            <Link to={s.ruta}>{s.nombre}</Link>
            <p>{s.descripcion}</p>
          </li>
        ))}
      </ul>
    </>
  )
}

/** Un módulo con varias pantallas (RF-NUC-03): su inicio las lista, y cada una tiene su ruta y exige su permiso. */
export default function PaginaConSecciones(props: {
  ruta: string
  nombre: string
  descripcion: string
  secciones: readonly Seccion[]
}) {
  const { ruta: inicio, nombre, descripcion, secciones } = props
  return (
    <Routes>
      <Route index element={<Inicio nombre={nombre} descripcion={descripcion} secciones={secciones} />} />
      {secciones.map(({ ruta, permisos, pagina: Pagina }) => (
        <Route
          key={ruta}
          path={ruta}
          element={
            <ConPermiso permisos={permisos} inicio={inicio}>
              <Pagina />
            </ConPermiso>
          }
        />
      ))}
      <Route path="*" element={<Navigate to={inicio} replace />} />
    </Routes>
  )
}
