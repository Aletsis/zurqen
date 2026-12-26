import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { listarClavesSat } from '../../../compartido/catalogos/api.ts'
import type { Permiso } from '../../../compartido/sesion/permisos.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { RutasEnMemoria } from '../../../pruebas/RutasEnMemoria.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type Factura,
  calcularFactura,
  descartarFactura,
  editarFactura,
  obtenerAvisos,
  obtenerFactura,
  obtenerOpciones,
  reintentarTimbrado,
  timbrarFactura,
} from '../api.ts'
import FacturasPorAtender from '../FacturasPorAtender.tsx'
import Facturacion from './Facturacion.tsx'

vi.mock('../api.ts', () => ({
  listarFacturas: vi.fn(),
  obtenerAvisos: vi.fn(),
  obtenerFactura: vi.fn(),
  obtenerOpciones: vi.fn(),
  calcularFactura: vi.fn(),
  editarFactura: vi.fn(),
  timbrarFactura: vi.fn(),
  reintentarTimbrado: vi.fn(),
  descartarFactura: vi.fn(),
}))
vi.mock('../../comercial/api.ts', () => ({ listarClientes: vi.fn(), listarProductos: vi.fn() }))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ listarClavesSat: vi.fn().mockResolvedValue([]) }))

const obtener = vi.mocked(obtenerFactura)
const timbrar = vi.mocked(timbrarFactura)

const TOTALES: Factura['totales'] = { subtotal: '1000.00', descuento: '0.00', traslados: [], retenciones: [], total: '1160.00' }
const BORRADOR: Factura = {
  id: 'x1',
  estado: 'Borrador',
  emision: null,
  creadaEn: '2026-12-22T18:00:00Z',
  sucursal: { id: 's1', nombre: 'Matriz' },
  serie: { id: 'f', nombre: 'F' },
  cliente: { id: 'c1', nombre: 'Aceros', rfc: 'XYZ010101AB1', nombreFiscal: 'ACEROS DEL NORTE' },
  usoCfdi: 'G03',
  metodoPago: 'PPD',
  formaPago: '99',
  observaciones: null,
  retencionDeIsrQuitada: false,
  global: null,
  descuento: null,
  partidas: [
    {
      productoId: 'p1',
      descripcion: 'Laptop',
      numeroIdentificacion: null,
      cantidad: '1',
      valorUnitario: '1000.00',
      importe: '1000.00',
      descuento: null,
      descontado: '0.00',
    },
  ],
  totales: TOTALES,
  pac: { nombre: 'PAC simulado', ambiente: 'Pruebas' },
  timbre: null,
  seguimiento: null,
  motivoDeDescarte: null,
  puedeCorregirse: false,
  avisos: [],
}
const instante = (dia: number) => new Date(2027, 0, dia, 10, 11).toISOString()
const EN_ESPERA: NonNullable<Factura['seguimiento']> = {
  codigo: null,
  mensaje: null,
  intentos: 0,
  proximoIntentoEn: instante(5),
  venceEn: instante(8),
  pausa: null,
}
const POR_TIMBRAR: Factura = {
  ...BORRADOR,
  estado: 'PorTimbrar',
  emision: { folio: 'F12', fecha: '2027-01-05T10:11:12' },
  seguimiento: EN_ESPERA,
}
const RECHAZADA: Factura = {
  ...POR_TIMBRAR,
  estado: 'Rechazada',
  puedeCorregirse: true,
  seguimiento: { ...EN_ESPERA, proximoIntentoEn: null, codigo: 'CFDI40148', mensaje: 'Código postal incorrecto.' },
}
const TIMBRADA: Factura = {
  ...POR_TIMBRAR,
  estado: 'Timbrada',
  seguimiento: null,
  timbre: { uuid: '0f0e0d0c-0b0a-0908-0706-050403020100', fecha: '2027-01-05T10:12:00' },
}

const montar = (permisos: Permiso[] = ['Timbrar']) =>
  render(
    <ConContexto valor={contextoFalso(conSesion({ permisos }))}>
      <RutasEnMemoria ruta="/facturacion/facturas/x1">
        <FacturasPorAtender />
        <Routes>
          <Route path="/facturacion/*" element={<Facturacion />} />
        </Routes>
      </RutasEnMemoria>
    </ConContexto>,
  )
const boton = (nombre: string) => screen.getByRole<HTMLButtonElement>('button', { name: nombre })
const abrir = async (factura: Factura, permisos?: Permiso[]) => {
  obtener.mockResolvedValue(factura)
  montar(permisos)
  await screen.findByRole('heading', { level: 1, name: /de Aceros$/ })
  await waitFor(() => expect(screen.queryByText('Cargando la factura…')).not.toBeInTheDocument())
}

beforeEach(() => {
  obtener.mockReset()
  timbrar.mockReset().mockResolvedValue(POR_TIMBRAR)
  vi.mocked(obtenerAvisos).mockReset().mockResolvedValue({ porAtender: 0, pausas: [] })
  vi.mocked(calcularFactura).mockReset().mockResolvedValue({ importes: ['1000.00'], totales: TOTALES, tocaRetencionDeIsr: false })
  vi.mocked(editarFactura).mockReset()
  vi.mocked(reintentarTimbrado).mockReset().mockResolvedValue(POR_TIMBRAR)
  vi.mocked(descartarFactura).mockReset()
  vi.mocked(obtenerOpciones)
    .mockReset()
    .mockResolvedValue([
      {
        id: 's1',
        nombre: 'Matriz',
        series: [
          { id: 'f', prefijo: 'F', predeterminada: true },
          { id: 'g', prefijo: 'G', predeterminada: false },
        ],
      },
      { id: 's2', nombre: 'Norte', series: [] },
    ])
})
afterEach(() => void vi.useRealTimers())

describe('Timbrar una factura (RF-FAC-02)', () => {
  it('muestra lo que se va a timbrar y, al confirmar, queda por timbrar', async () => {
    await abrir(BORRADOR)
    fireEvent.click(boton('Timbrar'))

    const dialogo = screen.getByRole('dialog', { name: 'Timbrar factura' })
    expect(within(dialogo).getAllByRole('definition').map((d) => d.textContent)).toEqual([
      'ACEROS DEL NORTE',
      'XYZ010101AB1',
      '$1,160.00',
      'A crédito (PPD)',
      'PAC simulado (Pruebas, sin validez fiscal)',
    ])
    expect(dialogo).toHaveTextContent('Toma el siguiente folio de su serie. Ya timbrada no se puede editar ni eliminar.')
    fireEvent.click(boton('Cancelar'))
    expect(timbrar).not.toHaveBeenCalled()

    obtener.mockResolvedValue(POR_TIMBRAR)
    fireEvent.click(boton('Timbrar'))
    fireEvent.click(boton('Sí, timbrar'))
    expect(await screen.findByText(/^Timbrando… Puedes salir de esta página/)).toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Timbrado' })).not.toHaveClass('atencion')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Timbrar|Reintentar/ })).not.toBeInTheDocument()
  })

  it('si falla lo dice, y al volver a oprimir es la misma petición; otro diálogo es otra', async () => {
    timbrar.mockRejectedValue(new ApiError(422, 'La empresa no tiene CSD.'))
    await abrir(BORRADOR)
    fireEvent.click(boton('Timbrar'))
    fireEvent.click(boton('Sí, timbrar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('La empresa no tiene CSD.')
    fireEvent.click(boton('Sí, timbrar'))
    await waitFor(() => expect(timbrar).toHaveBeenCalledTimes(2))
    await waitFor(() => expect(boton('Cancelar')).toBeEnabled())
    fireEvent.click(boton('Cancelar'))
    fireEvent.click(boton('Timbrar'))
    fireEvent.click(boton('Sí, timbrar'))
    await waitFor(() => expect(timbrar).toHaveBeenCalledTimes(3))

    const claves = timbrar.mock.calls.map(([id, clave]) => {
      expect(id).toBe('x1')
      return clave
    })
    expect(claves[0]).toMatch(/^[0-9a-f-]{36}$/)
    expect(claves[1]).toBe(claves[0])
    expect(claves[2]).not.toBe(claves[0])
  })

  it('con avisos o cambios sin guardar no se puede timbrar', async () => {
    await abrir(BORRADOR)
    expect(boton('Timbrar')).toBeEnabled()
    const observaciones = screen.getByLabelText('Observaciones (opcional)')
    fireEvent.change(observaciones, { target: { value: 'Urgente' } })
    expect(boton('Timbrar')).toBeDisabled()
    expect(screen.getByText('Guarda los cambios para poder timbrarla.')).toBeInTheDocument()

    vi.mocked(editarFactura).mockResolvedValue({ ...BORRADOR, observaciones: 'Urgente' })
    fireEvent.click(boton('Guardar borrador'))
    expect(await screen.findByText('Borrador guardado.')).toBeInTheDocument()
    await waitFor(() => expect(boton('Timbrar')).toBeEnabled())
    expect(screen.queryByText('Guarda los cambios para poder timbrarla.')).not.toBeInTheDocument()

    vi.mocked(editarFactura).mockResolvedValue({ ...BORRADOR, avisos: ['Falta el PAC.'] })
    fireEvent.click(boton('Guardar borrador'))
    await waitFor(() => expect(boton('Timbrar')).toBeDisabled())
  })

  it('quien solo ve facturas no timbra, corrige, descarta ni reintenta', async () => {
    await abrir({ ...RECHAZADA }, ['VerFacturas'])
    expect(screen.getByRole('region', { name: 'Timbrado' })).toHaveTextContent('Código postal incorrecto.')
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })
})

describe('Mientras el PAC contesta (RF-FAC-03, RF-FAC-04)', () => {
  it('la página se actualiza sola hasta que queda timbrada, y ahí deja de preguntar', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await abrir(POR_TIMBRAR)
    obtener.mockResolvedValue(TIMBRADA)
    await act(() => vi.advanceTimersByTimeAsync(3000))

    expect(await screen.findByText('0F0E0D0C-0B0A-0908-0706-050403020100')).toBeInTheDocument()
    expect(screen.getByText('Timbrada en el ambiente de pruebas: no tiene validez fiscal.')).toBeInTheDocument()
    expect(screen.getAllByRole('term').slice(0, 4).map((t) => t.textContent)).toEqual([
      'Folio',
      'Fecha',
      'Folio fiscal',
      'Timbrada',
    ])
    expect(screen.getByText(/^5 ene 2027, 10:12/)).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Timbrado' })).not.toBeInTheDocument()
    const lecturas = obtener.mock.calls.length
    await act(() => vi.advanceTimersByTimeAsync(30_000))
    expect(obtener).toHaveBeenCalledTimes(lecturas)
  })

  it('cuando el PAC la rechaza, también cambia el contador del menú (RF-FAC-11)', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await abrir(POR_TIMBRAR)
    expect(screen.queryByText('por atender')).not.toBeInTheDocument()
    vi.mocked(obtenerAvisos).mockResolvedValue({ porAtender: 1, pausas: [] })
    obtener.mockResolvedValue(RECHAZADA)
    await act(() => vi.advanceTimersByTimeAsync(3000))

    expect(await screen.findByText(/^El PAC no la timbró/)).toBeInTheDocument()
    expect(await screen.findByText('por atender')).toBeInTheDocument()
  })

  it('cuando se detiene la cuenta del PAC, también cambia el contador del menú (RF-FAC-11)', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await abrir(POR_TIMBRAR)
    vi.mocked(obtenerAvisos).mockResolvedValue({ porAtender: 1, pausas: ['Sin timbres.'] })
    obtener.mockResolvedValue({ ...POR_TIMBRAR, seguimiento: { ...EN_ESPERA, pausa: 'Sin timbres.' } })
    await act(() => vi.advanceTimersByTimeAsync(3000))

    expect(await screen.findByText(/^El timbrado está detenido/)).toBeInTheDocument()
    expect(await screen.findByText('por atender')).toBeInTheDocument()
  })

  it('deja de preguntar a los 5 minutos, para no mantener abierta la sesión (RNF-SEG-04)', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await abrir(POR_TIMBRAR)
    await act(() => vi.advanceTimersByTimeAsync(400_000))
    const lecturas = obtener.mock.calls.length
    expect(lecturas).toBeGreaterThan(90)
    expect(lecturas).toBeLessThanOrEqual(101)

    await act(() => vi.advanceTimersByTimeAsync(60_000))
    expect(obtener).toHaveBeenCalledTimes(lecturas)
  })

  it('tampoco insiste sin fin si la lectura falla', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await abrir(POR_TIMBRAR)
    obtener.mockRejectedValue(new ApiError(403, 'Ya no tienes permiso.'))
    await act(() => vi.advanceTimersByTimeAsync(400_000))
    expect(screen.getByRole('alert')).toHaveTextContent('Ya no tienes permiso.')
    const lecturas = obtener.mock.calls.length
    expect(lecturas).toBeLessThanOrEqual(101)

    await act(() => vi.advanceTimersByTimeAsync(60_000))
    expect(obtener).toHaveBeenCalledTimes(lecturas)
  })

  it('con el timbrado detenido no pregunta sola: dice por qué y deja reintentar', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    await abrir({ ...POR_TIMBRAR, seguimiento: { ...EN_ESPERA, pausa: 'Sin timbres.' } })
    expect(screen.getByRole('region', { name: 'Timbrado' })).toHaveClass('atencion')
    expect(screen.getByText(/^El timbrado está detenido: Sin timbres\. Arregla la cuenta con el PAC/)).toBeInTheDocument()
    const lecturas = obtener.mock.calls.length
    await act(() => vi.advanceTimersByTimeAsync(10_000))
    expect(obtener).toHaveBeenCalledTimes(lecturas)

    obtener.mockResolvedValue(POR_TIMBRAR)
    fireEvent.click(boton('Reintentar ahora'))
    expect(await screen.findByText(/^Timbrando…/)).toBeInTheDocument()
    expect(reintentarTimbrado).toHaveBeenCalledExactlyOnceWith('x1')
  })

  it('sin respuesta del PAC explica qué sigue', async () => {
    vi.mocked(reintentarTimbrado).mockRejectedValue(new ApiError(409, 'Ya no espera respuesta.'))
    await abrir({ ...POR_TIMBRAR, seguimiento: { ...EN_ESPERA, mensaje: 'No contestó.', intentos: 1 } })

    const region = screen.getByRole('region', { name: 'Timbrado' })
    expect(region).toHaveClass('atencion')
    expect(region).toHaveTextContent(/No contestó\. No se sabe si alcanzó a timbrarla, .*nunca se timbra dos veces\./)
    expect(region).toHaveTextContent(/Próximo intento: 5 ene 2027, 10:11\sa\.\s?m\. Se insiste hasta el 8 ene 2027, 10:11\sa\.\s?m\.Reintentar/)
    fireEvent.click(boton('Reintentar ahora'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Ya no espera respuesta.')
  })
})

describe('Cuando no quedó timbrada (RF-FAC-11)', () => {
  it('una rechazada dice por qué y se corrige sin cambiar de sucursal ni de serie', async () => {
    await abrir(RECHAZADA)
    expect(screen.getByRole('region', { name: 'Timbrado' })).toHaveTextContent(
      /^El PAC no la timbró: Código postal incorrecto\. \(CFDI40148\)$/,
    )
    expect(screen.getByText(/^Rechazada: sin validez fiscal/)).toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()

    expect(screen.getByRole('region', { name: 'Timbrado' })).toHaveClass('atencion')
    expect(boton('Corregir')).toHaveClass('boton')
    expect(boton('Timbrar otra vez')).toHaveClass('boton-secundario')

    fireEvent.click(boton('Corregir'))
    const libres = (etiqueta: string) =>
      within(screen.getByLabelText(etiqueta)).getAllByRole<HTMLOptionElement>('option').filter((o) => !o.disabled).map((o) => o.text)
    expect(libres('Sucursal')).toEqual(['Matriz'])
    expect(libres('Serie')).toEqual(['F'])
    expect(screen.getByLabelText('Serie')).toHaveAccessibleDescription('Conserva su folio: F12.')
    expect(screen.queryByRole('button', { name: 'Corregir' })).not.toBeInTheDocument()

    vi.mocked(editarFactura).mockResolvedValue({ ...RECHAZADA, observaciones: 'Corregida' })
    fireEvent.change(screen.getByLabelText('Observaciones (opcional)'), { target: { value: 'Corregida' } })
    fireEvent.click(boton('Guardar correcciones'))
    expect(await screen.findByText('Correcciones guardadas. Falta timbrarla otra vez.')).toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    // El rechazo ya se atendió: deja de verse y lo siguiente es timbrar.
    expect(screen.queryByText(/^El PAC no la timbró/)).not.toBeInTheDocument()
    expect(screen.getByRole('region', { name: 'Timbrado' })).not.toHaveClass('atencion')
    expect(boton('Timbrar otra vez')).toHaveClass('boton')
    expect(boton('Corregir')).toHaveClass('boton-secundario')

    fireEvent.click(boton('Timbrar otra vez'))
    expect(screen.getByRole('dialog')).toHaveTextContent('Conserva su folio F12 y lleva la fecha de hoy.')
  })

  it('si después de corregirla el PAC la rechaza otra vez, vuelve a decir por qué', async () => {
    await abrir(RECHAZADA)
    fireEvent.click(boton('Corregir'))
    vi.mocked(editarFactura).mockResolvedValue(RECHAZADA)
    fireEvent.click(boton('Guardar correcciones'))
    await screen.findByText(/^Correcciones guardadas/)

    timbrar.mockResolvedValue({ ...RECHAZADA, seguimiento: { ...RECHAZADA.seguimiento!, mensaje: 'Nombre incorrecto.' } })
    fireEvent.click(boton('Timbrar otra vez'))
    fireEvent.click(boton('Sí, timbrar'))

    expect(await screen.findByText(/^El PAC no la timbró: Nombre incorrecto\./)).toBeInTheDocument()
    expect(boton('Corregir')).toHaveClass('boton')
  })

  it('se descarta con su motivo', async () => {
    await abrir(RECHAZADA)
    fireEvent.click(boton('Descartar'))
    const dialogo = screen.getByRole('dialog', { name: 'Descartar la factura F12' })
    fireEvent.click(within(dialogo).getByRole('button', { name: 'Cancelar' }))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    vi.mocked(descartarFactura).mockRejectedValueOnce(
      new ApiError(400, 'Uno o más datos no son válidos.', { errors: { motivo: ['Escribe por qué.'] } }),
    )
    fireEvent.click(boton('Descartar'))
    fireEvent.change(screen.getByLabelText('Motivo'), { target: { value: 'Ya no la quiso.' } })
    fireEvent.click(boton('Sí, descartar'))
    expect(await screen.findByText('Escribe por qué.')).toBeInTheDocument()
    expect(screen.getByLabelText('Motivo')).toBeInvalid()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    vi.mocked(descartarFactura).mockRejectedValueOnce(new ApiError(409, 'Ya cambió.'))
    fireEvent.click(boton('Sí, descartar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Ya cambió.')

    vi.mocked(descartarFactura).mockResolvedValue({
      ...RECHAZADA,
      estado: 'Descartada',
      seguimiento: null,
      puedeCorregirse: false,
      motivoDeDescarte: 'Ya no la quiso.',
    })
    fireEvent.click(boton('Sí, descartar'))
    expect(await screen.findByText('Factura descartada.')).toBeInTheDocument()
    expect(descartarFactura).toHaveBeenLastCalledWith('x1', 'Ya no la quiso.')
    expect(screen.getByText('Motivo: Ya no la quiso.')).toBeInTheDocument()
    expect(screen.getByText(/^Descartada: sin validez fiscal/)).toBeInTheDocument()
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('una vencida espera a que el PAC confirme antes de poder timbrarla otra vez', async () => {
    const { unmount } = await (async () => {
      obtener.mockResolvedValue({ ...POR_TIMBRAR, estado: 'Vencida' })
      return montar()
    })()
    expect(await screen.findByText(/^Pasaron las 72 horas .* Falta que el PAC confirme .* el 5 ene 2027/)).toBeInTheDocument()
    expect(screen.getByText('Vencida: sin validez fiscal.')).toBeInTheDocument()
    expect(boton('Reintentar ahora')).toBeEnabled()
    expect(screen.queryByRole('button', { name: 'Timbrar otra vez' })).not.toBeInTheDocument()
    unmount()

    await abrir({
      ...POR_TIMBRAR,
      estado: 'Vencida',
      puedeCorregirse: true,
      seguimiento: { ...EN_ESPERA, proximoIntentoEn: null },
    })
    expect(screen.getByText(/el PAC confirmó que no la timbró\. Puedes timbrarla otra vez/)).toBeInTheDocument()
    expect(boton('Timbrar otra vez')).toBeEnabled()
    expect(screen.queryByRole('button', { name: 'Reintentar ahora' })).not.toBeInTheDocument()
  })

  it('la forma de pago y el uso se leen por su nombre', async () => {
    vi.mocked(listarClavesSat).mockImplementation(async (catalogo) => [
      {
        clave: catalogo === 'FormaPago' ? '99' : 'G03',
        descripcion: catalogo === 'FormaPago' ? 'Por definir' : 'Gastos en general',
        vigenteDesde: '2022-01-01',
        vigenteHasta: null,
        atributos: {},
      },
    ])
    await abrir(TIMBRADA)

    expect(await screen.findByText('99 · Por definir')).toBeInTheDocument()
    expect(await screen.findByText('G03 · Gastos en general')).toBeInTheDocument()
    vi.mocked(listarClavesSat).mockResolvedValue([])
  })

  it('en producción, la timbrada es un comprobante fiscal', async () => {
    await abrir({ ...TIMBRADA, pac: { nombre: 'PAC', ambiente: 'Produccion' } })
    expect(screen.getByText('Timbrada: es un comprobante fiscal y ya no cambia.')).toBeInTheDocument()
  })
})
