import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type PaginaDeSeries,
  type Serie,
  type Sucursal,
  activarSerie,
  cambiarPrefijoDeSerie,
  crearSerie,
  desactivarSerie,
  elegirSeriePredeterminada,
  listarSeries,
  listarTodasLasSucursales,
} from '../api.ts'
import Series from './Series.tsx'

vi.mock('../api.ts', () => ({
  listarSeries: vi.fn(),
  listarTodasLasSucursales: vi.fn(),
  crearSerie: vi.fn(),
  cambiarPrefijoDeSerie: vi.fn(),
  elegirSeriePredeterminada: vi.fn(),
  desactivarSerie: vi.fn(),
  activarSerie: vi.fn(),
}))

const listar = vi.mocked(listarSeries)
const sucursales = vi.mocked(listarTodasLasSucursales)
const crear = vi.mocked(crearSerie)
const editar = vi.mocked(cambiarPrefijoDeSerie)
const elegir = vi.mocked(elegirSeriePredeterminada)
const desactivar = vi.mocked(desactivarSerie)
const activar = vi.mocked(activarSerie)

const MATRIZ: Sucursal = { id: 's1', clave: 'MATRIZ', nombre: 'Matriz', codigoPostal: '64000', direccion: null, activa: true }
const NORTE: Sucursal = { id: 's2', clave: 'NORTE', nombre: 'Norte', codigoPostal: '06600', direccion: null, activa: true }
const VIEJA: Sucursal = { id: 's3', clave: 'VIEJA', nombre: 'Vieja', codigoPostal: '06600', direccion: null, activa: false }

const A: Serie = {
  id: 'f1',
  sucursalId: 's1',
  tipoDocumento: 'Factura',
  prefijo: 'A',
  siguienteFolio: 1,
  activa: true,
  predeterminada: true,
}
const B: Serie = { ...A, id: 'f2', prefijo: 'B', predeterminada: false }
const [DE_A, DE_B] = ['Serie A de facturas', 'Serie B de facturas']

const pagina = (elementos: Serie[], siguienteCursor: string | null = null): PaginaDeSeries => ({
  elementos,
  siguienteCursor,
})

/** Una promesa que termina cuando la prueba lo decide. */
function pendiente<T>() {
  let terminar: (valor: T) => void = () => {}
  const promesa = new Promise<T>((r) => (terminar = r))
  return { promesa, terminar: (valor: T) => terminar(valor) }
}

const tarjeta = (nombre: string) => screen.getByRole('listitem', { name: nombre })
const botonesDe = (nombre: string) =>
  within(tarjeta(nombre))
    .getAllByRole('button')
    .map((b) => b.textContent)
const botonDe = (nombre: string, boton: string) => within(tarjeta(nombre)).getByRole('button', { name: boton })
const boton = (nombre: string) => screen.getByRole('button', { name: nombre })
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement | HTMLSelectElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })
const opciones = (etiqueta: string) =>
  within(campo(etiqueta))
    .getAllByRole('option')
    .map((o) => o.textContent)

const montar = () =>
  render(
    <ConContexto valor={contextoFalso(conSesion())}>
      <Series />
    </ConContexto>,
  )

async function renderizar(series: Serie[], deEstas: Sucursal[] = [MATRIZ]) {
  listar.mockResolvedValue(pagina(series))
  sucursales.mockResolvedValue(deEstas)
  montar()
  await screen.findByRole('heading', { name: 'Series de folios' })
}

describe('Series (RF-NUC-09)', () => {
  beforeEach(() => {
    for (const falsa of [listar, sucursales, crear, editar, elegir, desactivar, activar]) falsa.mockReset()
  })

  it('mientras carga lo dice', () => {
    listar.mockResolvedValue(pagina([]))
    sucursales.mockReturnValue(new Promise(() => {}))
    montar()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando series…')
  })

  it.each([
    ['las series', () => listar.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))],
    ['las sucursales', () => sucursales.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))],
  ])('si no se pudieron leer %s muestra el motivo', async (_, fallar) => {
    listar.mockResolvedValue(pagina([]))
    sucursales.mockResolvedValue([MATRIZ])
    fallar()
    montar()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.getByRole('heading', { name: 'Series de folios' })).toBeInTheDocument()
  })

  it('muestra cada serie con su tipo, su siguiente folio y su estado', async () => {
    await renderizar([
      A,
      { ...B, siguienteFolio: 25 },
      { ...B, id: 'f3', prefijo: 'NC', tipoDocumento: 'NotaCredito', activa: false },
      { ...B, id: 'f4', prefijo: 'P', tipoDocumento: 'Pago' },
      { ...B, id: 'f5', prefijo: 'COT', tipoDocumento: 'Cotizacion' },
    ])

    expect(tarjeta(DE_A)).toHaveTextContent('A · Factura')
    expect(tarjeta(DE_A)).toHaveTextContent('Siguiente folio: 1')
    expect(tarjeta(DE_A)).toHaveTextContent('Predeterminada')
    expect(tarjeta(DE_A)).not.toHaveTextContent('Desactivada')
    expect(tarjeta(DE_B)).toHaveTextContent('Siguiente folio: 25')
    expect(tarjeta(DE_B)).not.toHaveTextContent('Predeterminada')
    expect(tarjeta('Serie NC de notas de crédito')).toHaveTextContent('NC · Nota de crédito')
    expect(tarjeta('Serie NC de notas de crédito')).toHaveTextContent('Desactivada')
    expect(tarjeta('Serie P de pagos')).toHaveTextContent('P · Pago')
    expect(tarjeta('Serie COT de cotizaciones')).toHaveTextContent('COT · Cotización')
    expect(screen.queryByText(/Todavía no hay series/)).not.toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('solo ofrece lo que se puede hacer con cada una', async () => {
    await renderizar([A, { ...B, siguienteFolio: 2 }, { ...B, id: 'f3', prefijo: 'C', activa: false }])

    expect(botonesDe(DE_A)).toEqual(['Cambiar prefijo', 'Desactivar'])
    expect(botonesDe(DE_B)).toEqual(['Hacer predeterminada', 'Desactivar'])
    expect(botonesDe('Serie C de facturas')).toEqual(['Cambiar prefijo', 'Activar'])
  })

  it('con una sola sucursal no habla de sucursales', async () => {
    await renderizar([A])

    expect(tarjeta(DE_A)).not.toHaveTextContent('Sucursal')
    expect(screen.queryByLabelText('Ver las de')).not.toBeInTheDocument()
  })

  it('con varias dice de cuál es cada serie y deja ver las de una', async () => {
    await renderizar([A, { ...B, sucursalId: 's2' }], [MATRIZ, NORTE, VIEJA])
    expect(tarjeta(DE_A)).toHaveTextContent('Sucursal: Matriz')
    expect(tarjeta(DE_B)).toHaveTextContent('Sucursal: Norte')
    expect(opciones('Ver las de')).toEqual(['Todas las sucursales', 'Matriz', 'Norte', 'Vieja'])
    expect(listar).toHaveBeenLastCalledWith(undefined, undefined, expect.anything())

    listar.mockResolvedValue(pagina([{ ...B, sucursalId: 's2' }]))
    escribir('Ver las de', 's2')
    expect(tarjeta(DE_A)).toBeInTheDocument()

    await waitFor(() => expect(screen.queryByRole('listitem', { name: DE_A })).not.toBeInTheDocument())
    expect(listar).toHaveBeenLastCalledWith('s2', undefined, expect.anything())
    fireEvent.click(boton('Agregar serie'))
    expect(campo('Sucursal')).toHaveValue('s2')
  })

  it('carga más páginas', async () => {
    const segunda = pendiente<PaginaDeSeries>()
    sucursales.mockResolvedValue([MATRIZ])
    listar.mockResolvedValueOnce(pagina([A], 'c1')).mockReturnValueOnce(segunda.promesa)
    montar()
    const mas = await screen.findByRole('button', { name: 'Cargar más' })

    fireEvent.click(mas)
    await waitFor(() => expect(mas).toBeDisabled())
    segunda.terminar(pagina([B]))

    expect(await screen.findByRole('listitem', { name: DE_B })).toBeInTheDocument()
    expect(listar.mock.calls.map(([, cursor]) => cursor)).toEqual([undefined, 'c1'])
    expect(tarjeta(DE_A)).toBeInTheDocument()
  })

  it('agrega la primera serie y vuelve a leer la lista', async () => {
    await renderizar([], [VIEJA, MATRIZ, NORTE])
    expect(screen.getByText(/Todavía no hay series/)).toBeInTheDocument()
    crear.mockResolvedValue(A)
    fireEvent.click(boton('Agregar serie'))
    expect(screen.getByRole('dialog', { name: 'Agregar serie' })).toBeInTheDocument()
    // Solo las activas: en una desactivada no se agregan series.
    expect(opciones('Sucursal')).toEqual(['Matriz', 'Norte'])
    expect(opciones('Tipo de documento')).toEqual(['Cotización', 'Factura', 'Nota de crédito', 'Pago'])
    expect([campo('Sucursal').value, campo('Tipo de documento').value, campo('Prefijo').value]).toEqual([
      's1',
      'Factura',
      '',
    ])

    escribir('Sucursal', 's2')
    escribir('Tipo de documento', 'Pago')
    escribir('Prefijo', 'p')
    listar.mockResolvedValue(pagina([A]))
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('listitem', { name: DE_A })).toBeInTheDocument()
    expect(crear).toHaveBeenCalledWith({ sucursalId: 's2', tipoDocumento: 'Pago', prefijo: 'p' })
    expect(editar).not.toHaveBeenCalled()
    expect(screen.getByRole('status')).toHaveTextContent('Serie A de facturas quedó agregada.')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('cambia solo el prefijo', async () => {
    await renderizar([A])
    editar.mockResolvedValue({ ...A, prefijo: 'Z' })
    fireEvent.click(botonDe(DE_A, 'Cambiar prefijo'))
    expect(screen.getByRole('dialog', { name: 'Cambiar el prefijo de A' })).toBeInTheDocument()
    expect(campo('Prefijo')).toHaveValue('A')
    expect(screen.queryByLabelText('Sucursal')).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Tipo de documento')).not.toBeInTheDocument()

    escribir('Prefijo', 'z')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('El prefijo quedó en Z.')
    expect(editar).toHaveBeenCalledWith('f1', 'z')
    expect(crear).not.toHaveBeenCalled()
  })

  it('los errores del servidor van en su campo y no cierran el diálogo', async () => {
    await renderizar([])
    crear.mockRejectedValueOnce(
      new ApiError(400, 'Revisa los datos.', {
        errors: { sucursalId: ['Sucursal mala.'], tipoDocumento: ['Tipo malo.'], prefijo: ['Prefijo malo.'] },
      }),
    )
    crear.mockRejectedValueOnce(new ApiError(409, 'Ya hay otra serie A para facturas en la empresa.'))
    const otro = pendiente<Serie>()
    crear.mockReturnValueOnce(otro.promesa)
    fireEvent.click(boton('Agregar serie'))
    escribir('Prefijo', 'a')

    fireEvent.click(boton('Guardar'))
    await waitFor(() => expect(campo('Prefijo')).toHaveAccessibleDescription(/^Prefijo malo\./))
    expect(campo('Sucursal')).toHaveAccessibleDescription(/^Sucursal mala\./)
    expect(campo('Tipo de documento')).toHaveAccessibleDescription('Tipo malo.')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Ya hay otra serie A para facturas en la empresa.')

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(boton('Cancelar')).toBeDisabled()
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    otro.terminar(A)
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('al cambiar el prefijo, el error también va en su campo', async () => {
    await renderizar([A])
    editar.mockRejectedValue(new ApiError(400, 'Revisa los datos.', { errors: { prefijo: ['Prefijo malo.'] } }))
    fireEvent.click(botonDe(DE_A, 'Cambiar prefijo'))
    fireEvent.click(boton('Guardar'))

    await waitFor(() => expect(campo('Prefijo')).toHaveAccessibleDescription(/^Prefijo malo\./))
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('elige otra predeterminada', async () => {
    await renderizar([A, B])
    const cambio = pendiente<Serie>()
    elegir.mockReturnValue(cambio.promesa)
    fireEvent.click(botonDe(DE_B, 'Hacer predeterminada'))
    await waitFor(() => expect(botonDe(DE_B, 'Hacer predeterminada')).toBeDisabled())
    expect(botonDe(DE_A, 'Cambiar prefijo')).toBeDisabled()
    expect(botonDe(DE_A, 'Desactivar')).toBeDisabled()
    listar.mockResolvedValue(pagina([{ ...A, predeterminada: false }, { ...B, predeterminada: true }]))
    cambio.terminar({ ...B, predeterminada: true })

    expect(await screen.findByRole('status')).toHaveTextContent('Serie B de facturas quedó como predeterminada.')
    expect(elegir).toHaveBeenCalledWith('f2')
    await waitFor(() => expect(tarjeta(DE_A)).not.toHaveTextContent('Predeterminada'))
  })

  it('desactivar pide confirmación', async () => {
    await renderizar([{ ...A, siguienteFolio: 8 }])
    const baja = pendiente<Serie>()
    desactivar.mockReturnValue(baja.promesa)
    fireEvent.click(botonDe(DE_A, 'Desactivar'))
    const grupo = () => screen.getByRole('group', { name: 'Confirmar desactivar Serie A de facturas' })
    expect(grupo()).toHaveTextContent('si vuelves a activarla, sigue en el 8.')
    fireEvent.click(within(grupo()).getByRole('button', { name: 'Cancelar' }))
    expect(screen.queryByRole('group')).not.toBeInTheDocument()
    expect(desactivar).not.toHaveBeenCalled()

    fireEvent.click(botonDe(DE_A, 'Desactivar'))
    fireEvent.click(boton('Sí, desactivar'))
    await waitFor(() => expect(boton('Sí, desactivar')).toBeDisabled())
    expect(boton('Cancelar')).toBeDisabled()
    listar.mockResolvedValue(pagina([{ ...A, activa: false, predeterminada: false }]))
    baja.terminar({ ...A, activa: false, predeterminada: false })

    await waitFor(() => expect(tarjeta(DE_A)).toHaveTextContent('Desactivada'))
    expect(desactivar).toHaveBeenCalledWith('f1')
    expect(screen.getByRole('status')).toHaveTextContent(
      'Serie A de facturas quedó desactivada; sus folios se conservan.',
    )
    expect(screen.queryByRole('group')).not.toBeInTheDocument()
  })

  it('activar no pide confirmación', async () => {
    await renderizar([{ ...A, activa: false, predeterminada: false }])
    activar.mockResolvedValue(A)

    fireEvent.click(botonDe(DE_A, 'Activar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Serie A de facturas quedó activa.')
    expect(activar).toHaveBeenCalledWith('f1')
    expect(desactivar).not.toHaveBeenCalled()
  })

  it('si el servidor se niega muestra el motivo, y la siguiente acción lo quita', async () => {
    await renderizar([A, B])
    desactivar.mockRejectedValue(new ApiError(422, 'A es la serie predeterminada para facturas.'))
    fireEvent.click(botonDe(DE_A, 'Desactivar'))
    fireEvent.click(boton('Sí, desactivar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('A es la serie predeterminada para facturas.')

    fireEvent.click(boton('Agregar serie'))

    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
    expect(screen.queryByRole('group')).not.toBeInTheDocument()
  })

  it.each([
    ['Ver las de', () => escribir('Ver las de', 's2')],
    ['Agregar serie', () => fireEvent.click(boton('Agregar serie'))],
    ['Hacer predeterminada', () => fireEvent.click(botonDe(DE_B, 'Hacer predeterminada'))],
    ['Cambiar prefijo', () => fireEvent.click(botonDe(DE_A, 'Cambiar prefijo'))],
    ['Desactivar', () => fireEvent.click(botonDe(DE_A, 'Desactivar'))],
  ])('%s quita el aviso anterior', async (_, hacer) => {
    await renderizar([A, B, { ...B, id: 'f3', prefijo: 'C', activa: false }], [MATRIZ, NORTE])
    activar.mockResolvedValue({ ...B, id: 'f3', prefijo: 'C' })
    elegir.mockReturnValue(new Promise(() => {}))
    fireEvent.click(botonDe('Serie C de facturas', 'Activar'))
    await screen.findByText('Serie C de facturas quedó activa.')
    await waitFor(() => expect(botonDe(DE_A, 'Desactivar')).toBeEnabled())

    hacer()

    await waitFor(() => expect(screen.queryByText('Serie C de facturas quedó activa.')).not.toBeInTheDocument())
  })
})
