import { fireEvent, render, screen } from '@testing-library/react'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import Dialogo from './Dialogo.tsx'

function ConBoton(props: { cerrable?: boolean }) {
  const [abierto, setAbierto] = useState(false)
  return (
    <>
      <button type="button" onClick={() => setAbierto(true)}>
        Abrir
      </button>
      {abierto && (
        <Dialogo titulo="Agregar persona" cerrable={props.cerrable} onCerrar={() => setAbierto(false)}>
          <input aria-label="Nombre" />
        </Dialogo>
      )}
    </>
  )
}

const esc = () => fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))

describe('Dialogo', () => {
  it('se abre como modal con su título como nombre', () => {
    render(<ConBoton />)
    fireEvent.click(screen.getByRole('button', { name: 'Abrir' }))

    const dialogo = screen.getByRole('dialog', { name: 'Agregar persona' })
    expect(dialogo).toHaveAttribute('open')
    expect(screen.getByRole('heading', { name: 'Agregar persona' })).toBeInTheDocument()
  })

  it('Esc lo cierra y el foco regresa al botón que lo abrió', () => {
    render(<ConBoton />)
    const abrir = screen.getByRole('button', { name: 'Abrir' })
    abrir.focus()
    fireEvent.click(abrir)
    screen.getByRole('textbox', { name: 'Nombre' }).focus()

    const cancel = new Event('cancel', { cancelable: true })
    fireEvent(screen.getByRole('dialog'), cancel)

    // El navegador no lo cierra por su cuenta: lo cierra quien lo usa, al desmontarlo.
    expect(cancel.defaultPrevented).toBe(true)
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(abrir).toHaveFocus()
  })

  it('mientras no es cerrable, Esc no hace nada', () => {
    const onCerrar = vi.fn()
    render(
      <Dialogo titulo="Agregar persona" cerrable={false} onCerrar={onCerrar}>
        <p>Enviando…</p>
      </Dialogo>,
    )
    esc()

    expect(onCerrar).not.toHaveBeenCalled()
    expect(screen.getByRole('dialog')).toHaveAttribute('open')
  })

  it('al desmontarlo se cierra aunque no haya a dónde regresar el foco', () => {
    const { unmount } = render(
      <Dialogo titulo="Agregar persona" onCerrar={() => {}}>
        <p>Hola</p>
      </Dialogo>,
    )
    const dialogo = screen.getByRole('dialog')
    const cerrar = vi.spyOn(dialogo as HTMLDialogElement, 'close')
    unmount()

    expect(cerrar).toHaveBeenCalled()
  })
})
