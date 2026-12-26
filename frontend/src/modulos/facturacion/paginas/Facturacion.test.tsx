import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { type ClaveSat, listarClavesSat } from '../../../compartido/catalogos/api.ts'
import type { Permiso } from '../../../compartido/sesion/permisos.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { RutasEnMemoria } from '../../../pruebas/RutasEnMemoria.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { type Cliente, type Producto, listarClientes, listarProductos } from '../../comercial/api.ts'
import {
  type Factura,
  type FacturaDeLista,
  type SucursalParaFacturar,
  calcularFactura,
  crearFactura,
  editarFactura,
  eliminarFactura,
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
  calcularFactura: vi.fn(),
  crearFactura: vi.fn(),
  editarFactura: vi.fn(),
  eliminarFactura: vi.fn(),
  obtenerAvisos: vi.fn(),
  obtenerPac: vi.fn(),
  guardarPac: vi.fn(),
  probarPac: vi.fn(),
  timbrarFactura: vi.fn(),
  reintentarTimbrado: vi.fn(),
  descartarFactura: vi.fn(),
}))
vi.mock('../../comercial/api.ts', () => ({ listarClientes: vi.fn(), listarProductos: vi.fn() }))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ listarClavesSat: vi.fn() }))

const listar = vi.mocked(listarFacturas)
const obtener = vi.mocked(obtenerFactura)
const calcular = vi.mocked(calcularFactura)
const crear = vi.mocked(crearFactura)
const editar = vi.mocked(editarFactura)
const eliminar = vi.mocked(eliminarFactura)
const clientes = vi.mocked(listarClientes)
const productos = vi.mocked(listarProductos)

const OPCIONES: SucursalParaFacturar[] = [
  {
    id: 's1',
    nombre: 'Matriz',
    series: [
      { id: 'g', prefijo: 'G', predeterminada: false },
      { id: 'f', prefijo: 'F', predeterminada: true },
    ],
  },
  { id: 's2', nombre: 'Norte', series: [] },
]

const TOTALES: Factura['totales'] = {
  subtotal: '1000.00',
  descuento: '0.00',
  traslados: [{ impuesto: '002', factor: 'Tasa', tasa: '0.160000', base: '1000.00', importe: '160.00' }],
  retenciones: [],
  total: '1160.00',
}

const FACTURA: Factura = {
  id: 'x1',
  estado: 'Borrador',
  emision: null,
  creadaEn: '2026-12-22T18:00:00Z',
  sucursal: { id: 's1', nombre: 'Matriz' },
  serie: { id: 'f', nombre: 'F' },
  cliente: { id: 'c1', nombre: 'Aceros', rfc: 'XYZ010101AB1', nombreFiscal: 'ACEROS DEL NORTE' },
  usoCfdi: 'G03',
  metodoPago: 'PUE',
  formaPago: '03',
  observaciones: 'En bodega',
  retencionDeIsrQuitada: false,
  global: null,
  descuento: null,
  partidas: [
    {
      productoId: 'p1',
      descripcion: 'Laptop',
      numeroIdentificacion: 'LAP-01',
      cantidad: '2',
      valorUnitario: '1500.00',
      importe: '3000.00',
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

const DE_LISTA: FacturaDeLista = {
  id: 'x1',
  estado: 'Borrador',
  folio: null,
  creadaEn: '2026-12-22T18:00:00Z',
  cliente: 'Aceros',
  rfc: 'XYZ010101AB1',
  metodoPago: 'PPD',
  total: '1160.00',
}

const cliente = (id: string, nombre: string, rfc: string | null): Cliente => ({
  id,
  nombre,
  datosFiscales: rfc
    ? {
        rfc,
        nombreFiscal: nombre.toUpperCase(),
        regimenFiscal: '601',
        codigoPostal: '64000',
        usoCfdi: 'G01',
        domicilio: null,
      }
    : null,
  correo: null,
  telefono: null,
})

const LAPTOP: Producto = {
  id: 'p1',
  descripcion: 'Laptop',
  numeroIdentificacion: 'LAP-01',
  claveProdServ: '43211503',
  claveUnidad: 'H87',
  precioUnitario: '1000.00',
  objetoImp: '02',
  iva: 'Tasa16',
  retencionDeIva: 'Ninguna',
}

const CLAVES: Record<string, string[]> = {
  UsoCfdi: ['G03', 'G01', 'CP01', 'CN01'],
  FormaPago: ['03', '01', '99'],
}

const RUTA = '/facturacion/facturas'
const CAPTURA: Permiso[] = ['Timbrar', 'CambiarPrecios']

const montar = (ruta = RUTA, permisos: Permiso[] = CAPTURA) =>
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
const campo = (etiqueta: string, i = 0) => screen.getAllByLabelText<HTMLInputElement>(etiqueta)[i]
const escribir = (etiqueta: string, value: string, i = 0) =>
  fireEvent.change(campo(etiqueta, i), { target: { value } })
const opciones = (etiqueta: string) => within(campo(etiqueta)).getAllByRole('option').map((o) => o.textContent)
const totales = () => screen.getByLabelText('Totales').textContent

async function elegir(etiqueta: string, buscar: string, opcion: string | RegExp, i = 0) {
  escribir(etiqueta, buscar, i)
  fireEvent.click(await screen.findByRole('option', { name: opcion }))
}

async function abrirNueva(permisos = CAPTURA) {
  montar(`${RUTA}/nueva`, permisos)
  await screen.findByRole('form', { name: 'Factura' })
}

/** Aceros compra una laptop, por transferencia. */
async function capturar() {
  await elegir('Cliente', 'ace', /^Aceros/)
  await elegir('Producto o servicio', 'lap', /^Laptop/)
  await waitFor(() => expect(opciones('Forma de pago')).toContain('03 · Clave 03'))
  escribir('Forma de pago', '03')
}

beforeEach(() => {
  vi.mocked(listarClavesSat).mockReset().mockImplementation(async (catalogo) =>
    CLAVES[catalogo].map((clave): ClaveSat => ({
      clave,
      descripcion: `Clave ${clave}`,
      vigenteDesde: '2022-01-01',
      vigenteHasta: null,
      atributos: {},
    })),
  )
  vi.mocked(obtenerOpciones).mockReset().mockResolvedValue(OPCIONES)
  vi.mocked(obtenerAvisos).mockReset().mockResolvedValue({ porAtender: 0, pausas: [] })
  listar.mockReset().mockResolvedValue({ elementos: [DE_LISTA], siguienteCursor: null })
  obtener.mockReset().mockResolvedValue(FACTURA)
  calcular.mockReset().mockResolvedValue({ importes: ['1000.00', '50.00'], totales: TOTALES, tocaRetencionDeIsr: false })
  crear.mockReset().mockResolvedValue(FACTURA)
  editar.mockReset().mockResolvedValue(FACTURA)
  eliminar.mockReset().mockResolvedValue(undefined)
  clientes.mockReset().mockResolvedValue({
    elementos: [
      cliente('c1', 'Aceros', 'XYZ010101AB1'),
      cliente('c2', 'Prospecto', null),
      cliente('c3', 'Mostrador', 'XAXX010101000'),
    ],
    siguienteCursor: null,
  })
  productos.mockReset().mockResolvedValue({ elementos: [LAPTOP], siguienteCursor: null })
})

describe('Facturación › Facturas: el listado (RF-FAC-01)', () => {
  it('dice de quién es cada factura, por cuánto, de cuándo y en qué estado', async () => {
    listar.mockResolvedValue({
      elementos: [
        DE_LISTA,
        { ...DE_LISTA, id: 'x2', estado: 'PorTimbrar', folio: 'F12', cliente: 'Prospecto', rfc: null, metodoPago: 'PUE' },
      ],
      siguienteCursor: null,
    })
    montar('/facturacion')

    const filas = (await screen.findAllByRole('row')).slice(1)
    expect(filas.map((f) => within(f).getByRole('rowheader').textContent)).toEqual([
      'AcerosXYZ010101AB1',
      'ProspectoSin datos fiscales',
    ])
    expect(within(filas[0]).getAllByRole('cell').slice(0, 5).map((c) => c.textContent)).toEqual([
      'Borrador',
      'Sin folio',
      '$1,160.00',
      '22 dic 2026',
      'A crédito (PPD)',
    ])
    expect(within(filas[1]).getAllByRole('cell').map((c) => c.textContent)).toEqual([
      'Por timbrar',
      'F12',
      '$1,160.00',
      '22 dic 2026',
      'De contado (PUE)',
      '',
    ])
    // Solo un borrador se puede eliminar.
    expect(within(filas[0]).getByRole('button', { name: 'Eliminar el borrador de Aceros' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Aceros' })).toHaveAttribute('href', `${RUTA}/x1`)
    expect(screen.getByRole('link', { name: 'Nueva factura' })).toHaveAttribute('href', `${RUTA}/nueva`)
  })

  it('busca, pide más páginas y dice cuando no hay nada', async () => {
    listar.mockResolvedValue({ elementos: [DE_LISTA], siguienteCursor: 'cur1' })
    montar()
    fireEvent.click(await screen.findByRole('button', { name: 'Cargar más' }))
    await waitFor(() => expect(listar).toHaveBeenLastCalledWith('', false, 'cur1', expect.anything()))

    listar.mockResolvedValue({ elementos: [], siguienteCursor: null })
    escribir('Buscar por folio, cliente o RFC', '  papel ')

    expect(await screen.findByText('Nada coincide con «papel».')).toBeInTheDocument()
    expect(listar).toHaveBeenLastCalledWith('papel', false, undefined, expect.anything())
    escribir('Buscar por folio, cliente o RFC', '')
    await waitFor(() => expect(screen.queryByText(/Nada coincide/)).not.toBeInTheDocument())
  })

  it('dice qué hay que atender y lo filtra (RF-FAC-11)', async () => {
    vi.mocked(obtenerAvisos).mockResolvedValue({ porAtender: 2, pausas: ['Sin timbres.'] })
    montar()

    const avisos = await screen.findByRole('region', { name: 'Por atender' })
    expect(avisos).toHaveTextContent('El timbrado está detenido: Sin timbres.')
    expect(avisos).toHaveTextContent('2 facturas necesitan atención: rechazadas, vencidas o detenidas por la cuenta del PAC.')
    listar.mockResolvedValue({ elementos: [], siguienteCursor: null })
    fireEvent.click(boton('Ver solo esas'))

    expect(await screen.findByText('Ninguna factura necesita atención.')).toBeInTheDocument()
    expect(listar).toHaveBeenLastCalledWith('', true, undefined, expect.anything())
    fireEvent.click(boton('Ver todas'))
    await waitFor(() => expect(boton('Ver solo esas')).toBeInTheDocument())
  })

  it('con una sola lo dice en singular, y sin pendientes no estorba', async () => {
    vi.mocked(obtenerAvisos).mockResolvedValue({ porAtender: 1, pausas: [] })
    const { unmount } = montar()
    expect(await screen.findByText(/^1 factura necesita atención/)).toBeInTheDocument()
    unmount()

    vi.mocked(obtenerAvisos).mockResolvedValue({ porAtender: 0, pausas: [] })
    montar()
    await screen.findByRole('table')
    expect(screen.queryByRole('region', { name: 'Por atender' })).not.toBeInTheDocument()
  })

  it('sin facturas y si falla, lo dice', async () => {
    listar.mockResolvedValue({ elementos: [], siguienteCursor: null })
    const { unmount } = montar()
    expect(screen.getByText('Cargando facturas…')).toBeInTheDocument()
    expect(await screen.findByText('Todavía no hay facturas.')).toBeInTheDocument()
    unmount()

    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    montar()
    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByText('Cargando facturas…')).not.toBeInTheDocument()
  })

  it('elimina un borrador después de confirmar', async () => {
    montar()
    fireEvent.click(await screen.findByRole('button', { name: 'Eliminar el borrador de Aceros' }))
    expect(screen.getByRole('dialog', { name: 'Eliminar el borrador de Aceros' })).toHaveTextContent('Es por $1,160.00.')
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(eliminar).not.toHaveBeenCalled()

    eliminar.mockRejectedValueOnce(new ApiError(404, 'La factura no existe.'))
    fireEvent.click(boton('Eliminar el borrador de Aceros'))
    fireEvent.click(boton('Sí, eliminar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('La factura no existe.')

    listar.mockResolvedValue({ elementos: [], siguienteCursor: null })
    fireEvent.click(boton('Sí, eliminar'))
    expect(await screen.findByRole('status')).toHaveTextContent('Se eliminó el borrador de Aceros.')
    expect(eliminar).toHaveBeenLastCalledWith('x1')
    expect(await screen.findByText('Todavía no hay facturas.')).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('quien solo ve facturas no captura ni elimina', async () => {
    montar(`${RUTA}/otra/ruta`, ['VerFacturas'])

    await screen.findByRole('table')
    expect(screen.queryByRole('link', { name: 'Nueva factura' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Eliminar/ })).not.toBeInTheDocument()
  })
})

describe('Facturación › Facturas: la captura (RF-FAC-01)', () => {
  it('propone la primera sucursal con su serie predeterminada, de contado y con una partida', async () => {
    await abrirNueva()

    expect([campo('Sucursal').value, campo('Serie').value, campo('Pago').value]).toEqual(['s1', 'f', 'PUE'])
    expect(opciones('Serie')).toEqual(['Elige una serie', 'G', 'F'])
    expect(screen.getAllByRole('listitem', { name: /^Partida/ })).toHaveLength(1)
    expect([campo('Cantidad').value, campo('Precio sin IVA').value]).toEqual(['1', ''])
    expect(boton('Quitar la partida 1')).toBeDisabled()
    expect(calcular).not.toHaveBeenCalled()
    expect(screen.queryByLabelText('Totales')).not.toBeInTheDocument()
  })

  it('guarda lo capturado y abre el borrador', async () => {
    await abrirNueva()
    await capturar()
    expect(campo('Cliente').value).toBe('Aceros · XYZ010101AB1')
    expect(campo('Uso de CFDI').value).toBe('G01')
    expect(campo('Producto o servicio').value).toBe('Laptop · LAP-01')
    expect(campo('Precio sin IVA').value).toBe('1,000.00')
    escribir('Cantidad', '2')
    escribir('Observaciones (opcional)', 'Urgente')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByRole('heading', { name: 'Factura de Aceros' })).toBeInTheDocument()
    expect(screen.getByText('Borrador guardado.')).toBeInTheDocument()
    expect(crear).toHaveBeenCalledExactlyOnceWith({
      sucursalId: 's1',
      serieId: 'f',
      clienteId: 'c1',
      usoCfdi: 'G01',
      metodoPago: 'PUE',
      formaPago: '03',
      observaciones: 'Urgente',
      partidas: [{ productoId: 'p1', cantidad: '2', valorUnitario: '1,000.00', descuento: null }],
      quitarRetencionDeIsr: false,
      descuento: null,
    })
    expect(obtener).toHaveBeenCalledWith('x1', expect.anything())
  })

  it('antes de perder lo capturado pregunta; lo recién guardado ya no', async () => {
    await abrirNueva()
    await elegir('Cliente', 'ace', /^Aceros/)
    fireEvent.click(screen.getByRole('link', { name: '‹ Facturas' }))
    expect(await screen.findByRole('dialog', { name: '¿Salir sin guardar?' })).toBeInTheDocument()
    fireEvent.click(boton('Seguir aquí'))
    expect(campo('Cliente').value).toBe('Aceros · XYZ010101AB1')

    await capturar()
    fireEvent.click(boton('Guardar borrador'))
    expect(await screen.findByText('Borrador guardado.')).toBeInTheDocument()
    fireEvent.click(await screen.findByRole('link', { name: '‹ Facturas' }))
    expect(await screen.findByRole('heading', { name: 'Facturas' })).toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('los totales los calcula el servidor con las partidas completas', async () => {
    calcular.mockResolvedValue({
      importes: ['1000.00', '50.00'],
      totales: {
        subtotal: '1050.00',
        descuento: '0.00',
        traslados: [
          { impuesto: '002', factor: 'Tasa', tasa: '0.160000', base: '1000.00', importe: '160.00' },
          { impuesto: '002', factor: 'Exento', tasa: null, base: '50.00', importe: null },
        ],
        retenciones: [{ impuesto: '001', importe: '12.50' }],
        total: '1197.50',
      },
      tocaRetencionDeIsr: false,
    })
    await abrirNueva()
    await elegir('Producto o servicio', 'lap', 'Laptop · LAP-01 · $1,000.00')

    expect(await screen.findByText('$1,197.50')).toBeInTheDocument()
    expect(calcular).toHaveBeenLastCalledWith(
      null,
      {
        clienteId: null,
        partidas: [{ productoId: 'p1', cantidad: '1', valorUnitario: '1,000.00', descuento: null }],
        quitarRetencionDeIsr: false,
        descuento: null,
      },
      expect.anything(),
    )
    expect(totales()).toBe(
      'Subtotal$1,050.00IVA 16 %$160.00IVA exentosobre $50.00Retención de ISR−$12.50Total$1,197.50',
    )
    expect(screen.getByRole('listitem', { name: 'Partida 1' })).toHaveTextContent('Importe$1,000.00')

    fireEvent.click(boton('Agregar partida'))
    expect(screen.queryByLabelText('Totales')).not.toBeInTheDocument()
    expect(screen.getByRole('listitem', { name: 'Partida 2' })).toHaveTextContent('Importe—')
    await elegir('Producto o servicio', 'lap', /^Laptop/, 1)
    escribir('Cantidad', '3', 1)
    await waitFor(() =>
      expect(calcular).toHaveBeenLastCalledWith(
        null,
        expect.objectContaining({
          partidas: [
            { productoId: 'p1', cantidad: '1', valorUnitario: '1,000.00', descuento: null },
            { productoId: 'p1', cantidad: '3', valorUnitario: '1,000.00', descuento: null },
          ],
        }),
        expect.anything(),
      ),
    )

    fireEvent.click(boton('Quitar la partida 1'))
    expect(screen.getAllByRole('listitem', { name: /^Partida/ })).toHaveLength(1)
    expect(campo('Cantidad').value).toBe('3')
  })

  it.each([['Cantidad'], ['Precio sin IVA']])('sin %s no se calcula ni quedan los totales de antes', async (etiqueta) => {
    await abrirNueva()
    await elegir('Producto o servicio', 'lap', /^Laptop/)
    expect(await screen.findByLabelText('Totales')).toBeInTheDocument()
    calcular.mockClear()

    escribir(etiqueta, '  ')
    expect(screen.queryByLabelText('Totales')).not.toBeInTheDocument()
    // Más que la espera de useRetrasado.
    await new Promise((listo) => setTimeout(listo, 600))
    expect(calcular).not.toHaveBeenCalled()
  })

  describe('la retención de ISR (RF-FIS-03)', () => {
    const QUITAR = 'Quitar la retención de ISR'
    const AVISO = /^A esta factura le toca retención de ISR de 1\.25 % y se timbrará sin ella\./
    const casilla = () => screen.findByLabelText<HTMLInputElement>(QUITAR)

    beforeEach(() => {
      calcular.mockImplementation(async (_, { clienteId, quitarRetencionDeIsr }) => ({
        importes: ['1000.00'],
        totales: {
          ...TOTALES,
          retenciones: clienteId === 'c1' && !quitarRetencionDeIsr ? [{ impuesto: '001', importe: '12.50' }] : [],
        },
        tocaRetencionDeIsr: clienteId === 'c1',
      }))
    })

    it('se propone según el cliente y se puede quitar, con un aviso', async () => {
      await abrirNueva()
      await elegir('Producto o servicio', 'lap', /^Laptop/)
      expect(await screen.findByLabelText('Totales')).toBeInTheDocument()
      expect(screen.queryByLabelText(QUITAR)).not.toBeInTheDocument()

      await capturar()
      expect(await casilla()).not.toBeChecked()
      expect(totales()).toContain('Retención de ISR−$12.50')
      expect(screen.queryByText(AVISO)).not.toBeInTheDocument()

      fireEvent.click(await casilla())
      expect(screen.getByText(AVISO)).toHaveAttribute('role', 'status')
      await waitFor(() => expect(totales()).not.toContain('Retención'))
      fireEvent.click(boton('Guardar borrador'))
      await waitFor(() => expect(crear).toHaveBeenCalledWith(expect.objectContaining({ quitarRetencionDeIsr: true })))
    })

    it('con otro cliente se vuelve a proponer', async () => {
      obtener.mockResolvedValue({ ...FACTURA, retencionDeIsrQuitada: true })
      montar(`${RUTA}/x1`)
      await screen.findByRole('form')
      expect(await casilla()).toBeChecked()

      await elegir('Cliente', 'pro', /^Prospecto/)
      await waitFor(() => expect(screen.queryByLabelText(QUITAR)).not.toBeInTheDocument())
      await elegir('Cliente', 'ace', /^Aceros/)
      expect(await casilla()).not.toBeChecked()
    })

    it('el detalle dice que se quitó', async () => {
      obtener.mockResolvedValue({ ...FACTURA, retencionDeIsrQuitada: true })
      montar(`${RUTA}/x1`, ['VerFacturas'])

      expect(await screen.findByText('Retención de ISR')).toBeInTheDocument()
      expect(screen.getByText('Le tocaba y se quitó al capturarla')).toBeInTheDocument()
    })
  })

  describe('los descuentos (RF-FAC-12)', () => {
    const DEL_TOTAL = 'Descuento sobre el total (opcional)'
    const TIPO = 'Tipo de descuento de la partida 1'
    const CON_DESCUENTOS: Factura = {
      ...FACTURA,
      descuento: { tipo: 'Importe', valor: '1500.00' },
      partidas: [{ ...FACTURA.partidas[0], descuento: { tipo: 'Porcentaje', valor: '10.5' }, descontado: '1815.00' }],
      totales: { ...TOTALES, descuento: '1815.00' },
    }

    it('se capturan en porcentaje o en pesos, por partida y sobre el total', async () => {
      calcular.mockResolvedValue({
        importes: ['1000.00'],
        totales: { ...TOTALES, descuento: '145.00' },
        tocaRetencionDeIsr: false,
      })
      await abrirNueva()
      await capturar()
      expect(opciones(TIPO)).toEqual(['%', '$'])
      escribir('Descuento', '10')
      escribir(DEL_TOTAL, '50')
      escribir('Tipo de descuento sobre el total', 'Importe')

      const descuentos = {
        partidas: [expect.objectContaining({ descuento: { tipo: 'Porcentaje', valor: '10' } })],
        descuento: { tipo: 'Importe', valor: '50' },
      }
      await waitFor(() =>
        expect(calcular).toHaveBeenLastCalledWith(null, expect.objectContaining(descuentos), expect.anything()),
      )
      await waitFor(() => expect(totales()).toMatch(/^Subtotal\$1,000\.00Descuento−\$145\.00IVA/))
      fireEvent.click(boton('Guardar borrador'))
      await waitFor(() => expect(crear).toHaveBeenCalledExactlyOnceWith(expect.objectContaining(descuentos)))
      expect(crear.mock.calls[0][0]).not.toHaveProperty('tipoDeDescuento')
    })

    it('el borrador se abre con los suyos y otro producto empieza sin descuento', async () => {
      obtener.mockResolvedValue(CON_DESCUENTOS)
      montar(`${RUTA}/x1`)
      await screen.findByRole('form')

      expect([campo('Descuento').value, campo(TIPO).value]).toEqual(['10.50', 'Porcentaje'])
      expect([campo(DEL_TOTAL).value, campo('Tipo de descuento sobre el total').value]).toEqual(['1,500.00', 'Importe'])
      await elegir('Producto o servicio', 'lap', /^Laptop/)
      expect(campo('Descuento').value).toBe('')
    })

    it('sin el permiso Cambiar precios se ven, pero no se cambian', async () => {
      obtener.mockResolvedValue(CON_DESCUENTOS)
      montar(`${RUTA}/x1`, ['Timbrar'])
      await screen.findByRole('form')

      expect(campo('Descuento')).toHaveAttribute('readonly')
      expect(campo(DEL_TOTAL)).toHaveAttribute('readonly')
      const deshabilitadas = (etiqueta: string) =>
        within(campo(etiqueta)).getAllByRole<HTMLOptionElement>('option').filter((o) => o.disabled).map((o) => o.value)
      expect(deshabilitadas(TIPO)).toEqual(['Importe'])
      expect(deshabilitadas('Tipo de descuento sobre el total')).toEqual(['Porcentaje'])
      expect(screen.getByText(/^Se usan los precios del catálogo\. Para cambiarlos o dar descuentos/)).toBeInTheDocument()
    })

    it('sus errores salen en su campo, al calcular y al guardar', async () => {
      calcular.mockRejectedValue(
        new ApiError(400, 'Revisa los datos', { errors: { descuento: ['El del total no.'] } }),
      )
      crear.mockRejectedValue(
        new ApiError(400, 'Revisa los datos', { errors: { 'partidas.0.descuento': ['El de la partida no.'] } }),
      )
      await abrirNueva()
      await capturar()

      expect(await screen.findByText('El del total no.')).toBeInTheDocument()
      expect(campo(DEL_TOTAL)).toBeInvalid()
      expect(screen.queryByText('Revisa los datos')).not.toBeInTheDocument()
      fireEvent.click(boton('Guardar borrador'))
      expect(await screen.findByText('El de la partida no.')).toBeInTheDocument()
      expect(campo('Descuento')).toBeInvalid()
    })

    it('el detalle dice cuánto se descontó en cada partida', async () => {
      const sinDescuento = { ...FACTURA.partidas[0], productoId: 'p2', descripcion: 'Mouse' }
      obtener.mockResolvedValue({ ...CON_DESCUENTOS, partidas: [...CON_DESCUENTOS.partidas, sinDescuento] })
      montar(`${RUTA}/x1`, ['VerFacturas'])

      const partidas = await screen.findByRole('table')
      expect(within(partidas).getAllByRole('columnheader').at(-1)).toHaveTextContent('Descuento')
      expect(within(partidas).getAllByRole('cell').map((c) => c.textContent)).toEqual([
        '2', '$1,500.00', '$3,000.00', '−$1,815.00', '2', '$1,500.00', '$3,000.00', '—',
      ])
      expect(totales()).toContain('Descuento−$1,815.00')
    })
  })

  it('los errores del cálculo salen en su partida', async () => {
    calcular.mockRejectedValue(
      new ApiError(400, 'Revisa los datos', {
        errors: { 'partidas.0.cantidad': ['La cantidad debe ser mayor que cero.'] },
      }),
    )
    await abrirNueva()
    await elegir('Producto o servicio', 'lap', /^Laptop/)

    expect(await screen.findByText('La cantidad debe ser mayor que cero.')).toBeInTheDocument()
    expect(campo('Cantidad')).toBeInvalid()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Totales')).not.toBeInTheDocument()

    calcular.mockResolvedValue({ importes: ['5000.00'], totales: TOTALES, tocaRetencionDeIsr: false })
    escribir('Cantidad', '5')
    expect(await screen.findByLabelText('Totales')).toBeInTheDocument()
    expect(campo('Cantidad')).toBeValid()
  })

  it('si no se puede calcular por otra cosa, lo dice', async () => {
    calcular.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    await abrirNueva()
    await elegir('Producto o servicio', 'lap', /^Laptop/)

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
  })

  it('los errores al guardar van en su campo y los demás, arriba del botón', async () => {
    crear.mockRejectedValue(
      new ApiError(400, 'Revisa los datos', {
        errors: {
          clienteId: ['Aceros está dado de baja. Elige otro cliente.'],
          'partidas.0.valorUnitario': ['El precio del catálogo es 1000.00.'],
          partidas: ['El total es demasiado grande.'],
        },
      }),
    )
    await abrirNueva()
    await capturar()
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByText('Aceros está dado de baja. Elige otro cliente.')).toBeInTheDocument()
    expect(campo('Cliente')).toBeInvalid()
    expect(campo('Precio sin IVA')).toBeInvalid()
    expect(screen.getByRole('alert')).toHaveTextContent(/^El total es demasiado grande\.$/)
    expect(boton('Guardar borrador')).toBeEnabled()
  })

  it('a crédito la forma de pago es 99, y de contado se elige otra', async () => {
    await abrirNueva()
    await waitFor(() => expect(opciones('Forma de pago')).toEqual(['Elige una opción', '01 · Clave 01', '03 · Clave 03']))

    escribir('Pago', 'PPD')
    expect(campo('Forma de pago').value).toBe('99')
    expect(opciones('Forma de pago')).toEqual(['99 · Clave 99'])

    escribir('Pago', 'PUE')
    expect(campo('Forma de pago').value).toBe('')
  })

  it('no ofrece los usos de nómina y pagos, ni al público en general', async () => {
    await abrirNueva()
    await waitFor(() => expect(opciones('Uso de CFDI')).toEqual(['Elige una opción', 'G01 · Clave G01', 'G03 · Clave G03']))
    escribir('Cliente', 'o')

    await screen.findByRole('option', { name: 'Prospecto · sin datos fiscales' })
    expect(screen.queryByRole('option', { name: /Mostrador/ })).not.toBeInTheDocument()
  })

  it('un cliente sin datos fiscales no cambia el uso; vaciar el campo quita al cliente', async () => {
    await abrirNueva()
    await capturar()
    await elegir('Cliente', 'pro', /^Prospecto/)
    expect(campo('Uso de CFDI').value).toBe('G01')

    escribir('Cliente', '')
    expect(campo('Cliente').value).toBe('')
    escribir('Producto o servicio', '')
    expect(campo('Precio sin IVA').value).toBe('')
    fireEvent.submit(screen.getByRole('form'))
    await waitFor(() =>
      expect(crear).toHaveBeenCalledWith(
        expect.objectContaining({
          clienteId: '',
          partidas: [{ productoId: '', cantidad: '1', valorUnitario: '', descuento: null }],
        }),
      ),
    )
  })

  it('al cambiar de sucursal cambia la serie, y si no tiene dice dónde agregarla', async () => {
    await abrirNueva()
    expect(screen.getByText('El folio se toma al timbrar.')).toBeInTheDocument()

    escribir('Sucursal', 's2')
    expect(campo('Serie').value).toBe('')
    expect(opciones('Serie')).toEqual(['Elige una serie'])
    expect(
      screen.getByText('Esta sucursal no tiene series de facturas. Agrégalas en Configuración › Series de folios.'),
    ).toBeInTheDocument()

    escribir('Sucursal', 's1')
    expect(campo('Serie').value).toBe('f')
  })

  it('sin CambiarPrecios el precio es de solo lectura', async () => {
    await abrirNueva(['Timbrar'])
    expect(campo('Precio sin IVA')).toHaveAttribute('readonly')
    expect(screen.getByText(/Se usan los precios del catálogo\./)).toBeInTheDocument()
  })

  it('con CambiarPrecios se escribe otro', async () => {
    await abrirNueva()
    expect(campo('Precio sin IVA')).not.toHaveAttribute('readonly')
    expect(screen.queryByText(/Se usan los precios del catálogo\./)).not.toBeInTheDocument()
  })

  it('avisa si hay más clientes o productos de los que se muestran', async () => {
    clientes.mockResolvedValue({ elementos: [cliente('c1', 'Aceros', null)], siguienteCursor: 'cur' })
    productos.mockResolvedValue({ elementos: [LAPTOP], siguienteCursor: 'cur' })
    await abrirNueva()

    escribir('Cliente', 'a')
    expect(await screen.findByText('Las 1 más parecidas. Escribe más para afinar.')).toBeInTheDocument()
    fireEvent.blur(campo('Cliente'))
    escribir('Producto o servicio', 'l')
    expect(await screen.findByText('Las 1 más parecidas. Escribe más para afinar.')).toBeInTheDocument()
  })

  it('si no se puede buscar, dice por qué', async () => {
    clientes.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    productos.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    await abrirNueva()

    escribir('Cliente', 'a')
    expect(await screen.findByText('No se pudo buscar entre los clientes: No tienes permiso.')).toBeInTheDocument()
    escribir('Producto o servicio', 'l')
    expect(await screen.findByText('No se pudo buscar en el catálogo: No tienes permiso.')).toBeInTheDocument()
  })

  it('sin las sucursales y series no se puede capturar', async () => {
    vi.mocked(obtenerOpciones).mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    montar(`${RUTA}/nueva`)

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })
})

describe('Facturación › Facturas: un borrador guardado (RF-FAC-01)', () => {
  it('se abre con lo que tiene, dice qué falta para timbrar y se edita', async () => {
    obtener.mockResolvedValue({ ...FACTURA, avisos: ['La empresa no tiene CSD.', 'Laptop está dado de baja.'] })
    montar(`${RUTA}/x1`)
    await screen.findByRole('form')

    const avisos = screen.getByRole('region', { name: 'Antes de timbrar' })
    expect(within(avisos).getAllByRole('listitem').map((l) => l.textContent)).toEqual([
      'La empresa no tiene CSD.',
      'Laptop está dado de baja.',
    ])
    expect(campo('Cliente').value).toBe('Aceros · XYZ010101AB1')
    expect([campo('Sucursal').value, campo('Serie').value, campo('Uso de CFDI').value]).toEqual(['s1', 'f', 'G03'])
    expect([campo('Pago').value, campo('Forma de pago').value]).toEqual(['PUE', '03'])
    expect(campo('Observaciones (opcional)').value).toBe('En bodega')
    expect([campo('Producto o servicio').value, campo('Cantidad').value, campo('Precio sin IVA').value]).toEqual([
      'Laptop · LAP-01',
      '2',
      '1,500.00',
    ])
    await waitFor(() =>
      expect(calcular).toHaveBeenCalledWith(
        'x1',
        {
          clienteId: 'c1',
          partidas: [{ productoId: 'p1', cantidad: '2', valorUnitario: '1,500.00', descuento: null }],
          quitarRetencionDeIsr: false,
          descuento: null,
        },
        expect.anything(),
      ),
    )

    escribir('Cantidad', '4')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByText('Borrador guardado.')).toBeInTheDocument()
    expect(editar).toHaveBeenCalledExactlyOnceWith('x1', {
      sucursalId: 's1',
      serieId: 'f',
      clienteId: 'c1',
      usoCfdi: 'G03',
      metodoPago: 'PUE',
      formaPago: '03',
      observaciones: 'En bodega',
      partidas: [{ productoId: 'p1', cantidad: '4', valorUnitario: '1,500.00', descuento: null }],
      quitarRetencionDeIsr: false,
      descuento: null,
    })
    // Los avisos son los que regresó el servidor al guardar.
    expect(screen.queryByRole('region', { name: 'Antes de timbrar' })).not.toBeInTheDocument()
  })

  it('si no se guarda, no dice que sí', async () => {
    editar.mockRejectedValue(new ApiError(404, 'La factura no existe.'))
    montar(`${RUTA}/x1`)
    await screen.findByRole('form')
    fireEvent.click(boton('Guardar borrador'))

    expect(await screen.findByRole('alert')).toHaveTextContent('La factura no existe.')
    expect(screen.queryByText('Borrador guardado.')).not.toBeInTheDocument()
  })

  it('conserva a la vista la sucursal y la serie que se desactivaron', async () => {
    obtener.mockResolvedValue({
      ...FACTURA,
      sucursal: { id: 's9', nombre: 'Sur' },
      serie: { id: 'z', nombre: 'Z' },
      observaciones: null,
      cliente: { ...FACTURA.cliente, rfc: null, nombreFiscal: null },
    })
    montar(`${RUTA}/x1`)
    await screen.findByRole('form')

    expect(opciones('Sucursal')).toEqual(['Matriz', 'Norte', 'Sur (desactivada)'])
    expect(opciones('Serie')).toEqual(['Elige una serie', 'Z (desactivada)'])
    expect([campo('Sucursal').value, campo('Serie').value]).toEqual(['s9', 'z'])
    expect(campo('Cliente').value).toBe('Aceros · sin datos fiscales')
    expect(campo('Observaciones (opcional)').value).toBe('')

    // La serie era de la otra sucursal: ya no se ofrece.
    escribir('Sucursal', 's1')
    expect(opciones('Serie')).toEqual(['Elige una serie', 'G', 'F'])
  })

  it('si no existe, lo dice', async () => {
    obtener.mockRejectedValue(new ApiError(404, 'La factura no existe.'))
    montar(`${RUTA}/x1`)
    expect(screen.getByText('Cargando la factura…')).toBeInTheDocument()

    expect(await screen.findByRole('alert')).toHaveTextContent('La factura no existe.')
    expect(screen.queryByText('Cargando la factura…')).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: '‹ Facturas' })).toHaveAttribute('href', RUTA)
  })

  it('quien solo ve facturas la consulta sin poder cambiarla', async () => {
    montar(`${RUTA}/x1`, ['VerFacturas'])

    const partidas = await screen.findByRole('table')
    expect(within(partidas).getByRole('rowheader')).toHaveTextContent('LaptopLAP-01')
    expect(within(partidas).getAllByRole('cell').map((c) => c.textContent)).toEqual(['2', '$1,500.00', '$3,000.00'])
    expect(totales()).toBe('Subtotal$1,000.00IVA 16 %$160.00Total$1,160.00')
    expect(screen.getAllByRole('term').slice(0, 9).map((t) => `${t.textContent}: ${t.nextSibling?.textContent}`)).toEqual([
      'Cliente: Aceros',
      'RFC: XYZ010101AB1',
      'Nombre fiscal: ACEROS DEL NORTE',
      'Sucursal: Matriz',
      'Serie: F',
      'Pago: De contado (PUE)',
      'Forma de pago: 03',
      'Uso de CFDI: G03',
      'Observaciones: En bodega',
    ])
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    expect(obtenerOpciones).not.toHaveBeenCalled()
  })

  it('ya emitida se consulta con su folio y su fecha, y nadie la edita (RF-FAC-02)', async () => {
    obtener.mockResolvedValue({
      ...FACTURA,
      estado: 'PorTimbrar',
      emision: { folio: 'F12', fecha: '2026-12-31T23:05:09' },
    })
    vi.mocked(obtenerOpciones).mockRejectedValue(new ApiError(500, 'Sin opciones.'))
    montar(`${RUTA}/x1`)

    expect(await screen.findByRole('table')).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(/^Factura F12 de Aceros$/)
    expect(screen.getByText(/^Por timbrar: ya tiene folio/)).toBeInTheDocument()
    expect(screen.getAllByRole('term').slice(0, 3).map((t) => t.textContent)).toEqual(['Folio', 'Fecha', 'Cliente'])
    expect(screen.getByText('F12')).toBeInTheDocument()
    expect(screen.getByText(/^31 dic 2026, 11:05/)).toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('mientras es borrador lo dice, sin folio', async () => {
    montar(`${RUTA}/x1`)
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(/^Factura$/)

    await screen.findByRole('form')
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(/^Factura de Aceros$/)
    expect(screen.getByText('Borrador: sin folio ni validez fiscal.')).toBeInTheDocument()
  })

  it('sin datos fiscales ni observaciones, el detalle solo muestra lo que hay', async () => {
    obtener.mockResolvedValue({
      ...FACTURA,
      cliente: { id: 'c2', nombre: 'Prospecto', rfc: null, nombreFiscal: null },
      observaciones: null,
      partidas: [{ ...FACTURA.partidas[0], numeroIdentificacion: null }],
    })
    montar(`${RUTA}/x1`, ['VerFacturas'])

    expect(await screen.findByRole('rowheader')).toHaveTextContent(/^Laptop$/)
    expect(screen.getByText('Sin datos fiscales')).toBeInTheDocument()
    expect(screen.queryByText('Nombre fiscal')).not.toBeInTheDocument()
    expect(screen.queryByText('Observaciones')).not.toBeInTheDocument()
  })
})
