import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { descargar } from '../../../compartido/archivos/descargar.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { RutasEnMemoria } from '../../../pruebas/RutasEnMemoria.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { type Factura, obtenerArchivo, obtenerFactura } from '../api.ts'
import Facturacion from './Facturacion.tsx'

vi.mock('../api.ts', () => ({ obtenerArchivo: vi.fn(), obtenerFactura: vi.fn(), obtenerOpciones: vi.fn() }))
vi.mock('../../../compartido/archivos/descargar.ts', () => ({ descargar: vi.fn() }))

const archivo = vi.mocked(obtenerArchivo)
const PDF = new Blob(['%PDF'])

const TIMBRADA: Factura = {
  id: 'x1',
  estado: 'Timbrada',
  emision: { folio: 'F12', fecha: '2026-12-31T23:05:09' },
  creadaEn: '2026-12-22T18:00:00Z',
  sucursal: { id: 's1', nombre: 'Matriz' },
  serie: { id: 'f', nombre: 'F' },
  cliente: { id: 'c1', nombre: 'Aceros', rfc: 'XYZ010101AB1', nombreFiscal: 'ACEROS DEL NORTE' },
  usoCfdi: 'G03',
  metodoPago: 'PUE',
  formaPago: '03',
  observaciones: null,
  retencionDeIsrQuitada: false,
  global: null,
  descuento: null,
  partidas: [],
  totales: { subtotal: '1000.00', descuento: '0.00', traslados: [], retenciones: [], total: '1160.00' },
  pac: { nombre: 'PAC simulado', ambiente: 'Pruebas' },
  timbre: { uuid: '2382712d-a6d0-024c-1dca-09b5fcb5b8eb', fecha: '2027-01-05T10:00:00' },
  seguimiento: null,
  motivoDeDescarte: null,
  puedeCorregirse: false,
  avisos: [],
}

async function abrir(factura: Factura) {
  vi.mocked(obtenerFactura).mockResolvedValue(factura)
  render(
    <ConContexto valor={contextoFalso(conSesion({ permisos: ['VerFacturas'] }))}>
      <RutasEnMemoria ruta="/facturacion/facturas/x1">
        <Routes>
          <Route path="/facturacion/*" element={<Facturacion />} />
        </Routes>
      </RutasEnMemoria>
    </ConContexto>,
  )
  await screen.findByRole('heading', { name: /Factura .*Aceros/ })
}

describe('Descargas de una factura (RF-FAC-06)', () => {
  beforeEach(() => void vi.mocked(descargar).mockReset())

  it.each([
    ['PDF', 'pdf'],
    ['XML', 'xml'],
  ] as const)('quien solo ve facturas descarga el %s con su folio y su folio fiscal', async (nombre, formato) => {
    let llega: (recibido: Blob) => void = () => {}
    archivo.mockReturnValue(new Promise((resolver) => (llega = resolver)))
    await abrir(TIMBRADA)

    fireEvent.click(await screen.findByRole('button', { name: `Descargar ${nombre}` }))

    // Mientras llega no se piden más.
    expect(await screen.findByRole('button', { name: 'Descargando…' })).toBeDisabled()
    expect(screen.getByRole('button', { name: `Descargar ${nombre === 'PDF' ? 'XML' : 'PDF'}` })).toBeDisabled()
    await act(async () => llega(PDF))
    expect(archivo).toHaveBeenCalledWith('x1', formato)
    expect(descargar).toHaveBeenCalledWith(PDF, `F12_2382712D-A6D0-024C-1DCA-09B5FCB5B8EB.${formato}`)
    await waitFor(() => expect(screen.getByRole('button', { name: `Descargar ${nombre}` })).toBeEnabled())
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('si falla lo dice', async () => {
    archivo.mockRejectedValue(new ApiError(500, 'No hay espacio.'))
    await abrir(TIMBRADA)

    fireEvent.click(await screen.findByRole('button', { name: 'Descargar PDF' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('No hay espacio.')
    expect(descargar).not.toHaveBeenCalled()
  })

  it('sin timbre no hay nada que descargar', async () => {
    await abrir({ ...TIMBRADA, estado: 'Descartada', timbre: null, motivoDeDescarte: 'x' })

    expect(await screen.findByText('Motivo: x')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Descargar/ })).not.toBeInTheDocument()
  })
})
