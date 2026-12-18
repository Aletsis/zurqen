import { type ReactNode, useId } from 'react'

/** Lo que el control (input, select…) necesita para quedar ligado a su etiqueta, su ayuda y su error. */
export type PropsDeControl = {
  id: string
  'aria-invalid': true | undefined
  'aria-describedby': string | undefined
}

/** Un campo de formulario: etiqueta, control, ayuda y el error que regresó el servidor (S2, D7). */
export default function Campo(props: {
  etiqueta: string
  error?: string
  ayuda?: ReactNode
  children: (control: PropsDeControl) => ReactNode
}) {
  const { etiqueta, error, ayuda, children } = props
  const id = useId()
  const describe = [error && `${id}-error`, ayuda && `${id}-ayuda`].filter(Boolean).join(' ')
  return (
    <div className="campo">
      <label htmlFor={id}>{etiqueta}</label>
      {children({ id, 'aria-invalid': error ? true : undefined, 'aria-describedby': describe || undefined })}
      {ayuda && (
        <small id={`${id}-ayuda`} className="ayuda">
          {ayuda}
        </small>
      )}
      {error && (
        <small id={`${id}-error`} className="error">
          {error}
        </small>
      )}
    </div>
  )
}
