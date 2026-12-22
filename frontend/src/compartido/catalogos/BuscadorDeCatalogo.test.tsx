import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/errores.ts'
import ProveedorDeConsultas from '../consultas/ProveedorDeConsultas.tsx'
import BuscadorDeCatalogo from './BuscadorDeCatalogo.tsx'
import { type ClaveSat, buscarClaveSat, sugerirClavesSat } from './api.ts'

vi.mock('./api.ts', () => ({ buscarClaveSat: vi.fn(), sugerirClavesSat: vi.fn() }))

const clave = (c: string, descripcion: string): ClaveSat => ({
  clave: c,
  descripcion,
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: {},
})
const METROS = [clave('MTR', 'Metro'), clave('MTK', 'Metro cuadrado'), clave('MTQ', 'Metro cúbico')]

const buscarClave = vi.mocked(buscarClaveSat)
const sugerir = vi.mocked(sugerirClavesSat)
const campo = () => screen.getByRole<HTMLInputElement>('combobox', { name: 'Unidad' })
const escribir = (value: string) => fireEvent.change(campo(), { target: { value } })
/** Regresa false si el componente evitó lo que haría el navegador, como enviar el formulario o cerrar el diálogo. */
const tecla = (key: string) => fireEvent.keyDown(campo(), { key })
const opciones = () => screen.queryAllByRole('option').map((o) => o.textContent)
const elegida = () => screen.getByRole('option', { selected: true })
const estado = () => screen.getByRole('status').textContent

const onCambio = vi.fn()

function ConValor({ inicial, deshabilitado }: { inicial: string; deshabilitado?: boolean }) {
  const [valor, setValor] = useState(inicial)
  return (
    <BuscadorDeCatalogo
      catalogo="ClaveUnidad"
      etiqueta="Unidad"
      ayuda="Cómo se mide."
      valor={valor}
      deshabilitado={deshabilitado}
      onCambio={(c) => {
        onCambio(c)
        setValor(c)
      }}
    />
  )
}

const renderizar = (inicial = '', deshabilitado?: boolean) =>
  render(
    <ProveedorDeConsultas>
      <ConValor inicial={inicial} deshabilitado={deshabilitado} />
    </ProveedorDeConsultas>,
  )

async function buscarMetros() {
  escribir('metro')
  await waitFor(() => expect(opciones()).toHaveLength(3))
}

describe('BuscadorDeCatalogo (RF-COM-03)', () => {
  beforeEach(() => {
    onCambio.mockReset()
    buscarClave.mockReset().mockResolvedValue(clave('H87', 'Pieza'))
    sugerir.mockReset().mockResolvedValue(METROS)
  })

  it('vacío no consulta nada y es obligatorio', () => {
    renderizar()

    expect(campo()).toHaveValue('')
    expect(campo()).toBeRequired()
    expect(campo()).toHaveAccessibleDescription('Cómo se mide.')
    expect(campo()).toHaveAttribute('aria-expanded', 'false')
    expect(campo()).not.toHaveAttribute('aria-activedescendant')
    expect(estado()).toBe('')
    expect(buscarClave).not.toHaveBeenCalled()
    expect(sugerir).not.toHaveBeenCalled()
  })

  it('muestra la clave elegida con su nombre, o sola si no está en el catálogo', async () => {
    const { unmount } = renderizar('H87')
    expect(campo()).toHaveValue('H87')
    await waitFor(() => expect(campo()).toHaveValue('H87 · Pieza'))
    expect(buscarClave).toHaveBeenCalledWith('ClaveUnidad', 'H87', expect.anything())
    unmount()

    buscarClave.mockResolvedValue(null)
    renderizar('ZZZ')
    await waitFor(() => expect(buscarClave).toHaveBeenCalledTimes(2))
    expect(campo()).toHaveValue('ZZZ')
  })

  it('busca al dejar de escribir y elige con un clic', async () => {
    renderizar()
    escribir('me')
    expect(estado()).toBe('Buscando…')
    escribir(' metro ')
    await waitFor(() => expect(opciones()).toEqual(['MTR · Metro', 'MTK · Metro cuadrado', 'MTQ · Metro cúbico']))
    expect(sugerir.mock.calls.map(([catalogo, texto]) => [catalogo, texto])).toEqual([['ClaveUnidad', 'metro']])
    expect(estado()).toBe('')
    expect(campo()).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByRole('listbox', { name: 'Unidad' })).toHaveAttribute('id', campo().getAttribute('aria-controls'))

    const cuadrado = screen.getByRole('option', { name: 'MTK · Metro cuadrado' })
    // El campo no pierde el foco al presionar.
    expect(fireEvent.mouseDown(cuadrado)).toBe(false)
    fireEvent.click(cuadrado)

    expect(onCambio.mock.calls).toEqual([['MTK']])
    expect(campo()).toHaveValue('MTK · Metro cuadrado')
    expect(opciones()).toEqual([])
    expect(buscarClave).not.toHaveBeenCalled()
  })

  it('con el teclado recorre las opciones, da la vuelta y Enter elige sin enviar el formulario', async () => {
    renderizar()
    await buscarMetros()
    expect(elegida()).toHaveTextContent('MTR · Metro')
    expect(campo()).toHaveAttribute('aria-activedescendant', elegida().id)

    const primera = elegida().id
    expect(tecla('ArrowDown')).toBe(false)
    expect(elegida()).toHaveTextContent('MTK · Metro cuadrado')
    expect(elegida().id).not.toBe(primera)
    expect(campo()).toHaveAttribute('aria-activedescendant', elegida().id)
    tecla('ArrowUp')
    tecla('ArrowUp')
    expect(elegida()).toHaveTextContent('MTQ · Metro cúbico')
    tecla('ArrowDown')
    expect(elegida()).toHaveTextContent('MTR · Metro')
    tecla('ArrowDown')
    expect(tecla('a')).toBe(true)

    expect(tecla('Enter')).toBe(false)
    expect(onCambio.mock.calls).toEqual([['MTK']])
  })

  it('al cambiar lo escrito vuelve a la primera opción', async () => {
    renderizar()
    await buscarMetros()
    tecla('ArrowDown')

    escribir('metros')
    await waitFor(() => expect(opciones()).toHaveLength(3))

    expect(elegida()).toHaveTextContent('MTR · Metro')
  })

  it('mientras busca, Enter no elige ni envía el formulario', async () => {
    renderizar()
    await buscarMetros()

    escribir('kilo')

    expect(opciones()).toEqual([])
    expect(tecla('Enter')).toBe(false)
    expect(onCambio).not.toHaveBeenCalled()
  })

  it('Esc deja la clave que estaba; sin búsqueda abierta, las teclas hacen lo de siempre', async () => {
    renderizar('H87')
    await waitFor(() => expect(campo()).toHaveValue('H87 · Pieza'))
    expect(tecla('Escape')).toBe(true)
    expect(tecla('Enter')).toBe(true)
    await buscarMetros()

    expect(tecla('Escape')).toBe(false)

    expect(campo()).toHaveValue('H87 · Pieza')
    expect(opciones()).toEqual([])
    expect(onCambio).not.toHaveBeenCalled()
  })

  it('al salir sin elegir descarta lo escrito', async () => {
    renderizar('H87')
    await waitFor(() => expect(campo()).toHaveValue('H87 · Pieza'))
    await buscarMetros()

    fireEvent.blur(campo())

    expect(campo()).toHaveValue('H87 · Pieza')
    expect(opciones()).toEqual([])
  })

  it('dejarlo vacío quita la clave, una sola vez', async () => {
    renderizar('H87')
    await waitFor(() => expect(campo()).toHaveValue('H87 · Pieza'))

    escribir('')
    escribir(' ')
    fireEvent.blur(campo())

    expect(onCambio.mock.calls).toEqual([['']])
    expect(campo()).toHaveValue('')
    expect(estado()).toBe('')
  })

  it('al entrar selecciona todo, para escribir encima', async () => {
    renderizar('H87')
    await waitFor(() => expect(campo()).toHaveValue('H87 · Pieza'))

    fireEvent.focus(campo())

    expect([campo().selectionStart, campo().selectionEnd]).toEqual([0, 'H87 · Pieza'.length])
  })

  it('dice si nada coincide, si hay más o si no se pudo buscar', async () => {
    renderizar()
    sugerir.mockResolvedValueOnce([])
    escribir('zzz')
    await waitFor(() => expect(estado()).toBe('Nada coincide con «zzz».'))

    sugerir.mockResolvedValueOnce(Array.from({ length: 20 }, (_, i) => clave(`C${i}`, 'Algo')))
    escribir('algo')
    await waitFor(() => expect(estado()).toBe('Las 20 más parecidas. Escribe más para afinar.'))

    sugerir.mockRejectedValueOnce(new ApiError(403, 'No tienes permiso.'))
    escribir('otro')
    await waitFor(() => expect(estado()).toBe('No se pudo buscar en el catálogo del SAT: No tienes permiso.'))
  })

  it('deshabilitado no se puede cambiar', () => {
    renderizar('', true)

    expect(campo()).toHaveAttribute('readonly')
  })
})
