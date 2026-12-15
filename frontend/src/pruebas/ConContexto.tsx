import type { ReactNode } from 'react'
import { type ContextoDeSesion, SesionContexto } from '../compartido/sesion/contexto.ts'

/** Envuelve un componente con un contexto de sesión de prueba. */
export function ConContexto({ valor, children }: { valor: ContextoDeSesion; children: ReactNode }) {
  return <SesionContexto value={valor}>{children}</SesionContexto>
}
