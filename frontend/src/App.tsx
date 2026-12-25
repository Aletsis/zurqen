import { useEffect, useRef } from 'react'
import { Navigate, Outlet, Route, Routes, useLocation } from 'react-router-dom'
import ModuloInactivo from './compartido/componentes/ModuloInactivo.tsx'
import Navegacion from './compartido/componentes/Navegacion.tsx'
import ProveedorDeConsultas from './compartido/consultas/ProveedorDeConsultas.tsx'
import ActivarSegundoFactor from './compartido/sesion/ActivarSegundoFactor.tsx'
import CambiarContrasena from './compartido/sesion/CambiarContrasena.tsx'
import IniciarSesion from './compartido/sesion/IniciarSesion.tsx'
import MenuDeUsuario from './compartido/sesion/MenuDeUsuario.tsx'
import ProveedorDeSesion from './compartido/sesion/ProveedorDeSesion.tsx'
import { useSesion } from './compartido/sesion/contexto.ts'
import type { DefinicionDeModulo } from './compartido/modulos/definicion.ts'
import { estaActivo, modulosDelMenu } from './compartido/modulos/disponibles.ts'
import RutaProtegida, {
  RUTA_CAMBIAR_CONTRASENA,
  RUTA_INICIAR_SESION,
  RUTA_SEGUNDO_FACTOR,
} from './compartido/sesion/RutaProtegida.tsx'
import { modulos } from './modulos/index.ts'
import Inicio from './modulos/inicio/paginas/Inicio.tsx'

/**
 * Menú lateral y contenido: todo lo que se ve con una sesión. El menú oculta los módulos que la empresa no tiene
 * activos (RF-NUC-13) y aquellos para los que la persona no tiene permiso (RF-NUC-03). Cada cambio de página vuelve a leer la sesión, así un cambio de permisos o un segundo
 * factor que se volvió obligatorio aplica en el siguiente clic.
 */
function Principal() {
  const { estado, recargar } = useSesion()
  const { pathname } = useLocation()
  const primera = useRef(true)

  useEffect(() => {
    if (primera.current) {
      primera.current = false
      return
    }
    // Si falla, la pantalla sigue igual: la siguiente petición a la API dirá si la sesión venció.
    recargar().catch(() => {})
  }, [pathname, recargar])

  const sesion = estado.tipo === 'con-sesion' ? estado.sesion : null
  const visibles = sesion ? modulosDelMenu(sesion, modulos) : []

  return (
    <ProveedorDeConsultas key={`${sesion?.usuario.id}/${sesion?.empresa.id}`}>
      <div className="app">
        <Navegacion modulos={visibles} pie={<MenuDeUsuario />} />
        <main className="content">
          <Outlet />
        </main>
      </div>
    </ProveedorDeConsultas>
  )
}

/** Inicio con los mismos módulos que el menú. */
function PaginaDeInicio() {
  const { estado } = useSesion()
  return <Inicio modulos={estado.tipo === 'con-sesion' ? modulosDelMenu(estado.sesion, modulos) : []} />
}

/** La página del módulo si está activo en la empresa; si no, la explicación (la sesión se lee en cada clic). */
function PaginaDeModulo({ modulo }: { modulo: DefinicionDeModulo }) {
  const { estado } = useSesion()
  const { pagina: Pagina } = modulo
  if (estado.tipo === 'con-sesion' && !estaActivo(estado.sesion, modulo)) return <ModuloInactivo nombre={modulo.nombre} />
  return <Pagina />
}

export default function App() {
  return (
    <ProveedorDeSesion>
      <Routes>
        <Route path={RUTA_INICIAR_SESION} element={<IniciarSesion />} />
        <Route element={<RutaProtegida />}>
          <Route path={RUTA_CAMBIAR_CONTRASENA} element={<CambiarContrasena />} />
          <Route path={RUTA_SEGUNDO_FACTOR} element={<ActivarSegundoFactor />} />
          <Route element={<Principal />}>
            <Route path="/" element={<PaginaDeInicio />} />
            {modulos.map((m) => (
              <Route key={m.ruta} path={`${m.ruta}/*`} element={<PaginaDeModulo modulo={m} />} />
            ))}
            <Route path="*" element={<Navigate to="/" replace />} />
          </Route>
        </Route>
      </Routes>
    </ProveedorDeSesion>
  )
}
