import type { ReactNode } from 'react'
import ProveedorDeConsultas from '../compartido/consultas/ProveedorDeConsultas.tsx'
import { type ContextoDeSesion, SesionContexto } from '../compartido/sesion/contexto.ts'

/** Envuelve un componente con un contexto de sesión de prueba y consultas sin nada en memoria. */
export function ConContexto({ valor, children }: { valor: ContextoDeSesion; children: ReactNode }) {
  return (
    <SesionContexto value={valor}>
      <ProveedorDeConsultas>{children}</ProveedorDeConsultas>
    </SesionContexto>
  )
}
