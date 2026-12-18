import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useRetrasado } from './useRetrasado.ts'

describe('useRetrasado', () => {
  beforeEach(() => void vi.useFakeTimers())
  afterEach(() => void vi.useRealTimers())

  const avanzar = (ms: number) => act(() => vi.advanceTimersByTime(ms))

  it('regresa el valor cuando deja de cambiar por 300 ms', () => {
    const { result, rerender } = renderHook(({ valor }) => useRetrasado(valor), { initialProps: { valor: '' } })
    rerender({ valor: 'a' })
    avanzar(299)
    expect(result.current).toBe('')

    // Otra tecla reinicia la espera.
    rerender({ valor: 'ac' })
    avanzar(299)
    expect(result.current).toBe('')

    avanzar(1)
    expect(result.current).toBe('ac')
  })

  it('usa la espera que se le pide', () => {
    const { result, rerender } = renderHook(({ valor }) => useRetrasado(valor, 50), { initialProps: { valor: 1 } })
    rerender({ valor: 2 })
    avanzar(50)

    expect(result.current).toBe(2)
  })
})
