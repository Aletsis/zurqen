import { type MockInstance, beforeEach, describe, expect, it, vi } from 'vitest'
import { sesionDePrueba } from '../../pruebas/sesion.ts'
import { cambiarContrasena, cerrarSesion, iniciarSesion, obtenerSesion } from './api.ts'

let fetch: MockInstance<typeof globalThis.fetch>
const peticion = () => fetch.mock.calls[0][0] as Request

describe('API de sesión', () => {
  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch')
  })

  it('obtiene la sesión actual', async () => {
    fetch.mockResolvedValue(Response.json(sesionDePrueba()))

    await expect(obtenerSesion()).resolves.toEqual(sesionDePrueba())
    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/sesion')
  })

  it('sin sesión (401) regresa null', async () => {
    fetch.mockResolvedValue(Response.json({ detail: 'Inicia sesión para continuar.' }, { status: 401 }))

    await expect(obtenerSesion()).resolves.toBeNull()
  })

  it('otro error al obtener la sesión se lanza con su mensaje', async () => {
    fetch.mockResolvedValue(Response.json({ detail: 'Falla interna.' }, { status: 500 }))

    await expect(obtenerSesion()).rejects.toThrow('Falla interna.')
  })

  it('inicia sesión con correo y contraseña', async () => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await iniciarSesion('ana@empresa.mx', 'una frase larga')

    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/sesion')
    expect(await peticion().json()).toEqual({ correo: 'ana@empresa.mx', contrasena: 'una frase larga' })
  })

  it('un inicio rechazado lanza el mensaje del servidor', async () => {
    fetch.mockResolvedValue(
      Response.json({ detail: 'El correo o la contraseña no son correctos.' }, { status: 401 }),
    )

    await expect(iniciarSesion('a@b.mx', 'x')).rejects.toMatchObject({
      status: 401,
      message: 'El correo o la contraseña no son correctos.',
    })
  })

  it('cierra la sesión', async () => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await cerrarSesion()

    expect(peticion().method).toBe('DELETE')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/sesion')
  })

  it('cambia la contraseña', async () => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await cambiarContrasena('la temporal', 'la nueva larga')

    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/sesion/contrasena')
    expect(await peticion().json()).toEqual({ contrasenaActual: 'la temporal', contrasenaNueva: 'la nueva larga' })
  })
})
