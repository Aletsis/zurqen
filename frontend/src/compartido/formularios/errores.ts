import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'
import { ApiError, mensajeDeError } from '../api/errores.ts'

/**
 * Pone cada error de un 400 junto a su campo; las reglas solo viven en el servidor (S2, D7). Regresa el mensaje que no es de
 * ningún campo del formulario, para mostrarlo arriba, o null si todos se mostraron.
 */
export function mostrarErrores<T extends FieldValues>(
  error: unknown,
  campos: readonly Path<T>[],
  setError: UseFormSetError<T>,
): string | null {
  const errores = error instanceof ApiError ? error.errores : {}
  const propios = campos.filter((campo) => errores[campo])
  propios.forEach((campo, i) => setError(campo, { message: errores[campo].join(' ') }, { shouldFocus: i === 0 }))
  const ajenos = Object.keys(errores)
    .filter((campo) => !propios.includes(campo as Path<T>))
    .flatMap((campo) => errores[campo])
  if (ajenos.length > 0) return ajenos.join(' ')
  return propios.length > 0 ? null : mensajeDeError(error)
}
