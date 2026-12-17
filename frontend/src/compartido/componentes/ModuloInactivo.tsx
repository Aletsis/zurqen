import { Link } from 'react-router-dom'
import { useSesion } from '../sesion/contexto.ts'
import { tieneAlguno } from '../sesion/permisos.ts'

/** Configuración › Módulos; la ruta vive aquí para no importar Configuración desde lo compartido. */
export const RUTA_DE_MODULOS = '/configuracion/modulos'

/**
 * Lo que se ve al abrir la dirección de un módulo que la empresa no tiene activo (RF-NUC-13): el menú ya no lo muestra,
 * pero alguien pudo guardar el enlace. Quien administra los módulos puede ir a activarlo.
 */
export default function ModuloInactivo({ nombre }: { nombre: string }) {
  const { estado } = useSesion()
  const administra = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, ['AdministrarModulos'])

  return (
    <>
      <h1>{nombre}</h1>
      <div className="card">
        <p>El módulo {nombre} no está activo en esta empresa.</p>
        {administra ? (
          <Link to={RUTA_DE_MODULOS}>Actívalo en Configuración › Módulos</Link>
        ) : (
          <p>Pide a Dirección que lo active en Configuración › Módulos.</p>
        )}
      </div>
    </>
  )
}
