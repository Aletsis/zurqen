import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { type TextosDelPdf, guardarTextosDelPdf, obtenerTextosDelPdf } from '../api.ts'
import ConfiguracionDeTextos from './ConfiguracionDeTextos.tsx'

vi.mock('../api.ts', () => ({ obtenerTextosDelPdf: vi.fn(), guardarTextosDelPdf: vi.fn() }))
const obtener = vi.mocked(obtenerTextosDelPdf)
const guardar = vi.mocked(guardarTextosDelPdf)

const TEXTOS: TextosDelPdf = {
  mostrarObservaciones: true,
  fijo: { mostrar: false, texto: null },
  deContado: { mostrar: true, texto: 'Sin devoluciones' },
  deCredito: { mostrar: false, texto: '30 días' },
}

const montar = async () => {
  render(
    <ConContexto valor={contextoFalso(conSesion())}>
      <ConfiguracionDeTextos />
    </ConContexto>,
  )
  await screen.findByRole('form', { name: 'Textos del PDF' })
}
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const enviar = () => fireEvent.click(screen.getByRole('button', { name: 'Guardar textos' }))

describe('Configuración › Textos del PDF (RF-FAC-13)', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue(TEXTOS)
    guardar.mockReset().mockImplementation(async (textos) => textos)
  })

  it('muestra lo guardado, también lo que no se imprime', async () => {
    await montar()

    expect(campo('Mostrar las observaciones de cada factura')).toBeChecked()
    expect(campo('Texto de las facturas de contado').value).toBe('Sin devoluciones')
    expect(campo('Mostrar: Texto de las facturas de contado')).toBeChecked()
    expect(campo('Texto de las facturas a crédito').value).toBe('30 días')
    expect(campo('Mostrar: Texto de las facturas a crédito')).not.toBeChecked()
    expect(campo('Texto de todas las facturas').value).toBe('')
    expect(screen.queryByText('Cargando los textos…')).not.toBeInTheDocument()
  })

  it('guarda lo que se elige y deja a la vista lo que regresa el servidor', async () => {
    guardar.mockResolvedValue({ ...TEXTOS, fijo: { mostrar: true, texto: 'Gracias' } })
    await montar()
    fireEvent.click(campo('Mostrar las observaciones de cada factura'))
    fireEvent.change(campo('Texto de todas las facturas'), { target: { value: '  Gracias ' } })
    fireEvent.click(campo('Mostrar: Texto de todas las facturas'))
    enviar()

    expect(await screen.findByRole('status')).toHaveTextContent('Textos guardados.')
    expect(guardar).toHaveBeenCalledExactlyOnceWith({
      ...TEXTOS,
      mostrarObservaciones: false,
      fijo: { mostrar: true, texto: '  Gracias ' },
    })
    await waitFor(() => expect(campo('Texto de todas las facturas').value).toBe('Gracias'))
  })

  it('el error va en su campo y lo que no es de un campo, abajo', async () => {
    guardar.mockRejectedValueOnce(
      new ApiError(400, 'Revisa los datos', { errors: { 'fijo.texto': ['Escribe el texto o deja de mostrarlo.'] } }),
    )
    await montar()
    enviar()
    expect(await screen.findByText('Escribe el texto o deja de mostrarlo.')).toBeInTheDocument()
    expect(campo('Texto de todas las facturas')).toBeInvalid()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    guardar.mockRejectedValueOnce(new ApiError(409, 'Otra persona los cambió.'))
    enviar()
    expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona los cambió.')
    expect(screen.queryByText('Textos guardados.')).not.toBeInTheDocument()
  })

  it('mientras carga y si no se pueden leer, lo dice', async () => {
    obtener.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    render(
      <ConContexto valor={contextoFalso(conSesion())}>
        <ConfiguracionDeTextos />
      </ConContexto>,
    )
    expect(screen.getByRole('status')).toHaveTextContent('Cargando los textos…')

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })
})
