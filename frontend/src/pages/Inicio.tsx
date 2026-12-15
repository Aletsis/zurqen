import { useEffect, useState } from 'react'
import { API_URL, apiGet } from '../api/client.ts'

type Salud = { estado: string; version: string }

type EstadoApi =
  | { tipo: 'cargando' }
  | { tipo: 'ok'; salud: Salud }
  | { tipo: 'error'; mensaje: string }

export default function Inicio() {
  const [estado, setEstado] = useState<EstadoApi>({ tipo: 'cargando' })

  useEffect(() => {
    const ctrl = new AbortController()
    apiGet<Salud>('/health', ctrl.signal)
      .then((salud) => setEstado({ tipo: 'ok', salud }))
      .catch((e: unknown) => {
        if (ctrl.signal.aborted) return
        setEstado({ tipo: 'error', mensaje: e instanceof Error ? e.message : String(e) })
      })
    return () => ctrl.abort()
  }, [])

  return (
    <>
      <h1>Inicio</h1>
      <p className="subtitle">Cotización, facturación CFDI 4.0 y contabilidad en una sola plataforma.</p>
      <div className="card">
        <strong>API:</strong> {API_URL} —{' '}
        {estado.tipo === 'cargando' && 'conectando…'}
        {estado.tipo === 'ok' && (
          <span className="status-ok">
            {estado.salud.estado} (v{estado.salud.version})
          </span>
        )}
        {estado.tipo === 'error' && <span className="status-error">sin conexión ({estado.mensaje})</span>}
      </div>
    </>
  )
}
