import { type MockInstance, beforeEach, describe, expect, it, vi } from 'vitest'
import { FUNCIONES, matrizDePrueba } from '../../pruebas/permisos.ts'
import { type PermisosDeFuncion, cambiarPermisos, obtenerPermisos } from './api.ts'

let fetch: MockInstance<typeof globalThis.fetch>
const peticion = () => fetch.mock.calls[0][0] as Request

describe('API de permisos (RF-NUC-03)', () => {
  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch')
  })

  it('obtiene la matriz de la empresa', async () => {
    fetch.mockResolvedValue(Response.json(matrizDePrueba()))

    await expect(obtenerPermisos()).resolves.toEqual(matrizDePrueba())
    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/permisos')
  })

  it('cambia las funciones indicadas con el encabezado anti-CSRF y regresa la matriz nueva', async () => {
    const nueva = matrizDePrueba({ Ventas: ['VerFacturas'] })
    fetch.mockResolvedValue(Response.json(nueva))
    const funciones: PermisosDeFuncion[] = [
      { funcionId: FUNCIONES.Ventas.id, permisos: ['VerFacturas'], segundoFactorObligatorio: true },
    ]

    await expect(cambiarPermisos(funciones)).resolves.toEqual(nueva)
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/permisos')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual({ funciones })
  })

  it('un candado (422) se lanza con el mensaje del servidor', async () => {
    fetch.mockResolvedValue(
      Response.json({ detail: 'El segundo factor siempre es obligatorio para Dirección.' }, { status: 422 }),
    )

    await expect(cambiarPermisos([])).rejects.toThrow('El segundo factor siempre es obligatorio para Dirección.')
  })
})
