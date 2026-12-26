import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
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
  type Venta,
  type VentasDeArchivo,
  calcularFacturaGlobal,
  crearFacturaGlobal,
  editarFacturaGlobal,
  leerVentasDeArchivo,
  listarFacturas,
  obtenerAvisos,
  obtenerFactura,
  obtenerOpciones,
} from '../api.ts'
import Facturacion from './Facturacion.tsx'

vi.mock('../api.ts', () => ({
  listarFacturas: vi.fn(),
  obtenerFactura: vi.fn(),
  obtenerOpciones: vi.fn(),
  obtenerAvisos: vi.fn(),
  calcularFacturaGlobal: vi.fn(),
  crearFacturaGlobal: vi.fn(),
  editarFacturaGlobal: vi.fn(),
  leerVentasDeArchivo: vi.fn(),
}))
vi.mock('../../comercial/api.ts', () => ({ listarClientes: vi.fn(), listarProductos: vi.fn() }))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ listarClavesSat: vi.fn() }))

const calcular = vi.mocked(calcularFacturaGlobal)
const crear = vi.mocked(crearFacturaGlobal)
const editar = vi.mocked(editarFacturaGlobal)
const leer = vi.mocked(leerVentasDeArchivo)
const obtener = vi.mocked(obtenerFactura)

const TOTALES: Factura['totales'] = {
  subtotal: '100.00',
  descuento: '0.00',
  traslados: [{ impuesto: '002', factor: 'Tasa', tasa: '0.160000', base: '100.00', importe: '16.00' }],
  retenciones: [],
  total: '116.00',
}

const venta = (folio: string, total = '116.00', iva: Venta['iva'] = 'Tasa16'): Venta => ({ folio, total, iva })

const GLOBAL: Factura = {
  id: 'x1',
  estado: 'Borrador',
  emision: null,
  creadaEn: '2026-12-22T18:00:00Z',
  sucursal: { id: 's1', nombre: 'Matriz' },
  serie: { id: 'f', nombre: 'F' },
  cliente: { id: null, nombre: 'PUBLICO EN GENERAL', rfc: 'XAXX010101000', nombreFiscal: 'PUBLICO EN GENERAL' },
  usoCfdi: 'S01',
  metodoPago: 'PUE',
  formaPago: '01',
  observaciones: null,
  retencionDeIsrQuitada: false,
  global: { periodicidad: 'Semanal', mes: 11, anio: 2026, ventas: [venta('T-1'), venta('T-2', '50.00', 'Exento')] },
  descuento: null,
  partidas: [],
  totales: TOTALES,
  pac: { nombre: 'PAC simulado', ambiente: 'Pruebas' },
  timbre: null,
  seguimiento: null,
  motivoDeDescarte: null,
  puedeCorregirse: false,
  avisos: [],
}

const RUTA = '/facturacion/facturas'

const montar = (ruta: string, permisos: Permiso[] = ['Timbrar']) =>
  render(
    <ConContexto valor={contextoFalso(conSesion({ permisos }))}>
      <RutasEnMemoria ruta={ruta}>
        <Routes>
          <Route path="/facturacion/*" element={<Facturacion />} />
        </Routes>
      </RutasEnMemoria>
    </ConContexto>,
  )

const boton = (nombre: string) => screen.getByRole<HTMLButtonElement>('button', { name: nombre })
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })
/** Lo que dice cada renglón de la lista de ventas. */
const ventas = (lista = 'Ventas de la factura') =>
  within(screen.getByRole('region', { name: lista }))
    .getAllByRole('row')
    .slice(1)
    .map((r) => r.textContent)

async function abrirNueva() {
  montar(`${RUTA}/nueva-global`)
  await screen.findByRole('form', { name: 'Factura global' })
  await waitFor(() => expect(within(campo('Forma de pago')).getAllByRole('option')).toHaveLength(3))
  escribir('Forma de pago', '01')
}

function agregar(folio: string, total: string, iva = 'Tasa16') {
  escribir('Folio del ticket o nota', folio)
  escribir('Total con IVA', total)
  escribir('IVA incluido', iva)
  fireEvent.click(boton('Agregar venta'))
}

const subir = (nombre = 'ventas.xlsx') => {
  const archivo = new File(['x'], nombre)
  fireEvent.change(campo('O agrégalas de un archivo'), { target: { files: [archivo] } })
  return archivo
}

beforeEach(() => {
  vi.useFakeTimers({ now: new Date(2026, 11, 25, 12), toFake: ['Date'] })
  vi.mocked(listarClavesSat)
    .mockReset()
    .mockResolvedValue(
      ['01', '03', '99'].map((clave) => ({
        clave,
        descripcion: `Clave ${clave}`,
        vigenteDesde: '2022-01-01',
        vigenteHasta: null,
        atributos: {},
      })),
    )
  vi.mocked(obtenerOpciones)
    .mockReset()
    .mockResolvedValue([
      { id: 's1', nombre: 'Matriz', series: [{ id: 'f', prefijo: 'F', predeterminada: true }] },
      { id: 's2', nombre: 'Norte', series: [{ id: 'n', prefijo: 'N', predeterminada: true }] },
    ])
  vi.mocked(obtenerAvisos).mockReset().mockResolvedValue({ porAtender: 0, pausas: [] })
  vi.mocked(listarFacturas).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
  obtener.mockReset().mockResolvedValue(GLOBAL)
  calcular.mockReset().mockResolvedValue(TOTALES)
  crear.mockReset().mockResolvedValue(GLOBAL)
  editar.mockReset().mockResolvedValue(GLOBAL)
  leer.mockReset().mockResolvedValue({ ventas: [venta('A-1'), venta('A-2')], totales: { ...TOTALES, total: '232.00' } })
})
afterEach(() => void vi.useRealTimers())

describe('Factura global: la captura (RF-FAC-14)', () => {
  it('se abre desde el listado y propone el mes en curso', async () => {
    montar(RUTA)
    fireEvent.click(await screen.findByRole('link', { name: 'Factura global' }))

    expect(await screen.findByRole('heading', { name: 'Nueva factura global' })).toBeInTheDocument()
    await screen.findByRole('form', { name: 'Factura global' })
    expect(campo('Periodicidad')).toHaveValue('Mensual')
    expect(campo('Mes')).toHaveDisplayValue('diciembre')
    expect(campo('Año')).toHaveValue('2026')
    expect(campo('Sucursal')).toHaveValue('s1')
    expect(campo('Serie')).toHaveValue('f')
    expect(screen.getByText('Todavía no hay ventas.')).toBeInTheDocument()
  })

  it.each([
    [new Date(2027, 0, 3), 'diciembre', '2026'],
    [new Date(2027, 0, 4), 'enero', '2027'],
  ])('los primeros días propone el mes que acaba de cerrar (%s)', async (hoy, mes, anio) => {
    vi.setSystemTime(hoy)
    await abrirNueva()

    expect(campo('Mes')).toHaveDisplayValue(mes)
    expect(campo('Año')).toHaveValue(anio)
  })

  it('guarda el periodo con sus ventas y abre el borrador', async () => {
    await abrirNueva()
    expect(campo('Forma de pago')).toHaveAccessibleDescription('La de la venta de mayor importe.')
    expect(campo('Forma de pago')).not.toHaveTextContent('99')
    escribir('Periodicidad', 'Diaria')
    escribir('Mes', '11')
    escribir('Sucursal', 's2')
    escribir('Observaciones (opcional)', 'Mostrador')
    agregar('T-1', '1160')
    agregar('T-2', '50', 'Exento')

    expect(ventas()).toEqual(['T-2Exento$50.00Quitar', 'T-116 %$1,160.00Quitar'])
    expect(screen.getByText('2 ventas en total.')).toBeInTheDocument()
    expect(campo('Folio del ticket o nota')).toHaveFocus()
    expect(await screen.findByLabelText('Totales')).toHaveTextContent('IVA 16 %$16.00Total$116.00')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByRole('status')).toHaveTextContent('Borrador guardado.')
    expect(crear).toHaveBeenCalledWith({
      sucursalId: 's2',
      serieId: 'n',
      periodicidad: 'Diaria',
      mes: 11,
      anio: 2026,
      formaPago: '01',
      observaciones: 'Mostrador',
      ventas: [venta('T-1', '1160'), venta('T-2', '50', 'Exento')],
    })
  })

  it('Enter agrega la venta en vez de guardar, y solo si está completa', async () => {
    await abrirNueva()
    escribir('Folio del ticket o nota', 'T-1')
    expect(boton('Agregar venta')).toBeDisabled()
    fireEvent.keyDown(campo('Folio del ticket o nota'), { key: 'Enter' })
    expect(screen.getByText('Todavía no hay ventas.')).toBeInTheDocument()

    escribir('Total con IVA', '20')
    fireEvent.keyDown(campo('Total con IVA'), { key: 'a' })
    expect(screen.getByText('Todavía no hay ventas.')).toBeInTheDocument()
    expect(fireEvent.keyDown(campo('Total con IVA'), { key: 'Enter' })).toBe(false)

    expect(ventas()).toEqual(['T-116 %$20.00Quitar'])
    expect(screen.getByText('1 venta en total.')).toBeInTheDocument()
    expect(campo('Folio del ticket o nota')).toHaveValue('')
    expect(campo('Total con IVA')).toHaveValue('')
    expect(crear).not.toHaveBeenCalled()
  })

  it('no guarda si queda una venta a medio escribir', async () => {
    await abrirNueva()
    agregar('T-1', '20')
    escribir('Folio del ticket o nota', 'T-2')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Agrega la venta que estás escribiendo')
    expect(crear).not.toHaveBeenCalled()

    escribir('Folio del ticket o nota', '')
    fireEvent.click(boton('Guardar borrador'))
    await waitFor(() => expect(crear).toHaveBeenCalled())
  })

  it('quita una venta y vuelve a calcular; sin ventas no hay totales', async () => {
    await abrirNueva()
    agregar('T-1', '20')
    agregar('T-2', '30')
    await waitFor(() => expect(calcular).toHaveBeenCalledWith([venta('T-1', '20'), venta('T-2', '30')], expect.anything()))
    fireEvent.click(boton('Quitar la venta T-1'))

    expect(ventas()).toEqual(['T-216 %$30.00Quitar'])
    await waitFor(() => expect(calcular).toHaveBeenLastCalledWith([venta('T-2', '30')], expect.anything()))
    fireEvent.click(boton('Quitar la venta T-2'))
    expect(screen.queryByLabelText('Totales')).not.toBeInTheDocument()
  })

  it('pone primero las ventas con error, y al quitarlas deja de decirlo', async () => {
    calcular.mockImplementation(async (v) => {
      if (v.length < 3) return TOTALES
      throw new ApiError(400, 'Revisa los datos', { errors: { 'ventas.0.total': ['El total debe ser mayor que cero.'] } })
    })
    await abrirNueva()
    agregar('T-1', 'abc')
    agregar('T-2', '30')
    agregar('T-3', '40')

    expect(await screen.findByRole('alert')).toHaveTextContent('Hay 1 venta por corregir. Quítala y agrégala bien.')
    expect(ventas()).toEqual([
      'T-1El total debe ser mayor que cero.16 %abcQuitar',
      'T-316 %$40.00Quitar',
      'T-216 %$30.00Quitar',
    ])
    fireEvent.click(boton('Quitar la venta T-1'))
    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
  })

  it('si no se puede calcular por otra cosa, lo dice', async () => {
    calcular.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    await abrirNueva()
    agregar('T-1', '20')
    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')

    calcular.mockRejectedValue(new ApiError(400, 'Revisa', { errors: { ventas: ['El total es demasiado grande.'] } }))
    agregar('T-2', '20')
    expect(await screen.findByText('El total es demasiado grande.')).toBeInTheDocument()
  })

  it('al guardar, cada error va en su venta o en su campo', async () => {
    crear.mockRejectedValue(
      new ApiError(400, 'Revisa los datos', {
        errors: {
          anio: ['Escribe el año.'],
          'ventas.0.folio': ['La venta T-1 ya está en la factura global F-1.'],
          'ventas.1.folio': ['La venta T-2 ya está en la factura global F-1.'],
        },
      }),
    )
    await abrirNueva()
    escribir('Año', 'dos')
    agregar('T-1', '20')
    agregar('T-2', '20')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Hay 2 ventas por corregir.')
    expect(crear.mock.calls[0][0].anio).toBeNull()
    expect(campo('Año')).toHaveAccessibleDescription('Escribe el año.')
    expect(ventas()[0]).toContain('La venta T-2 ya está en la factura global F-1.')
    expect(ventas()[1]).toContain('La venta T-1 ya está en la factura global F-1.')
  })

  it('un error que no es de una venta se dice arriba del botón', async () => {
    crear.mockRejectedValue(new ApiError(400, 'Revisa', { errors: { ventas: ['Agrega al menos una venta.'] } }))
    await abrirNueva()
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Agrega al menos una venta.')
    expect(boton('Guardar borrador')).toBeEnabled()
  })

  it('antes de perder lo capturado pregunta', async () => {
    await abrirNueva()
    escribir('Folio del ticket o nota', 'T-1')
    fireEvent.click(screen.getByRole('link', { name: '‹ Facturas' }))

    expect(await screen.findByRole('dialog', { name: '¿Salir sin guardar?' })).toBeInTheDocument()
  })

  it('sin sucursales ni series no se puede capturar, y quien solo ve no la abre', async () => {
    vi.mocked(obtenerOpciones).mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    const { unmount } = montar(`${RUTA}/nueva-global`)
    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    unmount()

    montar(RUTA, ['VerFacturas'])
    expect(await screen.findByText('Todavía no hay facturas.')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Factura global' })).not.toBeInTheDocument()
  })
})

describe('Factura global: ventas de un archivo (RF-FAC-15)', () => {
  it('las agrega a las que ya había, sin guardarlas', async () => {
    await abrirNueva()
    agregar('T-1', '20')
    const archivo = subir()

    expect(await screen.findByText(/^Se agregaron 2 ventas/)).toHaveTextContent('por $232.00. Todavía no se guardan.')
    expect(leer).toHaveBeenCalledWith(archivo, 's1', null)
    expect(ventas().map((v) => v?.slice(0, 3))).toEqual(['A-2', 'A-1', 'T-1'])
    expect(crear).not.toHaveBeenCalled()
  })

  it('con una sola lo dice en singular; cancelar la elección no hace nada', async () => {
    leer.mockResolvedValue({ ventas: [venta('A-1')], totales: TOTALES })
    await abrirNueva()
    fireEvent.change(campo('O agrégalas de un archivo'), { target: { files: [] } })
    expect(leer).not.toHaveBeenCalled()
    subir()

    expect(await screen.findByText(/^Se agregó 1 venta del/)).toBeInTheDocument()
  })

  it('mientras lo lee no deja guardar ni capturar', async () => {
    let terminar: (leidas: VentasDeArchivo) => void = () => {}
    leer.mockReturnValue(new Promise((r) => (terminar = r)))
    await abrirNueva()
    subir()

    expect(await screen.findByText('Leyendo el archivo…')).toBeInTheDocument()
    expect(boton('Guardar borrador')).toBeDisabled()
    expect(campo('O agrégalas de un archivo')).toBeDisabled()
    terminar({ ventas: [venta('A-1')], totales: TOTALES })
    await waitFor(() => expect(boton('Guardar borrador')).toBeEnabled())
  })

  it('si tiene errores dice todas las filas y no agrega nada', async () => {
    leer.mockRejectedValue(
      new ApiError(400, 'Revisa', { errors: { archivo: ['Fila 2: Falta el folio.', 'Fila 9: Falta el total.'] } }),
    )
    await abrirNueva()
    subir()

    const alerta = await screen.findByRole('alert')
    expect(alerta).toHaveTextContent('No se agregó ninguna venta del archivo.')
    expect(within(alerta).getAllByRole('listitem').map((f) => f.textContent)).toEqual([
      'Fila 2: Falta el folio.',
      'Fila 9: Falta el total.',
    ])
    expect(screen.getByText('Todavía no hay ventas.')).toBeInTheDocument()
  })

  it('si no se pudo subir, dice por qué', async () => {
    leer.mockRejectedValue(new ApiError(413, 'El archivo es demasiado grande.'))
    await abrirNueva()
    subir()

    expect(await screen.findByRole('alert')).toHaveTextContent('El archivo es demasiado grande.')
  })

  it('ofrece un ejemplo con los encabezados que se esperan', async () => {
    await abrirNueva()

    const ejemplo = screen.getByRole('link', { name: 'Descargar un ejemplo' })
    expect(ejemplo).toHaveAttribute('download', 'ventas-factura-global.csv')
    expect(decodeURIComponent(ejemplo.getAttribute('href')!.split(',')[1])).toMatch(/^\uFEFFFolio,Total,IVA\r\nT-1001,116.00,16\r\n/)
  })

  it('muestra las ventas de 50 en 50', async () => {
    leer.mockResolvedValue({ ventas: Array.from({ length: 120 }, (_, i) => venta(`A-${i}`)), totales: TOTALES })
    await abrirNueva()
    subir()
    await screen.findByText('120 ventas en total.')
    expect(ventas()).toHaveLength(50)

    fireEvent.click(boton('Cargar más'))
    fireEvent.click(boton('Cargar más'))
    expect(ventas()).toHaveLength(120)
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })
})

describe('Factura global: ya guardada (RF-FAC-14)', () => {
  it('el borrador se abre con lo que tiene y se edita', async () => {
    montar(`${RUTA}/x1`)
    await screen.findByRole('form', { name: 'Factura global' })
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(/^Factura global$/)
    expect(campo('Periodicidad')).toHaveValue('Semanal')
    expect(campo('Mes')).toHaveValue('11')
    expect(ventas()).toEqual(['T-2Exento$50.00Quitar', 'T-116 %$116.00Quitar'])
    expect(boton('Timbrar')).toBeEnabled()

    fireEvent.click(boton('Quitar la venta T-2'))
    expect(boton('Timbrar')).toBeDisabled()
    subir()
    await screen.findByText(/^Se agregaron 2 ventas/)
    expect(leer).toHaveBeenCalledWith(expect.anything(), 's1', 'x1')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByText('Borrador guardado.')).toBeInTheDocument()
    expect(editar).toHaveBeenCalledWith(
      'x1',
      expect.objectContaining({ mes: 11, anio: 2026, ventas: [venta('T-1'), venta('A-1'), venta('A-2')] }),
    )
    await waitFor(() => expect(boton('Timbrar')).toBeEnabled())
    expect(screen.queryByText(/Todavía no se guardan/)).not.toBeInTheDocument()
  })

  it('la rechazada se corrige conservando su folio', async () => {
    obtener.mockResolvedValue({
      ...GLOBAL,
      estado: 'Rechazada',
      puedeCorregirse: true,
      emision: { folio: 'F-7', fecha: '2026-12-01T10:00:00' },
    })
    montar(`${RUTA}/x1`)
    fireEvent.click(await screen.findByRole('button', { name: 'Corregir' }))

    expect(await screen.findByRole('button', { name: 'Guardar correcciones' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Factura global F-7')
  })

  it('quien solo ve facturas consulta su periodo y sus ventas por partes', async () => {
    obtener.mockResolvedValue({
      ...GLOBAL,
      global: { ...GLOBAL.global!, ventas: Array.from({ length: 60 }, (_, i) => venta(`T-${i}`)) },
    })
    montar(`${RUTA}/x1`, ['VerFacturas'])

    expect(await screen.findByText('Semanal, noviembre de 2026')).toBeInTheDocument()
    expect(screen.getByText('60')).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Partidas' })).not.toBeInTheDocument()
    expect(ventas('Ventas')).toHaveLength(50)
    expect(ventas('Ventas')[0]).toBe('T-016 %$116.00')
    fireEvent.click(boton('Cargar más'))
    expect(ventas('Ventas')).toHaveLength(60)
  })
})
