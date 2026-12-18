import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { useSesion } from '../sesion/contexto.ts'
import { tieneAlguno } from '../sesion/permisos.ts'
import { CONSULTA_DE_CERTIFICADOS, obtenerCertificados } from './api.ts'
import { avisoDeVigencia } from './vigencia.ts'

/** Configuración › CSD y e.firma; la ruta vive aquí para no importar Configuración desde lo compartido. */
export const RUTA_DE_CERTIFICADOS = '/configuracion/certificados'

function Avisos() {
  const { data } = useQuery({
    queryKey: CONSULTA_DE_CERTIFICADOS,
    queryFn: ({ signal }) => obtenerCertificados(signal),
  })
  const avisos = [
    data?.csd && avisoDeVigencia('El CSD', data.csd),
    data?.eFirma && avisoDeVigencia('La e.firma', data.eFirma),
  ].filter((aviso) => !!aviso)

  if (avisos.length === 0) return null
  return (
    <div className="aviso" role="status">
      {avisos.map((aviso) => (
        <p key={aviso}>{aviso}</p>
      ))}
      <Link to={RUTA_DE_CERTIFICADOS}>Ir a CSD y e.firma</Link>
    </div>
  )
}

/**
 * RF-NUC-07: avisa en el inicio que el CSD o la e.firma están por vencer, a quien puede cambiarlos. Si no se pudieron
 * consultar no dice nada: la pantalla de CSD y e.firma muestra el motivo.
 */
export default function AvisoDeCertificados() {
  const { estado } = useSesion()
  const puede = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, ['ConfigurarCertificados'])
  return puede ? <Avisos /> : null
}
