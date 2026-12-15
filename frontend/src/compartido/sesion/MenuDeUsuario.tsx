import { NavLink } from 'react-router-dom'
import { RUTA_CAMBIAR_CONTRASENA } from './RutaProtegida.tsx'
import { useSesion } from './contexto.ts'

/** Pie del menú: quién tiene la sesión, en qué empresa, y cómo salir. */
export default function MenuDeUsuario() {
  const { estado, cerrar } = useSesion()
  if (estado.tipo !== 'con-sesion') return null
  const { usuario, empresa } = estado.sesion

  return (
    <div className="usuario" aria-label="Sesión">
      <div className="usuario-datos">
        <strong>{usuario.nombre}</strong>
        <span>{empresa.razonSocial}</span>
      </div>
      <NavLink to={RUTA_CAMBIAR_CONTRASENA} className="nav-link">
        Cambiar contraseña
      </NavLink>
      <button type="button" className="nav-link boton-enlace" onClick={() => void cerrar()}>
        Cerrar sesión
      </button>
    </div>
  )
}
