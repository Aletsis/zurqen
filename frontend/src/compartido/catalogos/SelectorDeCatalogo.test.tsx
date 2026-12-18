import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/errores.ts'
import ProveedorDeConsultas from '../consultas/ProveedorDeConsultas.tsx'
import SelectorDeCatalogo from './SelectorDeCatalogo.tsx'
import { type ClaveSat, listarClavesSat } from './api.ts'

vi.mock('./api.ts', () => ({ listarClavesSat: vi.fn() }))

const clave = (c: string, descripcion: string): ClaveSat => ({
  clave: c,
  descripcion,
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: {},
})

const listar = vi.mocked(listarClavesSat)
const selector = () => screen.getByLabelText<HTMLSelectElement>('Forma de pago')
const opciones = () => [...selector().options].map((o) => o.textContent)

function renderizar(valor: string, aplica?: (c: ClaveSat) => boolean) {
  const onCambio = vi.fn()
  render(
    <ProveedorDeConsultas>
      <SelectorDeCatalogo catalogo="FormaPago" etiqueta="Forma de pago" valor={valor} aplica={aplica} onCambio={onCambio} />
    </ProveedorDeConsultas>,
  )
  return onCambio
}

describe('SelectorDeCatalogo', () => {
  beforeEach(() => {
    listar.mockReset().mockResolvedValue([clave('03', 'Transferencia'), clave('01', 'Efectivo')])
  })

  it('ordena por clave, sin valor pide elegir y avisa el cambio', async () => {
    const onCambio = renderizar('')
    await waitFor(() => expect(opciones()).toEqual(['Elige una opción', '01 · Efectivo', '03 · Transferencia']))
    expect(listar).toHaveBeenCalledWith('FormaPago', expect.anything())

    fireEvent.change(selector(), { target: { value: '03' } })

    expect(onCambio).toHaveBeenCalledWith('03')
  })

  it('mientras carga conserva la clave elegida y después la muestra con su nombre', async () => {
    renderizar('03')
    expect(opciones()).toEqual(['03'])

    await waitFor(() => expect(opciones()).toEqual(['01 · Efectivo', '03 · Transferencia']))
    expect(selector()).toHaveValue('03')
  })

  it('deja fuera lo que no aplica, salvo lo elegido', async () => {
    renderizar('01', () => false)

    await waitFor(() => expect(opciones()).toEqual(['01 · Efectivo']))
  })

  it('una clave que ya no está en el catálogo se sigue viendo', async () => {
    renderizar('99')

    await waitFor(() => expect(opciones()).toEqual(['99', '01 · Efectivo', '03 · Transferencia']))
    expect(selector()).not.toHaveAccessibleDescription()
  })

  it('si no se puede leer el catálogo, o está vacío, lo dice', async () => {
    listar.mockRejectedValueOnce(new ApiError(403, 'No tienes permiso.'))
    renderizar('01')

    await waitFor(() =>
      expect(selector()).toHaveAccessibleDescription('No se pudo leer el catálogo del SAT: No tienes permiso.'),
    )
    expect(selector()).toHaveValue('01')
  })

  it('un catálogo sin importar lo dice', async () => {
    listar.mockResolvedValueOnce([])
    renderizar('01')

    await waitFor(() =>
      expect(selector()).toHaveAccessibleDescription(
        'El catálogo del SAT está vacío: hay que importarlo en el servidor.',
      ),
    )
  })
})
