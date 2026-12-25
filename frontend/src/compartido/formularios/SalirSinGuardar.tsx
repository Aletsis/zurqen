import { useBeforeUnload, useBlocker } from 'react-router-dom'
import Dialogo from '../componentes/Dialogo.tsx'

/**
 * Pregunta antes de perder lo capturado: al ir a otra página de ZURQEN, con un diálogo; al cerrar o recargar la pestaña, con el
 * aviso del navegador. `activo` es si hay algo sin guardar que no se está guardando ya.
 */
export default function SalirSinGuardar({ activo }: { activo: boolean }) {
  const salida = useBlocker(({ currentLocation, nextLocation }) => activo && currentLocation.pathname !== nextLocation.pathname)
  useBeforeUnload((e) => {
    if (activo) e.preventDefault()
  })

  if (salida.state !== 'blocked') return null
  const { proceed, reset } = salida
  return (
    <Dialogo titulo="¿Salir sin guardar?" onCerrar={reset}>
      <p>Se va a perder lo que capturaste.</p>
      <div className="acciones">
        <button type="button" className="boton" onClick={reset}>
          Seguir aquí
        </button>
        <button type="button" className="boton-secundario" onClick={proceed}>
          Salir sin guardar
        </button>
      </div>
    </Dialogo>
  )
}
