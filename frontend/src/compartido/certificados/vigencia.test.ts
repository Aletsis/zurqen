import { describe, expect, it } from 'vitest'
import { certificadoDePrueba } from '../../pruebas/certificados.ts'
import { avisoDeVigencia, formatearDia } from './vigencia.ts'

describe('vigencia de los certificados (RF-NUC-07)', () => {
  it('muestra el día en el centro de México', () => {
    expect(formatearDia('2029-03-02T05:00:00+00:00')).toBe('1 de marzo de 2029')
  })

  it.each([
    [0, 'El CSD vence hoy. Renueva en el SAT y sube los archivos nuevos.'],
    [1, 'El CSD vence mañana. Renueva en el SAT y sube los archivos nuevos.'],
    [30, 'El CSD vence en 30 días, el 1 de marzo de 2029. Renueva en el SAT y sube los archivos nuevos.'],
  ])('a %i días de vencer lo dice', (diasParaVencer, texto) => {
    expect(avisoDeVigencia('El CSD', certificadoDePrueba({ estado: 'PorVencer', diasParaVencer }))).toBe(texto)
  })

  it('dice si ya venció o si es de otro RFC', () => {
    expect(avisoDeVigencia('La e.firma', certificadoDePrueba({ estado: 'Vencido', diasParaVencer: -3 }))).toBe(
      'La e.firma venció el 1 de marzo de 2029 y ya no sirve. Sube los archivos nuevos.',
    )
    expect(avisoDeVigencia('El CSD', certificadoDePrueba({ estado: 'DeOtroRfc' }))).toBe(
      'El CSD es del RFC ABC010101AB1, que ya no es el de la empresa. Sube los archivos del RFC actual.',
    )
  })

  it('si está vigente no dice nada', () => {
    expect(avisoDeVigencia('El CSD', certificadoDePrueba())).toBeNull()
  })
})
