import { type FieldValues, type Path, type UseFormReturn, get, useWatch } from 'react-hook-form'
import { useEstadoDelCodigoPostal } from '../catalogos/useEstadoDelCodigoPostal.ts'
import Campo from '../formularios/Campo.tsx'

type OpcionesDeTexto = { ayuda?: string; opcional?: boolean }

/**
 * Los campos de una dirección en México dentro de un formulario, bajo `prefijo` (por ejemplo, "domicilio"): los errores
 * del servidor llegan como "domicilio.calle". El estado no se captura: se muestra el del código postal. Con
 * `soloCodigoPostal` (el público en general) solo pide el código postal.
 */
export default function CamposDeDireccion<T extends FieldValues>(props: {
  form: UseFormReturn<T>
  prefijo: string
  titulo: string
  deshabilitado: boolean
  soloCodigoPostal?: boolean
  ayuda?: string
}) {
  const { form, prefijo, titulo, deshabilitado, soloCodigoPostal = false, ayuda } = props
  const ruta = (campo: string) => `${prefijo}.${campo}` as Path<T>
  const error = (campo: string): string | undefined =>
    (get(form.formState.errors, ruta(campo)) as { message?: string } | undefined)?.message
  const codigoPostal = String(useWatch({ control: form.control, name: ruta('codigoPostal') }) ?? '')
  const estado = useEstadoDelCodigoPostal(codigoPostal.trim())
  const texto = (campo: string, etiqueta: string, maximo: number, opciones: OpcionesDeTexto = {}) => (
    <Campo etiqueta={etiqueta} error={error(campo)} ayuda={opciones.ayuda}>
      {(control) => (
        <input
          {...control}
          {...form.register(ruta(campo))}
          required={!opciones.opcional}
          maxLength={maximo}
          readOnly={deshabilitado}
        />
      )}
    </Campo>
  )

  return (
    <fieldset className="direccion">
      <legend>{titulo}</legend>
      {ayuda && <small className="ayuda">{ayuda}</small>}
      {!soloCodigoPostal && texto('calle', 'Calle', 100)}
      {!soloCodigoPostal && (
        <div className="renglon">
          {texto('numeroExterior', 'Número exterior', 55, { ayuda: 'Si no tiene, escribe S/N.' })}
          {texto('numeroInterior', 'Número interior (opcional)', 55, { opcional: true })}
        </div>
      )}
      {!soloCodigoPostal && texto('colonia', 'Colonia', 120)}
      <div className="renglon">
        <Campo etiqueta="Código postal" error={error('codigoPostal')} ayuda={estado}>
          {(control) => (
            <input
              {...control}
              {...form.register(ruta('codigoPostal'))}
              required
              inputMode="numeric"
              maxLength={5}
              readOnly={deshabilitado}
            />
          )}
        </Campo>
        {!soloCodigoPostal && texto('municipio', 'Municipio o alcaldía', 120)}
      </div>
    </fieldset>
  )
}
