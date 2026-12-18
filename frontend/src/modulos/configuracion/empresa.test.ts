import { describe, expect, it } from 'vitest'
import { BYTES_MAXIMOS_DEL_LOGOTIPO, problemaDelLogotipo, tieneRegimenDeCapital, tipoDePersona } from './empresa.ts'

describe('tipoDePersona (RF-NUC-06)', () => {
  it.each([
    ['ABC010101AB1', 'moral'],
    [' ABC010101AB1 ', 'moral'],
    ['ABCD010101AB1', 'fisica'],
    ['ABC010101AB', null],
    ['ABCDE010101AB1', null],
    ['', null],
  ])('%j es %s', (rfc, esperado) => {
    expect(tipoDePersona(rfc)).toBe(esperado)
  })
})

describe('tieneRegimenDeCapital', () => {
  it.each([
    'ABC S.A. de C.V.',
    'ABC SA DE CV',
    'ABC, S. A. DE C. V. ',
    'ABC S.A.',
    'ABC SAB de CV',
    'ABC S.A.P.I. DE C.V.',
    'ABC SAS',
    'ABC S. de R.L. de C.V.',
    'ABC S de RL',
    'ABC S DE RL DE MI',
    'ABC S DE RL DE IP',
    'ABC S.C.',
    'ABC SC DE RL',
    'ABC A.C.',
    'ABC S EN C',
  ])('avisa con %j', (nombre) => {
    expect(tieneRegimenDeCapital(nombre)).toBe(true)
  })

  it.each(['ABC', 'GRUPO ACEROS', 'GRUPO SCOTT', 'CASA', 'GRUPO DE CV', 'SA', 'SA DE CV COMERCIAL', 'ANA LÓPEZ PAZ', 'ABC X A DE C', ''])(
    'no avisa con %j',
    (nombre) => {
      expect(tieneRegimenDeCapital(nombre)).toBe(false)
    },
  )
})

describe('problemaDelLogotipo (RF-NUC-10)', () => {
  it('acepta PNG y JPEG de hasta 1 MB', () => {
    expect(BYTES_MAXIMOS_DEL_LOGOTIPO).toBe(1_048_576)
    expect(problemaDelLogotipo({ type: 'image/png', size: 1_048_576 })).toBeNull()
    expect(problemaDelLogotipo({ type: 'image/jpeg', size: 1 })).toBeNull()
  })

  it('explica por qué no sirve', () => {
    expect(problemaDelLogotipo({ type: 'image/svg+xml', size: 1 })).toBe('El logotipo debe ser una imagen PNG o JPEG.')
    expect(problemaDelLogotipo({ type: 'image/png', size: 1_048_577 })).toBe('El logotipo no puede pesar más de 1 MB.')
  })
})
