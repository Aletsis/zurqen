import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { type ClaveSat, buscarClaveSat, listarClavesSat, sugerirClavesSat } from '../../../compartido/catalogos/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type PaginaDeProductos,
  type Producto,
  cambiarPrecio,
  crearProducto,
  desactivarProducto,
  editarProducto,
  listarProductos,
} from '../api.ts'
import Productos from './Productos.tsx'

vi.mock('../api.ts', () => ({
  listarProductos: vi.fn(),
  crearProducto: vi.fn(),
  editarProducto: vi.fn(),
  cambiarPrecio: vi.fn(),
  desactivarProducto: vi.fn(),
}))
vi.mock('../../../compartido/catalogos/api.ts', () => ({
  buscarClaveSat: vi.fn(),
  listarClavesSat: vi.fn(),
  sugerirClavesSat: vi.fn(),
}))

const listar = vi.mocked(listarProductos)
const crear = vi.mocked(crearProducto)
const editar = vi.mocked(editarProducto)
const precio = vi.mocked(cambiarPrecio)
const desactivar = vi.mocked(desactivarProducto)

const LAPTOP: Producto = {
  id: 'p1',
  descripcion: 'Laptop',
  numeroIdentificacion: 'LAP-01',
  claveProdServ: '43211503',
  claveUnidad: 'H87',
  precioUnitario: '15999.90',
  objetoImp: '02',
  iva: 'Tasa16',
  retencionDeIva: 'Ninguna',
}
const DONATIVO: Producto = {
  id: 'p2',
  descripcion: 'Donativo',
  numeroIdentificacion: null,
  claveProdServ: '84101600',
  claveUnidad: 'C62',
  precioUnitario: '0.123456',
  objetoImp: '01',
  iva: null,
  retencionDeIva: 'Ninguna',
}

const NOMBRES: Record<string, string> = { '43211503': 'Computadores notebook', H87: 'Pieza' }
const clave = (c: string): ClaveSat => ({
  clave: c,
  descripcion: NOMBRES[c] ?? `Clave ${c}`,
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: {},
})
const pagina = (elementos: Producto[], siguienteCursor: string | null = null): PaginaDeProductos => ({
  elementos,
  siguienteCursor,
})

/** Una promesa que termina cuando la prueba lo decide. */
function pendiente<T>() {
  let terminar: (valor: T) => void = () => {}
  const promesa = new Promise<T>((r) => (terminar = r))
  return { promesa, terminar: (valor: T) => terminar(valor) }
}

/** La descripción puede llevar debajo su número de identificación. */
const renglon = (nombre: string) => ({ name: new RegExp(`^${nombre}( |LAP-01|$)`) })
const fila = (nombre: string) => screen.getByRole('rowheader', renglon(nombre)).closest('tr')!
const celdas = (nombre: string) => within(fila(nombre)).getAllByRole('cell').map((c) => c.textContent)
const boton = (nombre: string) => screen.getByRole('button', { name: nombre })
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })
const opciones = (etiqueta: string) => within(campo(etiqueta)).getAllByRole('option').map((o) => o.textContent)

const AGREGAR = 'Agregar producto o servicio'
const BUSCAR = 'Buscar por descripción, número o clave'
const CAMPOS = [
  'Descripción',
  'Número de identificación (opcional)',
  'Clave del SAT',
  'Unidad',
  'Precio unitario',
  'Objeto de impuesto',
  'IVA',
]
const valores = () => CAMPOS.map((e) => campo(e).value)

const montar = (estado = conSesion({ permisos: ['VerProductos', 'AdministrarProductos', 'CambiarPrecios'] })) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <Productos />
    </ConContexto>,
  )

async function renderizar(...productos: Producto[]) {
  listar.mockResolvedValue(pagina(productos))
  montar()
  if (productos.length > 0) await screen.findByRole('table')
  else await screen.findByText('Todavía no hay productos ni servicios.')
}

/** Busca una clave y elige la primera sugerencia. */
async function elegir(etiqueta: string, texto: string) {
  escribir(etiqueta, texto)
  fireEvent.click(await screen.findByRole('option', { name: new RegExp(`^${texto} ·`) }))
}

async function llenarAlta() {
  fireEvent.click(boton(AGREGAR))
  escribir('Descripción', 'Laptop')
  await elegir('Clave del SAT', '43211503')
  await elegir('Unidad', 'H87')
  escribir('Precio unitario', '15,999.90')
}

describe('Productos y servicios (RF-COM-03)', () => {
  beforeEach(() => {
    for (const falsa of [listar, crear, editar, precio, desactivar]) falsa.mockReset()
    vi.mocked(buscarClaveSat).mockReset().mockImplementation(async (_, c) => clave(c))
    vi.mocked(sugerirClavesSat).mockReset().mockImplementation(async (_, c) => [clave(c)])
    vi.mocked(listarClavesSat)
      .mockReset()
      .mockResolvedValue(['01', '02', '03', '04', '05', '06', '07', '08'].map(clave))
  })

  it('mientras carga lo dice', () => {
    listar.mockReturnValue(new Promise(() => {}))
    montar()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando productos y servicios…')
    expect(screen.queryByText('Todavía no hay productos ni servicios.')).not.toBeInTheDocument()
  })

  it('si no se pudieron leer muestra el motivo', async () => {
    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    montar()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('muestra cada producto con su precio en formato es-MX', async () => {
    await renderizar(LAPTOP, DONATIVO)

    expect(screen.getAllByRole('columnheader').map((c) => c.textContent)).toEqual([
      'Descripción',
      'Precio sin IVA',
      'IVA',
      'Clave del SAT',
      'Acciones',
    ])
    expect(within(fila('Laptop')).getByText('LAP-01')).toHaveClass('ayuda')
    expect(within(fila('Donativo')).getByRole('rowheader')).toHaveTextContent(/^Donativo$/)
    expect(celdas('Laptop').slice(0, 3)).toEqual(['$15,999.90', '16 %', '43211503Unidad H87'])
    expect(celdas('Donativo').slice(0, 3)).toEqual(['$0.123456', 'No lleva', '84101600Unidad C62'])
    expect(listar).toHaveBeenCalledWith('', undefined, expect.anything())
    expect(screen.getByRole('region', { name: 'Productos y servicios de la empresa' })).toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('quien solo los ve no puede cambiar nada', async () => {
    listar.mockResolvedValue(pagina([LAPTOP]))
    montar(conSesion({ permisos: ['VerProductos'] }))
    await screen.findByRole('table')

    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: 'Acciones' })).not.toBeInTheDocument()
  })

  it('busca al dejar de escribir, conserva lo anterior y dice si nada coincide', async () => {
    await renderizar(LAPTOP)
    const busqueda = pendiente<PaginaDeProductos>()
    listar.mockReturnValueOnce(busqueda.promesa)

    escribir(BUSCAR, ' tabl ')
    await waitFor(() => expect(listar).toHaveBeenLastCalledWith('tabl', undefined, expect.anything()))

    expect(screen.getByRole('region')).toHaveAttribute('aria-busy', 'true')
    expect(fila('Laptop')).toBeInTheDocument()
    busqueda.terminar(pagina([]))
    expect(await screen.findByText('Nada coincide con «tabl».')).toBeInTheDocument()
  })

  it('carga la página siguiente', async () => {
    const segunda = pendiente<PaginaDeProductos>()
    listar.mockResolvedValueOnce(pagina([LAPTOP], 'cur1')).mockReturnValueOnce(segunda.promesa)
    montar()

    fireEvent.click(await screen.findByRole('button', { name: 'Cargar más' }))
    expect(await screen.findByRole('button', { name: 'Cargando…' })).toBeDisabled()
    segunda.terminar(pagina([DONATIVO]))

    expect(await screen.findByRole('rowheader', { name: 'Donativo' })).toBeInTheDocument()
    expect(fila('Laptop')).toBeInTheDocument()
    expect(listar.mock.calls.map(([, cursor]) => cursor)).toEqual([undefined, 'cur1'])
  })

  it('agrega un producto buscando su clave y su unidad, y vuelve a leer la lista', async () => {
    await renderizar()
    crear.mockResolvedValue(LAPTOP)
    fireEvent.click(boton(AGREGAR))
    expect(screen.getByRole('dialog', { name: AGREGAR })).toBeInTheDocument()
    await waitFor(() => expect(valores()).toEqual(['', '', '', '', '', '02', 'Tasa16']))
    expect(['Descripción', 'Clave del SAT', 'Unidad', 'Precio unitario'].map((e) => campo(e).required)).toEqual(
      Array(4).fill(true),
    )
    expect(campo('Número de identificación (opcional)')).not.toBeRequired()
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    await llenarAlta()
    expect(vi.mocked(sugerirClavesSat).mock.calls.map(([catalogo, texto]) => [catalogo, texto])).toEqual([
      ['ClaveProdServ', '43211503'],
      ['ClaveUnidad', 'H87'],
    ])
    expect(campo('Clave del SAT')).toHaveValue('43211503 · Computadores notebook')
    listar.mockResolvedValue(pagina([LAPTOP]))
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('rowheader', renglon('Laptop'))).toBeInTheDocument()
    expect(crear).toHaveBeenCalledWith({
      descripcion: 'Laptop',
      numeroIdentificacion: '',
      claveProdServ: '43211503',
      claveUnidad: 'H87',
      precioUnitario: '15,999.90',
      objetoImp: '02',
      iva: 'Tasa16',
      retencionDeIva: 'Ninguna',
    })
    expect(editar).not.toHaveBeenCalled()
    expect(screen.getByRole('status')).toHaveTextContent('Laptop quedó en el catálogo.')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    fireEvent.click(boton(AGREGAR))
    expect(screen.queryByText('Laptop quedó en el catálogo.')).not.toBeInTheDocument()
  })

  it('solo ofrece los objetos de impuesto admitidos, y el IVA solo con 02', async () => {
    await renderizar()
    crear.mockResolvedValue(DONATIVO)
    await llenarAlta()
    await waitFor(() =>
      expect(opciones('Objeto de impuesto')).toEqual(['01 · Clave 01', '02 · Clave 02', '03 · Clave 03', '04 · Clave 04']),
    )
    expect(opciones('IVA')).toEqual(['16 %', '8 % (región fronteriza)', '0 %', 'Exento'])

    escribir('Objeto de impuesto', '01')
    expect(screen.queryByLabelText('IVA')).not.toBeInTheDocument()
    fireEvent.click(boton('Guardar'))

    await waitFor(() => expect(crear).toHaveBeenCalledWith(expect.objectContaining({ objetoImp: '01', iva: null })))
  })

  it('la retención de IVA se elige solo si lleva IVA de 16 % o de 8 % (RF-FIS-03)', async () => {
    await renderizar({ ...LAPTOP, retencionDeIva: 'Autotransporte' })
    editar.mockResolvedValue(LAPTOP)
    fireEvent.click(boton('Editar Laptop'))
    expect(campo('Retención de IVA').value).toBe('Autotransporte')
    expect(opciones('Retención de IVA')).toEqual([
      'Ninguna',
      'Dos terceras partes (servicio personal, comisión o renta)',
      '4 % (autotransporte de bienes)',
    ])

    escribir('IVA', 'Tasa8')
    escribir('Retención de IVA', 'DosTercerasPartes')
    fireEvent.click(boton('Guardar'))
    await waitFor(() =>
      expect(editar).toHaveBeenCalledWith(
        'p1',
        expect.objectContaining({ iva: 'Tasa8', retencionDeIva: 'DosTercerasPartes' }),
      ),
    )
  })

  it.each([
    ['IVA', 'Tasa0', { iva: 'Tasa0' }],
    ['IVA', 'Exento', { iva: 'Exento' }],
    ['Objeto de impuesto', '01', { iva: null }],
  ])('con %s %s se guarda sin la retención que tenía', async (etiqueta, valor, esperado) => {
    await renderizar({ ...LAPTOP, retencionDeIva: 'Autotransporte' })
    editar.mockResolvedValue(LAPTOP)
    fireEvent.click(boton('Editar Laptop'))
    await waitFor(() => expect(opciones('Objeto de impuesto')).toContain('01 · Clave 01'))

    escribir(etiqueta, valor)
    expect(screen.queryByLabelText('Retención de IVA')).not.toBeInTheDocument()
    fireEvent.click(boton('Guardar'))
    await waitFor(() =>
      expect(editar).toHaveBeenCalledWith('p1', expect.objectContaining({ ...esperado, retencionDeIva: 'Ninguna' })),
    )
  })

  it('un error de la retención va en su campo', async () => {
    await renderizar(LAPTOP)
    editar.mockRejectedValue(new ApiError(400, 'Revisa.', { errors: { retencionDeIva: ['No va aquí.'] } }))
    fireEvent.click(boton('Editar Laptop'))
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByText('No va aquí.')).toBeInTheDocument()
    expect(campo('Retención de IVA')).toBeInvalid()
  })

  it('edita con los datos actuales a la vista', async () => {
    await renderizar(LAPTOP, DONATIVO)
    fireEvent.click(boton('Editar Laptop'))
    expect(screen.getByRole('dialog', { name: 'Editar Laptop' })).toBeInTheDocument()
    // El precio no se cambia aquí.
    expect(screen.queryByLabelText('Precio unitario')).not.toBeInTheDocument()
    await waitFor(() =>
      expect(CAMPOS.filter((e) => e !== 'Precio unitario').map((e) => campo(e).value)).toEqual([
        'Laptop',
        'LAP-01',
        '43211503 · Computadores notebook',
        'H87 · Pieza',
        '02',
        'Tasa16',
      ]),
    )
    editar.mockResolvedValue({ ...LAPTOP, descripcion: 'Laptop 14' })
    escribir('Descripción', 'Laptop 14')
    escribir('IVA', 'Tasa8')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByText('Datos de Laptop 14 guardados.')).toHaveClass('aviso')
    expect(editar).toHaveBeenCalledWith('p1', {
      descripcion: 'Laptop 14',
      numeroIdentificacion: 'LAP-01',
      claveProdServ: '43211503',
      claveUnidad: 'H87',
      objetoImp: '02',
      iva: 'Tasa8',
      retencionDeIva: 'Ninguna',
    })
    expect(crear).not.toHaveBeenCalled()
  })

  it('cambia solo el precio, con el actual a la vista', async () => {
    await renderizar(LAPTOP, DONATIVO)
    const titulo = 'Cambiar el precio de Laptop'
    fireEvent.click(boton(titulo))
    expect(screen.getByRole('dialog', { name: titulo })).toBeInTheDocument()
    expect(campo('Precio unitario')).toHaveValue('15,999.90')
    expect(campo('Precio unitario')).toBeRequired()
    expect(screen.queryByLabelText('Descripción')).not.toBeInTheDocument()
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    precio.mockRejectedValueOnce(new ApiError(400, 'Revisa.', { errors: { precioUnitario: ['Precio malo.'] } }))
    precio.mockRejectedValueOnce(new ApiError(500, 'Algo falló.'))
    const guardado = pendiente<Producto>()
    precio.mockReturnValueOnce(guardado.promesa)
    fireEvent.click(boton(titulo))
    escribir('Precio unitario', '0')
    fireEvent.click(boton('Guardar'))
    expect(await screen.findByText('Precio malo.')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    escribir('Precio unitario', '14,500')
    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Algo falló.')
    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(boton('Cancelar')).toBeDisabled()
    expect(campo('Precio unitario')).toHaveAttribute('readonly')
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    guardado.terminar({ ...LAPTOP, precioUnitario: '14500.00' })

    expect(await screen.findByRole('status')).toHaveTextContent('Precio de Laptop guardado: $14,500.00.')
    expect(precio).toHaveBeenLastCalledWith('p1', '14,500')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(editar).not.toHaveBeenCalled()
  })

  it.each([
    ['CambiarPrecios', ['Cambiar el precio de Laptop']],
    ['AdministrarProductos', ['Editar Laptop', 'Dar de baja Laptop']],
  ] as const)('quien solo tiene %s ve solo lo que puede hacer, sin agregar', async (permiso, botones) => {
    listar.mockResolvedValue(pagina([LAPTOP]))
    montar(conSesion({ permisos: [permiso] }))
    await screen.findByRole('table')

    expect(screen.getAllByRole('button').map((b) => b.getAttribute('aria-label') ?? b.textContent)).toEqual(botones)
  })

  it('uno sin IVA se edita sin él y, si pasa a llevarlo, propone el 16 %', async () => {
    await renderizar(DONATIVO)
    fireEvent.click(boton('Editar Donativo'))
    expect(campo('Número de identificación (opcional)')).toHaveValue('')
    expect(screen.queryByLabelText('IVA')).not.toBeInTheDocument()
    await waitFor(() => expect(opciones('Objeto de impuesto')).toHaveLength(4))

    escribir('Objeto de impuesto', '02')

    expect(campo('IVA')).toHaveValue('Tasa16')
  })

  it('los errores del servidor van en su campo y no cierran el diálogo', async () => {
    await renderizar()
    const errors = {
      descripcion: ['Descripción mala.'],
      numeroIdentificacion: ['Número malo.'],
      claveProdServ: ['Clave mala.'],
      claveUnidad: ['Unidad mala.'],
      precioUnitario: ['Precio malo.'],
      objetoImp: ['Objeto malo.'],
      iva: ['IVA malo.'],
    }
    crear.mockRejectedValueOnce(new ApiError(400, 'Revisa los datos.', { errors }))
    crear.mockRejectedValueOnce(new ApiError(500, 'Algo falló.'))
    const otro = pendiente<Producto>()
    crear.mockReturnValueOnce(otro.promesa)
    await llenarAlta()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByText('Precio malo.')).toBeInTheDocument()
    Object.values(errors).forEach(([mensaje], i) => {
      expect(campo(CAMPOS[i])).toHaveAccessibleDescription(new RegExp(mensaje))
      expect(campo(CAMPOS[i])).toBeInvalid()
    })
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Algo falló.')

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(boton('Cancelar')).toBeDisabled()
    expect(campo('Clave del SAT')).toHaveAttribute('readonly')
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    otro.terminar(LAPTOP)
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('dar de baja pide confirmación', async () => {
    await renderizar(LAPTOP, DONATIVO)
    const baja = pendiente<void>()
    desactivar
      .mockRejectedValueOnce(new ApiError(404, 'El producto o servicio no existe.'))
      .mockReturnValueOnce(baja.promesa)
    fireEvent.click(boton('Dar de baja Donativo'))
    expect(screen.getByRole('dialog', { name: 'Dar de baja Donativo' })).toHaveTextContent(
      'Los documentos en que ya lo usaste no cambian',
    )
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(desactivar).not.toHaveBeenCalled()

    fireEvent.click(boton('Dar de baja Donativo'))
    fireEvent.click(boton('Sí, dar de baja'))
    expect(await screen.findByRole('alert')).toHaveTextContent('El producto o servicio no existe.')

    listar.mockResolvedValue(pagina([LAPTOP]))
    fireEvent.click(boton('Sí, dar de baja'))
    await waitFor(() => expect(boton('Sí, dar de baja')).toBeDisabled())
    expect(boton('Cancelar')).toBeDisabled()
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    baja.terminar()

    expect(await screen.findByRole('status')).toHaveTextContent('Donativo quedó dado de baja.')
    expect(desactivar).toHaveBeenCalledWith('p2')
    await waitFor(() => expect(screen.queryByRole('rowheader', { name: 'Donativo' })).not.toBeInTheDocument())
  })
})
