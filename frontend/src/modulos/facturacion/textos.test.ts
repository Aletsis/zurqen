import { describe, expect, it } from 'vitest'
import { enDia, enDiaYHora, enHoraDeExpedicion, nombreDelImpuesto, nombreDelTraslado } from './textos.ts'

describe('textos de Facturación', () => {
  it('nombran cada impuesto con su tasa', () => {
    expect(nombreDelTraslado('002', '0.160000')).toBe('IVA 16 %')
    expect(nombreDelTraslado('002', '0.000000')).toBe('IVA 0 %')
    expect(nombreDelTraslado('003', '0.265000')).toBe('IEPS 26.5 %')
    expect(nombreDelTraslado('002', null)).toBe('IVA exento')
    expect(nombreDelImpuesto('001')).toBe('ISR')
    expect(nombreDelImpuesto('009')).toBe('009')
  })

  it('las fechas son las de México', () => {
    expect(enDia('2026-12-23T05:30:00Z')).toBe('22 dic 2026')
    expect(enDiaYHora(new Date(2027, 0, 5, 10, 11).toISOString())).toMatch(/^5 ene 2027, 10:11\sa\.\s?m\.$/)
  })

  it('la hora de expedición se muestra como va en el CFDI', () => {
    expect(enHoraDeExpedicion('2026-12-31T23:05:09')).toMatch(/^31 dic 2026, 11:05\sp\.\s?m\.$/)
  })
})
