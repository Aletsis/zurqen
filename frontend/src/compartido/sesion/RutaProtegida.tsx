import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { useSesion } from './contexto.ts'

export const RUTA_INICIAR_SESION = '/iniciar-sesion'
export const RUTA_CAMBIAR_CONTRASENA = '/cambiar-contrasena'
export const RUTA_SEGUNDO_FACTOR = '/segundo-factor'

/**
 * Sin sesión, manda a iniciar sesión y recuerda a dónde se quería ir, salvo si la persona la cerró a propósito: quien
 * entre después (quizá otra persona, con otros permisos) llega a Inicio. Con una contraseña temporal, solo deja
 * llegar a la pantalla para cambiarla; si su función exige el segundo factor y no lo tiene, solo a la de activarlo
 * (el servidor también niega lo demás).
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

  if (estado.tipo !== 'con-sesion') {
    // Stryker disable next-line ConditionalExpression: equivalente; en 'segundo-factor' no existe `cerrada`.
    const recordar = !(estado.tipo === 'sin-sesion' && estado.cerrada)
    return <Navigate to={RUTA_INICIAR_SESION} replace state={recordar ? { desde: pathname } : null} />
  }

  if (estado.sesion.debeCambiarContrasena) {
    return pathname === RUTA_CAMBIAR_CONTRASENA ? <Outlet /> : <Navigate to={RUTA_CAMBIAR_CONTRASENA} replace />
  }

  if (estado.sesion.segundoFactor.debeActivar && pathname !== RUTA_SEGUNDO_FACTOR) {
    return <Navigate to={RUTA_SEGUNDO_FACTOR} replace />
  }

  return <Outlet />
}
