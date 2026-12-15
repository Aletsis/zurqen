import { describe, expect, it } from 'vitest'
import { modulos } from './index.ts'

describe('módulos registrados', () => {
  it('siguen el orden del menú', () => {
    expect(modulos.map((m) => m.nombre)).toEqual(['Comercial', 'Facturación', 'Impuestos', 'Contabilidad', 'Configuración'])
  })

  it('tienen rutas únicas de primer nivel', () => {
    const rutas = modulos.map((m) => m.ruta)

    expect(new Set(rutas).size).toBe(rutas.length)
    for (const ruta of rutas) expect(ruta).toMatch(/^\/[a-z]+$/)
  })

  it('solo Contabilidad llega en la V2; los demás, en la V1', () => {
    expect(modulos.filter((m) => m.version === 'V2').map((m) => m.ruta)).toEqual(['/contabilidad'])
    expect(modulos.filter((m) => m.version === 'V1')).toHaveLength(modulos.length - 1)
  })

  it.each(modulos.map((m) => [m.nombre, m] as const))('%s tiene descripción y sprints del plan', (_nombre, modulo) => {
    expect(modulo.descripcion).toMatch(/^[A-ZÁÉÍÓÚ].{20,}\.$/)
    expect(modulo.sprints).toMatch(/^S\d+ (a|y) S\d+$/)
  })
})
