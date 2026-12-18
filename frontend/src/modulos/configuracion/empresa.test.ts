import { describe, expect, it } from 'vitest'
import { BYTES_MAXIMOS_DEL_LOGOTIPO, problemaDelLogotipo } from './empresa.ts'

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
