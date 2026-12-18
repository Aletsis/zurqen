import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/errores.ts'
import { mostrarErrores } from './errores.ts'

type Datos = { rfc: string; nombre: string }

const mostrar = (error: unknown) => {
  const setError = vi.fn()
  return { mensaje: mostrarErrores<Datos>(error, ['rfc', 'nombre'], setError), setError }
}
const validacion = (errors: Record<string, string[]>) => new ApiError(400, 'Revisa los datos.', { errors })

describe('mostrarErrores', () => {
  it('pone cada error en su campo y el foco en el primero', () => {
    const { mensaje, setError } = mostrar(validacion({ nombre: ['Falta.'], rfc: ['Uno.', 'Dos.'] }))

    expect(mensaje).toBeNull()
    expect(setError.mock.calls).toEqual([
      ['rfc', { message: 'Uno. Dos.' }, { shouldFocus: true }],
      ['nombre', { message: 'Falta.' }, { shouldFocus: false }],
    ])
  })

  it('los de campos que no están en el formulario se regresan para mostrarlos aparte', () => {
    const { mensaje, setError } = mostrar(validacion({ rfc: ['Uno.'], otro: ['Dos.'], mas: ['Tres.'] }))

    expect(mensaje).toBe('Dos. Tres.')
    expect(setError).toHaveBeenCalledTimes(1)
  })

  it('un error sin campos regresa su mensaje', () => {
    expect(mostrar(new ApiError(409, 'Ya existe.')).mensaje).toBe('Ya existe.')
    expect(mostrar(new Error('Sin red.')).mensaje).toBe('Sin red.')
    expect(mostrar('raro').mensaje).toBe('No se pudo completar la operación.')
  })
})
