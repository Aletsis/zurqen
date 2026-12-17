import { type ReactNode, useEffect, useId, useRef } from 'react'

/**
 * Diálogo modal sobre el `<dialog>` del navegador: deja el foco dentro, vuelve inerte lo de atrás y se cierra con Esc.
 * Se abre al montarlo y, al desmontarlo, regresa el foco a donde estaba (el botón que lo abrió). Mientras
 * `cerrable` sea falso (por ejemplo, al enviar), Esc no lo cierra.
 */
export default function Dialogo(props: {
  titulo: string
  onCerrar: () => void
  cerrable?: boolean
  children: ReactNode
}) {
  const { titulo, onCerrar, cerrable = true, children } = props
  const ref = useRef<HTMLDialogElement>(null)
  const id = useId()

  // Stryker disable ArrayDeclaration: equivalente; cualquier lista constante de dependencias corre el efecto una vez.
  useEffect(() => {
    const dialogo = ref.current as HTMLDialogElement
    const anterior = document.activeElement as HTMLElement | null
    dialogo.showModal()
    return () => {
      dialogo.close()
      // Stryker disable next-line OptionalChaining: equivalente en el navegador, donde activeElement es al menos <body>.
      anterior?.focus()
    }
  }, [])
  // Stryker restore ArrayDeclaration

  return (
    <dialog
      ref={ref}
      className="dialogo"
      aria-labelledby={id}
      onCancel={(e) => {
        // Esc: el navegador lo cerraría por su cuenta; quien lo usa decide si se cierra, desmontándolo.
        e.preventDefault()
        if (cerrable) onCerrar()
      }}
    >
      <h2 id={id}>{titulo}</h2>
      {children}
    </dialog>
  )
}
