import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { useSesion } from './contexto.ts'

export const RUTA_INICIAR_SESION = '/iniciar-sesion'
export const RUTA_CAMBIAR_CONTRASENA = '/cambiar-contrasena'

/**
 * Sin sesión, manda a iniciar sesión y recuerda a dónde se quería ir. Con una contraseña temporal, solo deja
 * llegar a la pantalla para cambiarla (el servidor también niega lo demás).
 */
export default function RutaProtegida() {
  const { estado } = useSesion()
  const { pathname } = useLocation()

  if (estado.tipo === 'cargando') {
    return (
      <p className="cargando" role="status">
        Cargando…
      </p>
    )
  }

  if (estado.tipo === 'sin-sesion') {
    return <Navigate to={RUTA_INICIAR_SESION} replace state={{ desde: pathname }} />
  }

  if (estado.sesion.debeCambiarContrasena && pathname !== RUTA_CAMBIAR_CONTRASENA) {
    return <Navigate to={RUTA_CAMBIAR_CONTRASENA} replace />
  }

  return <Outlet />
}
