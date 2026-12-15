import { describe, expect, it } from 'vitest'
import { ApiError, exigir } from './errores.ts'

const respuesta = (status: number) => new Response(null, { status })

describe('exigir', () => {
  it('regresa los datos de una respuesta correcta', async () => {
    await expect(exigir(Promise.resolve({ data: { estado: 'ok' }, response: respuesta(200) }))).resolves.toEqual({
      estado: 'ok',
    })
  })

  it('usa el detalle del ProblemDetails como mensaje', async () => {
    const error = { title: 'Conflicto', detail: 'Ya existe la serie A para Factura.' }

    await expect(exigir(Promise.resolve({ error, response: respuesta(409) }))).rejects.toEqual(
      new ApiError(409, 'Ya existe la serie A para Factura.'),
    )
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
    await expect(fallo).rejects.toMatchObject({ name: 'ApiError', status: 502 })
  })

  it('una respuesta correcta sin datos también es un error', async () => {
    await expect(exigir(Promise.resolve({ response: respuesta(200) }))).rejects.toMatchObject({ status: 200 })
  })
})
