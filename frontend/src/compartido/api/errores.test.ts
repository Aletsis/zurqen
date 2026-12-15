import { describe, expect, it } from 'vitest'
import { ApiError, cumplir, exigir } from './errores.ts'

const respuesta = (status: number) => new Response(null, { status })

describe('exigir', () => {
  it('regresa los datos de una respuesta correcta', async () => {
    await expect(exigir(Promise.resolve({ data: { estado: 'ok' }, response: respuesta(200) }))).resolves.toEqual({
      estado: 'ok',
    })
  })

  it('usa el detalle del ProblemDetails como mensaje y lo conserva completo', async () => {
    const error = { title: 'Conflicto', detail: 'Ya existe la serie A para Factura.' }

    const fallo = await exigir(Promise.resolve({ error, response: respuesta(409) })).catch((e: unknown) => e)

    expect(fallo).toBeInstanceOf(ApiError)
    expect(fallo).toMatchObject({ status: 409, message: 'Ya existe la serie A para Factura.', problema: error })
    expect((fallo as ApiError).errores).toEqual({})
  })

  it('sin detalle usa el título', async () => {
    const error = { title: 'Falta la empresa activa', detail: null }

    await expect(exigir(Promise.resolve({ error, response: respuesta(400) }))).rejects.toThrow('Falta la empresa activa')
  })

  it.each([
    ['sin cuerpo', undefined],
    ['con cuerpo null', null],
    ['con un cuerpo que no es objeto', 'Bad Gateway'],
    ['con un ProblemDetails vacío', {}],
  ])('%s explica el código de estado', async (_caso, error) => {
    const fallo = exigir(Promise.resolve({ error, response: respuesta(502) }))

    await expect(fallo).rejects.toThrow('La API respondió 502.')
    await expect(fallo).rejects.toMatchObject({ name: 'ApiError', status: 502, errores: {} })
  })

  it('una respuesta correcta sin datos también es un error', async () => {
    await expect(exigir(Promise.resolve({ response: respuesta(200) }))).rejects.toMatchObject({ status: 200 })
  })
})

describe('cumplir', () => {
  it('termina sin valor cuando la API responde bien sin cuerpo', async () => {
    await expect(cumplir(Promise.resolve({ response: respuesta(204) }))).resolves.toBeUndefined()
  })

  it('lanza el error de validación con los mensajes por campo', async () => {
    const error = { title: 'Uno o más datos no son válidos.', errors: { correo: ['Escribe tu correo.'] } }

    const fallo = await cumplir(Promise.resolve({ error, response: respuesta(400) })).catch((e: unknown) => e)

    expect(fallo).toMatchObject({ status: 400, message: 'Uno o más datos no son válidos.' })
    expect((fallo as ApiError).errores).toEqual({ correo: ['Escribe tu correo.'] })
  })
})

describe('ApiError', () => {
  it('sin ProblemDetails no tiene errores por campo', () => {
    const error = new ApiError(500, 'Falla.')

    expect(error).toMatchObject({ name: 'ApiError', status: 500, message: 'Falla.', problema: {}, errores: {} })
  })
})
