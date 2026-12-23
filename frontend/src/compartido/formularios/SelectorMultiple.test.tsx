import { fireEvent, render, screen, within } from '@testing-library/react'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import SelectorMultiple, { type OpcionMultiple } from './SelectorMultiple.tsx'

const OPCIONES: OpcionMultiple[] = [
  { id: 'v', nombre: 'Ventas' },
  { id: 'a', nombre: 'Administración' },
  { id: 'd', nombre: 'Dirección', motivo: 'Solo Dirección la da.' },
  { id: 'n', nombre: 'Ventas de mostrador Norte', motivo: null },
]

const onCambio = vi.fn()

function ConValor(props: { inicial: string[]; error?: string; deshabilitado?: boolean }) {
  const [valor, setValor] = useState(props.inicial)
  return (
    <SelectorMultiple
      etiqueta="Funciones"
      indicacion="Elige una o varias"
      opciones={OPCIONES}
      valor={valor}
      error={props.error}
      deshabilitado={props.deshabilitado}
      onCambio={(v) => {
        onCambio(v)
        setValor(v)
      }}
    />
  )
}

const campo = () => screen.getByRole<HTMLInputElement>('combobox', { name: 'Funciones' })
const escribir = (value: string) => fireEvent.change(campo(), { target: { value } })
/** Regresa false si el componente evitó lo que haría el navegador, como enviar el formulario o cerrar el diálogo. */
const tecla = (key: string) => fireEvent.keyDown(campo(), { key })
const opciones = () => screen.queryAllByRole('option').map((o) => o.textContent)
const marcadas = () => screen.queryAllByRole('option', { selected: true }).map((o) => o.textContent)
const activa = () => document.getElementById(campo().getAttribute('aria-activedescendant') ?? '')?.textContent
const elegidas = () => {
  const lista = screen.queryByRole('list', { name: 'Funciones: elegidas' })
  return lista ? within(lista).getAllByRole('listitem').map((e) => e.firstChild?.textContent) : []
}
const TODAS = ['Ventas', 'Administración', 'DirecciónSolo Dirección la da.', 'Ventas de mostrador Norte']

describe('SelectorMultiple (RF-NUC-03)', () => {
  beforeEach(() => onCambio.mockReset())

  it('cerrado solo muestra lo elegido', () => {
    render(<ConValor inicial={['a', 'v']} />)

    expect(campo()).toHaveAttribute('aria-expanded', 'false')
    expect(campo()).toHaveAttribute('placeholder', 'Elige una o varias')
    expect(campo()).not.toHaveAttribute('aria-activedescendant')
    expect(opciones()).toEqual([])
    expect(elegidas()).toEqual(['Ventas', 'Administración'])
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('con un clic abre la lista, y elegir no la cierra', () => {
    render(<ConValor inicial={[]} />)
    expect(elegidas()).toEqual([])
    fireEvent.click(campo())

    expect(campo()).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByRole('listbox', { name: 'Funciones' })).toHaveAttribute('id', campo().getAttribute('aria-controls'))
    expect(opciones()).toEqual(TODAS)

    const ventas = screen.getByRole('option', { name: 'Ventas' })
    // El campo no pierde el foco al presionar.
    expect(fireEvent.mouseDown(ventas)).toBe(false)
    fireEvent.click(ventas)
    fireEvent.click(screen.getByRole('option', { name: 'Administración' }))
    expect(marcadas()).toEqual(['Ventas', 'Administración'])
    fireEvent.click(ventas)

    expect(onCambio.mock.calls).toEqual([[['v']], [['v', 'a']], [['a']]])
    expect(marcadas()).toEqual(['Administración'])
    expect(opciones()).toEqual(TODAS)
  })

  it('busca por cualquier parte del nombre, sin acentos ni mayúsculas', () => {
    render(<ConValor inicial={[]} />)

    escribir('ADMINISTRACION')
    expect(opciones()).toEqual(['Administración'])
    escribir(' norte  venta ')
    expect(opciones()).toEqual(['Ventas de mostrador Norte'])
    escribir(' zzz ')
    expect(opciones()).toEqual([])
    expect(screen.queryByRole('listbox')).not.toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Nada coincide con «zzz».')
    expect(campo()).not.toHaveAttribute('aria-activedescendant')
    expect(tecla('Enter')).toBe(false)
    expect(tecla('ArrowDown')).toBe(false)
    expect(onCambio).not.toHaveBeenCalled()
  })

  it('al elegir lo buscado limpia el texto y sigue en esa opción', () => {
    render(<ConValor inicial={['v']} />)
    escribir('norte')

    expect(tecla('Enter')).toBe(false)

    expect(onCambio.mock.calls).toEqual([[['v', 'n']]])
    expect(campo()).toHaveValue('')
    expect(opciones()).toEqual(TODAS)
    expect(activa()).toBe('Ventas de mostrador Norte')
  })

  it('con las flechas abre, recorre y da la vuelta', () => {
    render(<ConValor inicial={[]} />)
    expect(tecla('ArrowUp')).toBe(false)
    expect(activa()).toBe('Ventas')
    expect(screen.getByRole('option', { name: 'Ventas' })).toHaveClass('activa')
    tecla('ArrowUp')
    expect(activa()).toBe('Ventas de mostrador Norte')
    expect(screen.getByRole('option', { name: 'Ventas' })).not.toHaveClass('activa')
    tecla('ArrowDown')
    tecla('ArrowDown')
    expect(activa()).toBe('Administración')
    expect(tecla('a')).toBe(true)

    tecla('Enter')
    expect(onCambio.mock.calls).toEqual([[['a']]])
    expect(activa()).toBe('Administración')

    escribir('ventas')
    expect(activa()).toBe('Ventas')
  })

  it('la que tiene motivo se ve, pero no se elige ni se quita', () => {
    const { unmount } = render(<ConValor inicial={[]} />)
    fireEvent.click(campo())
    const direccion = screen.getByRole('option', { name: /Dirección/ })
    expect(direccion).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('option', { name: 'Ventas' })).not.toHaveAttribute('aria-disabled')
    fireEvent.click(direccion)
    escribir('dire')
    tecla('Enter')
    expect(onCambio).not.toHaveBeenCalled()
    unmount()

    render(<ConValor inicial={['v', 'd']} />)
    expect(elegidas()).toEqual(['Ventas', 'Dirección'])
    expect(screen.queryByRole('button', { name: 'Quitar Dirección' })).not.toBeInTheDocument()
    expect(screen.getByTitle('Solo Dirección la da.')).toHaveTextContent('Dirección')
  })

  it('quita una elegida con su botón', () => {
    render(<ConValor inicial={['v', 'a']} />)

    fireEvent.click(screen.getByRole('button', { name: 'Quitar Ventas' }))

    expect(onCambio.mock.calls).toEqual([[['a']]])
    expect(elegidas()).toEqual(['Administración'])
    expect(campo()).toHaveAttribute('aria-expanded', 'false')
  })

  it.each([
    ['Esc', () => expect(tecla('Escape')).toBe(false)],
    ['Tab', () => expect(tecla('Tab')).toBe(true)],
    ['un clic fuera', () => fireEvent.click(document.body)],
  ])('%s cierra la lista y descarta lo escrito', (_, cerrar) => {
    render(<ConValor inicial={['v']} />)
    escribir('ventas')
    tecla('ArrowDown')

    cerrar()

    expect(campo()).toHaveAttribute('aria-expanded', 'false')
    expect(campo()).toHaveValue('')
    expect(elegidas()).toEqual(['Ventas'])
    fireEvent.click(campo())
    expect(activa()).toBe('Ventas')
  })

  it('no se cierra al perder el foco: recorrería el botón que se está presionando', () => {
    render(<ConValor inicial={[]} />)
    fireEvent.click(campo())

    fireEvent.blur(campo())

    expect(opciones()).toEqual(TODAS)
  })

  it('cerrada, Enter y Esc hacen lo de siempre', () => {
    render(<ConValor inicial={[]} />)

    expect(tecla('Enter')).toBe(true)
    expect(tecla('Escape')).toBe(true)
    expect(opciones()).toEqual([])
  })

  it('muestra el error ligado al campo', () => {
    render(<ConValor inicial={[]} error="Elige al menos una función." />)

    expect(campo()).toHaveAttribute('aria-invalid', 'true')
    expect(campo()).toHaveAccessibleDescription('Elige al menos una función.')
  })

  it('deshabilitado no abre ni deja quitar', () => {
    render(<ConValor inicial={['v']} deshabilitado />)
    fireEvent.click(campo())
    tecla('ArrowDown')

    expect(campo()).toBeDisabled()
    expect(opciones()).toEqual([])
    expect(screen.getByRole('button', { name: 'Quitar Ventas' })).toBeDisabled()
  })
})
