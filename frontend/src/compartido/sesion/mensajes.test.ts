import { describe, expect, it } from 'vitest'
import { ApiError } from '../api/errores.ts'
import { mensajeDeCodigo, mensajeDeInicio, SIN_CONEXION } from './mensajes.ts'

describe('mensajeDeInicio', () => {
  it('usa el mensaje del servidor', () => {
    expect(mensajeDeInicio(new ApiError(401, 'El correo o la contraseña no son correctos.'))).toBe(
      'El correo o la contraseña no son correctos.',
    )
  })

  it('con la cuenta bloqueada dice la hora local de desbloqueo, en reloj de 24 horas', () => {
    const desbloqueoEn = '2027-01-07T16:45:00Z'
    const local = new Date(desbloqueoEn)
    const dos = (n: number) => String(n).padStart(2, '0')
    const hora = `${dos(local.getHours())}:${dos(local.getMinutes())}`

    expect(mensajeDeInicio(new ApiError(423, 'Bloqueada.', { desbloqueoEn }))).toBe(
      `Tu cuenta está bloqueada por demasiados intentos fallidos. Podrás intentar de nuevo a las ${hora}.`,
    )
  })

  it('un 423 sin hora usa el mensaje del servidor', () => {
    expect(mensajeDeInicio(new ApiError(423, 'Bloqueada.'))).toBe('Bloqueada.')
  })

  it('la hora de desbloqueo solo aplica a un 423', () => {
    expect(mensajeDeInicio(new ApiError(401, 'Incorrecto.', { desbloqueoEn: '2027-01-07T16:45:00Z' }))).toBe(
      'Incorrecto.',
    )
  })

  it('sin respuesta de la API pide revisar la conexión', () => {
    expect(mensajeDeInicio(new TypeError('Failed to fetch'))).toBe(SIN_CONEXION)
    expect(SIN_CONEXION).toBe('No se pudo conectar con ZURQEN. Revisa tu conexión e intenta de nuevo.')
  })
})

describe('mensajeDeCodigo', () => {
  it('usa el mensaje del campo del código', () => {
    const error = new ApiError(400, 'Uno o más datos no son válidos.', { errors: { codigo: ['El código no es correcto.'] } })

    expect(mensajeDeCodigo(error)).toBe('El código no es correcto.')
  })

  it('sin mensaje del campo usa el de la cuenta', () => {
    expect(mensajeDeCodigo(new ApiError(401, 'Inicia sesión de nuevo.'))).toBe('Inicia sesión de nuevo.')
    expect(mensajeDeCodigo(new TypeError('Failed to fetch'))).toBe(SIN_CONEXION)
  })
})
