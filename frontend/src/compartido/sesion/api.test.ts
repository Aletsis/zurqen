import { type MockInstance, beforeEach, describe, expect, it, vi } from 'vitest'
import { sesionDePrueba } from '../../pruebas/sesion.ts'
import {
  cambiarContrasena,
  cerrarSesion,
  confirmarActivacion,
  iniciarActivacion,
  iniciarSesion,
  obtenerSesion,
  usarCodigoDeRecuperacion,
  verificarSegundoFactor,
} from './api.ts'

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

  it('inicia sesión con correo y contraseña y dice si falta el segundo factor', async () => {
    fetch.mockResolvedValue(Response.json({ requiereSegundoFactor: true }))

    await expect(iniciarSesion('ana@empresa.mx', 'una frase larga')).resolves.toEqual({ requiereSegundoFactor: true })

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

  it.each([
    ['verifica el código de la app', () => verificarSegundoFactor('123456'), 'verificacion'],
    ['usa un código de recuperación', () => usarCodigoDeRecuperacion('abcde-fghjk'), 'recuperacion'],
  ])('%s', async (_, llamar, ruta) => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await llamar()

    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(`/api/v1/nucleo/sesion/segundo-factor/${ruta}`)
    expect(Object.keys(await peticion().json())).toEqual(['codigo'])
  })

  it('un código rechazado lanza el mensaje del campo', async () => {
    fetch.mockResolvedValue(
      Response.json({ title: 'Uno o más datos no son válidos.', errors: { codigo: ['El código no es correcto.'] } }, { status: 400 }),
    )

    await expect(verificarSegundoFactor('000000')).rejects.toMatchObject({
      status: 400,
      errores: { codigo: ['El código no es correcto.'] },
    })
  })

  it('inicia la activación y regresa la URI y la clave', async () => {
    const activacion = { uri: 'otpauth://totp/ZURQEN:ana?secret=ABCD', clave: 'ABCD' }
    fetch.mockResolvedValue(Response.json(activacion))

    await expect(iniciarActivacion()).resolves.toEqual(activacion)
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/sesion/segundo-factor/activacion')
  })

  it('confirma la activación con el código y regresa los códigos de recuperación', async () => {
    fetch.mockResolvedValue(Response.json({ codigosDeRecuperacion: ['uno', 'dos'] }))

    await expect(confirmarActivacion('123456')).resolves.toEqual({ codigosDeRecuperacion: ['uno', 'dos'] })
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/sesion/segundo-factor/activacion/confirmar')
    expect(await peticion().json()).toEqual({ codigo: '123456' })
  })
})
