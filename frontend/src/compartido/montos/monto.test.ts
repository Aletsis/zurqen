import { describe, expect, it } from 'vitest'
import { conComas, enPesos } from './monto.ts'

describe('montos en formato es-MX', () => {
  it('llevan coma de miles, dos decimales y los demás solo si hacen falta', () => {
    expect(enPesos('1234.50')).toBe('$1,234.50')
    expect(enPesos('5')).toBe('$5.00')
    expect(enPesos('0.123456')).toBe('$0.123456')
    expect(conComas('15999.90')).toBe('15,999.90')
    expect(conComas('1234567.891')).toBe('1,234,567.891')
  })

  it('no pierden precisión, como pasaría con un number', () => {
    expect(conComas('999999999999.123456')).toBe('999,999,999,999.123456')
  })
})
