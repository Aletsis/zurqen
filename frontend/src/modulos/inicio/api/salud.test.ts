import { describe, expect, it, vi } from 'vitest'
import { api } from '../../../compartido/api/cliente.ts'
import { obtenerSalud } from './salud.ts'

describe('obtenerSalud', () => {
  it('consulta /health con la señal de cancelación y regresa el estado', async () => {
    const salud = { estado: 'ok', version: '0.1.0', baseDeDatos: 'ok' }
    const get = vi.spyOn(api, 'GET').mockResolvedValue({ data: salud, response: new Response() } as never)
    const signal = new AbortController().signal

    await expect(obtenerSalud(signal)).resolves.toEqual(salud)
    expect(get).toHaveBeenCalledWith('/health', { signal })
  })
})
