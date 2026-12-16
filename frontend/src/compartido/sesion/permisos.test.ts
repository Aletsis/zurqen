import { describe, expect, it } from 'vitest'
import { sesionDePrueba } from '../../pruebas/sesion.ts'
import { tieneAlguno } from './permisos.ts'

describe('permisos de la sesión (RF-NUC-03)', () => {
  const ventas = sesionDePrueba({ permisos: ['VerFacturas'] })

  it('sin permisos pedidos, cualquiera puede', () => {
    expect(tieneAlguno(sesionDePrueba({ permisos: [] }))).toBe(true)
    expect(tieneAlguno(sesionDePrueba({ permisos: [] }), [])).toBe(true)
  })

  it('basta uno de los permisos pedidos', () => {
    expect(tieneAlguno(ventas, ['ConfigurarPermisos', 'VerFacturas'])).toBe(true)
    expect(tieneAlguno(ventas, ['ConfigurarPermisos', 'VerBitacora'])).toBe(false)
  })
})
