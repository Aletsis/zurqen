import { describe, expect, it } from 'vitest'
import { lineaDeDireccion, valoresDeDireccion } from './direccion.ts'

const JUAREZ = {
  calle: 'Av. Juárez',
  numeroExterior: '12',
  numeroInterior: '4B',
  colonia: 'Centro',
  codigoPostal: '64000',
  municipio: 'Monterrey',
  estado: 'Nuevo León',
}

describe('direcciones (RF-COM-01, RF-COM-07)', () => {
  it('se escriben en un renglón, con el interior solo si lo tiene', () => {
    expect(lineaDeDireccion(JUAREZ)).toBe('Av. Juárez 12 int. 4B, Centro, C.P. 64000, Monterrey, Nuevo León')
    expect(lineaDeDireccion({ ...JUAREZ, numeroInterior: null })).toBe(
      'Av. Juárez 12, Centro, C.P. 64000, Monterrey, Nuevo León',
    )
  })

  it('el formulario parte de los valores guardados, sin el estado, o de campos vacíos', () => {
    expect(valoresDeDireccion(JUAREZ)).toEqual({
      calle: 'Av. Juárez',
      numeroExterior: '12',
      numeroInterior: '4B',
      colonia: 'Centro',
      codigoPostal: '64000',
      municipio: 'Monterrey',
    })
    expect(valoresDeDireccion({ ...JUAREZ, numeroInterior: null }).numeroInterior).toBe('')
    expect(valoresDeDireccion(null)).toEqual({
      calle: '',
      numeroExterior: '',
      numeroInterior: '',
      colonia: '',
      codigoPostal: '',
      municipio: '',
    })
  })
})
