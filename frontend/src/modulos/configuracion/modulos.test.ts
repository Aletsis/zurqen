import { describe, expect, it } from 'vitest'
import { modulosDePrueba } from '../../pruebas/modulos.ts'
import { estadosDeModulos, impedimento } from './modulos.ts'

const estado = (clave: string, ...args: Parameters<typeof modulosDePrueba>) =>
  estadosDeModulos(modulosDePrueba(...args)).find((e) => e.modulo.clave === clave)!

describe('estado de cada módulo (RF-NUC-13)', () => {
  it('nombra sus dependencias, las que faltan y los activos que dependen de él', () => {
    expect(estado('facturacion')).toMatchObject({ necesita: ['Comercial'], faltan: ['Comercial'], loUsan: [] })
    expect(estado('facturacion', ['comercial'])).toMatchObject({ faltan: [] })
    expect(estado('comercial', ['comercial', 'facturacion'])).toMatchObject({ necesita: [], loUsan: ['Facturación'] })
    expect(estado('comercial', ['comercial'])).toMatchObject({ loUsan: [] })
  })

  it('una dependencia que no está en el catálogo se nombra por su clave', () => {
    const [unico] = estadosDeModulos([{ ...modulosDePrueba()[2], dependencias: ['almacenes'] }])

    expect(unico).toMatchObject({ necesita: ['almacenes'], faltan: ['almacenes'] })
  })

  it('explica por qué no se puede activar o desactivar', () => {
    expect(impedimento(estado('facturacion'))).toBe('Para activarlo, primero activa: Comercial.')
    expect(impedimento(estado('comercial', ['comercial', 'facturacion']))).toBe(
      'Para desactivarlo, primero desactiva: Facturación.',
    )
    expect(impedimento(estado('comercial', [], { comercial: { contratado: false } }))).toBe(
      'Tu plan no incluye este módulo.',
    )
  })

  it('no hay impedimento si se puede, ni para un módulo base', () => {
    expect(impedimento(estado('nucleo'))).toBeNull()
    expect(impedimento(estado('comercial'))).toBeNull()
    expect(impedimento(estado('comercial', ['comercial']))).toBeNull()
    expect(impedimento(estado('facturacion', ['comercial']))).toBeNull()
    expect(impedimento(estado('comercial', ['comercial'], { comercial: { contratado: false } }))).toBeNull()
  })
})
