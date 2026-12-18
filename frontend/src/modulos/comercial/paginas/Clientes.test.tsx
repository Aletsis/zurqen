import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { type ClaveSat, buscarClaveSat, listarClavesSat } from '../../../compartido/catalogos/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type Cliente,
  type PaginaDeClientes,
  crearCliente,
  desactivarCliente,
  editarCliente,
  listarClientes,
} from '../api.ts'
import Clientes from './Clientes.tsx'

vi.mock('../api.ts', () => ({
  listarClientes: vi.fn(),
  crearCliente: vi.fn(),
  editarCliente: vi.fn(),
  desactivarCliente: vi.fn(),
}))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ buscarClaveSat: vi.fn(), listarClavesSat: vi.fn() }))

const listar = vi.mocked(listarClientes)
const crear = vi.mocked(crearCliente)
const editar = vi.mocked(editarCliente)
const desactivar = vi.mocked(desactivarCliente)

const ACEROS: Cliente = {
  id: 'c1',
  rfc: 'ABC010101AB1',
  nombreFiscal: 'ACEROS DEL NORTE',
  regimenFiscal: '601',
  codigoPostal: '64000',
  usoCfdi: 'G03',
  correo: 'pagos@aceros.mx',
  telefono: '8112345678',
}
const ANA: Cliente = {
  id: 'c2',
  rfc: 'ABCD010101AB1',
  nombreFiscal: 'ANA LÓPEZ',
  regimenFiscal: '612',
  codigoPostal: '06600',
  usoCfdi: 'D01',
  correo: null,
  telefono: null,
}
const AYUDA_DEL_NOMBRE = 'Exactamente como aparece en su constancia de situación fiscal.'

const clave = (c: string, fisica: boolean, moral: boolean): ClaveSat => ({
  clave: c,
  descripcion: `Clave ${c}`,
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: { fisica: String(fisica), moral: String(moral) },
})
const REGIMENES = [clave('601', false, true), clave('612', true, false), clave('616', true, false)]
const USOS = [clave('D01', true, false), clave('G03', true, true), clave('S01', true, true)]

const pagina = (elementos: Cliente[], siguienteCursor: string | null = null): PaginaDeClientes => ({
  elementos,
  siguienteCursor,
})

/** Una promesa que termina cuando la prueba lo decide. */
function pendiente<T>() {
  let terminar: (valor: T) => void = () => {}
  const promesa = new Promise<T>((r) => (terminar = r))
  return { promesa, terminar: (valor: T) => terminar(valor) }
}

const fila = (nombre: string) => screen.getByRole('rowheader', { name: nombre }).closest('tr')!
const boton = (nombre: string) => screen.getByRole('button', { name: nombre })
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })
const opciones = (etiqueta: string) => within(campo(etiqueta)).getAllByRole('option').map((o) => (o as HTMLOptionElement).value)
const valores = () =>
  [
    'RFC',
    'Nombre fiscal',
    'Régimen fiscal',
    'Código postal del domicilio fiscal',
    'Uso de CFDI por defecto',
    'Correo (opcional)',
    'Teléfono (opcional)',
  ].map((e) => campo(e).value)

const montar = (estado = conSesion({ permisos: ['VerClientes', 'AdministrarClientes'] })) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <Clientes />
    </ConContexto>,
  )

async function renderizar(...clientes: Cliente[]) {
  listar.mockResolvedValue(pagina(clientes))
  montar()
  if (clientes.length > 0) await screen.findByRole('table')
  else await screen.findByText('Todavía no hay clientes.')
}

/** Abre el alta con los datos obligatorios llenos, para poder enviarla. */
async function llenarAlta() {
  fireEvent.click(boton('Agregar cliente'))
  escribir('RFC', 'abc010101ab1')
  escribir('Nombre fiscal', 'ACEROS DEL NORTE')
  escribir('Código postal del domicilio fiscal', '64000')
  await waitFor(() => expect(opciones('Régimen fiscal')).toContain('601'))
  await waitFor(() => expect(opciones('Uso de CFDI por defecto')).toContain('G03'))
  escribir('Régimen fiscal', '601')
  escribir('Uso de CFDI por defecto', 'G03')
}

describe('Clientes (RF-COM-01)', () => {
  beforeEach(() => {
    for (const falsa of [listar, crear, editar, desactivar]) falsa.mockReset()
    vi.mocked(buscarClaveSat).mockReset().mockResolvedValue(null)
    vi.mocked(listarClavesSat)
      .mockReset()
      .mockImplementation(async (catalogo) => (catalogo === 'RegimenFiscal' ? REGIMENES : USOS))
  })

  it('mientras carga lo dice', () => {
    listar.mockReturnValue(new Promise(() => {}))
    montar()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando clientes…')
    expect(screen.queryByText('Todavía no hay clientes.')).not.toBeInTheDocument()
  })

  it('si no se pudieron leer muestra el motivo', async () => {
    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    montar()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('muestra los datos de cada cliente', async () => {
    await renderizar(ACEROS, ANA)

    expect(screen.getAllByRole('columnheader').map((c) => c.textContent)).toEqual([
      'Nombre fiscal',
      'RFC',
      'Régimen',
      'C.P.',
      'Uso de CFDI',
      'Correo',
      'Teléfono',
      'Acciones',
    ])
    expect(within(fila('ACEROS DEL NORTE')).getAllByRole('cell').slice(0, 6).map((c) => c.textContent)).toEqual([
      'ABC010101AB1',
      '601',
      '64000',
      'G03',
      'pagos@aceros.mx',
      '8112345678',
    ])
    expect(listar).toHaveBeenCalledWith('', undefined, expect.anything())
    expect(screen.getByRole('region', { name: 'Clientes de la empresa' })).toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('quien solo los ve no los puede cambiar', async () => {
    listar.mockResolvedValue(pagina([ACEROS]))
    montar(conSesion({ permisos: ['VerClientes'] }))
    await screen.findByRole('table')

    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(screen.queryByText('Acciones')).not.toBeInTheDocument()
  })

  it('busca al dejar de escribir y mientras tanto conserva lo anterior', async () => {
    await renderizar(ACEROS, ANA)
    const busqueda = pendiente<PaginaDeClientes>()
    listar.mockReturnValueOnce(busqueda.promesa)

    escribir('Buscar por RFC o nombre', 'ana')
    escribir('Buscar por RFC o nombre', ' ana lo ')
    await waitFor(() => expect(listar).toHaveBeenLastCalledWith('ana lo', undefined, expect.anything()))

    expect(listar).toHaveBeenCalledTimes(2)
    expect(screen.getByRole('region')).toHaveAttribute('aria-busy', 'true')
    expect(fila('ACEROS DEL NORTE')).toBeInTheDocument()
    busqueda.terminar(pagina([ANA]))
    await waitFor(() => expect(screen.queryByText('ACEROS DEL NORTE')).not.toBeInTheDocument())
    expect(fila('ANA LÓPEZ')).toBeInTheDocument()
    expect(screen.getByRole('region')).toHaveAttribute('aria-busy', 'false')
  })

  it('si nada coincide lo dice, y un error al buscar no quita el buscador', async () => {
    await renderizar(ACEROS)
    listar.mockResolvedValueOnce(pagina([]))
    escribir('Buscar por RFC o nombre', 'zzz')
    expect(await screen.findByText('Ningún cliente coincide con «zzz».')).toBeInTheDocument()

    listar.mockRejectedValue(new ApiError(400, 'La búsqueda no sirve.'))
    escribir('Buscar por RFC o nombre', 'yyy')
    expect(await screen.findByRole('alert')).toHaveTextContent('La búsqueda no sirve.')
    expect(campo('Buscar por RFC o nombre')).toHaveValue('yyy')
  })

  it('carga la página siguiente', async () => {
    const segunda = pendiente<PaginaDeClientes>()
    listar.mockResolvedValueOnce(pagina([ACEROS], 'cur1')).mockReturnValueOnce(segunda.promesa)
    montar()

    fireEvent.click(await screen.findByRole('button', { name: 'Cargar más' }))
    expect(await screen.findByRole('button', { name: 'Cargando…' })).toBeDisabled()
    segunda.terminar(pagina([ANA]))

    expect(await screen.findByRole('rowheader', { name: 'ANA LÓPEZ' })).toBeInTheDocument()
    expect(fila('ACEROS DEL NORTE')).toBeInTheDocument()
    expect(listar.mock.calls.map(([, cursor]) => cursor)).toEqual([undefined, 'cur1'])
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('agrega un cliente y vuelve a leer la lista', async () => {
    await renderizar()
    crear.mockResolvedValue(ACEROS)
    fireEvent.click(boton('Agregar cliente'))
    expect(screen.getByRole('dialog', { name: 'Agregar cliente' })).toBeInTheDocument()
    expect(valores()).toEqual(['', '', '', '', '', '', ''])
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    await llenarAlta()
    listar.mockResolvedValue(pagina([ACEROS]))
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('rowheader', { name: 'ACEROS DEL NORTE' })).toBeInTheDocument()
    expect(crear).toHaveBeenCalledWith({
      rfc: 'abc010101ab1',
      nombreFiscal: 'ACEROS DEL NORTE',
      regimenFiscal: '601',
      codigoPostal: '64000',
      usoCfdi: 'G03',
      correo: '',
      telefono: '',
    })
    expect(editar).not.toHaveBeenCalled()
    expect(screen.getByRole('status')).toHaveTextContent('ACEROS DEL NORTE quedó agregado.')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    fireEvent.click(boton('Agregar cliente'))
    expect(screen.queryByText('ACEROS DEL NORTE quedó agregado.')).not.toBeInTheDocument()
  })

  it('edita con los datos actuales a la vista', async () => {
    await renderizar(ACEROS, ANA)
    fireEvent.click(boton('Editar ANA LÓPEZ'))
    expect(valores()).toEqual(['ABCD010101AB1', 'ANA LÓPEZ', '612', '06600', 'D01', '', ''])
    fireEvent.click(boton('Cancelar'))

    fireEvent.click(boton('Editar ACEROS DEL NORTE'))
    expect(screen.getByRole('dialog', { name: 'Editar ACEROS DEL NORTE' })).toBeInTheDocument()
    expect(valores()).toEqual([
      'ABC010101AB1',
      'ACEROS DEL NORTE',
      '601',
      '64000',
      'G03',
      'pagos@aceros.mx',
      '8112345678',
    ])
    editar.mockResolvedValue({ ...ACEROS, nombreFiscal: 'ACEROS DEL SUR' })
    escribir('Nombre fiscal', 'ACEROS DEL SUR')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Datos de ACEROS DEL SUR guardados.')
    const { id: _, ...datos } = ACEROS
    expect(editar).toHaveBeenCalledWith('c1', { ...datos, nombreFiscal: 'ACEROS DEL SUR' })
    expect(crear).not.toHaveBeenCalled()
  })

  it('solo ofrece los regímenes y usos del tipo de persona del RFC', async () => {
    await renderizar()
    fireEvent.click(boton('Agregar cliente'))
    await waitFor(() => expect(opciones('Régimen fiscal')).toEqual(['', '601', '612', '616']))
    await waitFor(() => expect(opciones('Uso de CFDI por defecto')).toEqual(['', 'D01', 'G03', 'S01']))
    expect(campo('RFC')).not.toHaveAccessibleDescription()

    escribir('RFC', 'ABC010101AB1')
    expect(campo('RFC')).toHaveAccessibleDescription('Persona moral')
    expect(opciones('Régimen fiscal')).toEqual(['', '601'])
    expect(opciones('Uso de CFDI por defecto')).toEqual(['', 'G03', 'S01'])
    expect(valores().slice(1, 5)).toEqual(['', '', '', ''])

    escribir('RFC', 'ABCD010101AB1')
    expect(campo('RFC')).toHaveAccessibleDescription('Persona física')
    expect(opciones('Régimen fiscal')).toEqual(['', '612', '616'])
  })

  it('con el RFC del público en general llena lo que fija el SAT, sin pisar el nombre', async () => {
    await renderizar()
    fireEvent.click(boton('Agregar cliente'))

    escribir('RFC', ' xaxx010101000')

    expect(campo('RFC')).toHaveAccessibleDescription('Público en general')
    await waitFor(() => expect(valores().slice(1, 5)).toEqual(['PUBLICO EN GENERAL', '616', '', 'S01']))

    escribir('Nombre fiscal', 'MOSTRADOR')
    escribir('RFC', 'XAXX01010100')
    escribir('RFC', 'XAXX010101000')
    expect(campo('Nombre fiscal')).toHaveValue('MOSTRADOR')
  })

  it('avisa si el nombre lleva el tipo de sociedad y de qué estado es el código postal', async () => {
    vi.mocked(buscarClaveSat).mockResolvedValue({ ...clave('64000', true, true), descripcion: 'Nuevo León' })
    await renderizar()
    fireEvent.click(boton('Agregar cliente'))
    expect(campo('Nombre fiscal')).toHaveAccessibleDescription(AYUDA_DEL_NOMBRE)
    expect(campo('Teléfono (opcional)')).toHaveAccessibleDescription('10 dígitos.')

    escribir('Nombre fiscal', 'ACEROS SA DE CV')
    escribir('Código postal del domicilio fiscal', ' 64000 ')

    expect(campo('Nombre fiscal')).toHaveAccessibleDescription(
      'Revisa su constancia: en el CFDI 4.0 el nombre va sin el tipo de sociedad, como "S.A. de C.V."',
    )
    await waitFor(() =>
      expect(campo('Código postal del domicilio fiscal')).toHaveAccessibleDescription('Nuevo León'),
    )
    expect(buscarClaveSat).toHaveBeenCalledWith('CodigoPostal', '64000', expect.anything())
  })

  it('los errores del servidor van en su campo y no cierran el diálogo', async () => {
    await renderizar()
    const errors = {
      rfc: ['RFC malo.'],
      nombreFiscal: ['Nombre malo.'],
      regimenFiscal: ['Régimen malo.'],
      codigoPostal: ['CP malo.'],
      usoCfdi: ['Uso malo.'],
      correo: ['Correo malo.'],
      telefono: ['Teléfono malo.'],
    }
    crear.mockRejectedValueOnce(new ApiError(400, 'Revisa los datos.', { errors }))
    crear.mockRejectedValueOnce(new ApiError(409, 'Ya hay un cliente con el RFC ABC010101AB1.'))
    const otro = pendiente<Cliente>()
    crear.mockReturnValueOnce(otro.promesa)
    await llenarAlta()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByText('RFC malo.')).toBeInTheDocument()
    const etiquetas = [
      'RFC',
      'Nombre fiscal',
      'Régimen fiscal',
      'Código postal del domicilio fiscal',
      'Uso de CFDI por defecto',
      'Correo (opcional)',
      'Teléfono (opcional)',
    ]
    Object.values(errors).forEach(([mensaje], i) => {
      expect(campo(etiquetas[i])).toHaveAccessibleDescription(new RegExp(mensaje))
      expect(campo(etiquetas[i])).toBeInvalid()
    })
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Ya hay un cliente con el RFC ABC010101AB1.')

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(boton('Cancelar')).toBeDisabled()
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    otro.terminar(ACEROS)
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('dar de baja pide confirmación', async () => {
    await renderizar(ACEROS, ANA)
    const baja = pendiente<void>()
    desactivar.mockRejectedValueOnce(new ApiError(404, 'El cliente no existe.')).mockReturnValueOnce(baja.promesa)
    fireEvent.click(boton('Dar de baja a ANA LÓPEZ'))
    const dialogo = screen.getByRole('dialog', { name: 'Dar de baja a ANA LÓPEZ' })
    expect(dialogo).toHaveTextContent('puedes volver a darlo de alta con el mismo RFC.')
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(desactivar).not.toHaveBeenCalled()

    fireEvent.click(boton('Dar de baja a ANA LÓPEZ'))
    fireEvent.click(boton('Sí, dar de baja'))
    expect(await screen.findByRole('alert')).toHaveTextContent('El cliente no existe.')

    listar.mockResolvedValue(pagina([ACEROS]))
    fireEvent.click(boton('Sí, dar de baja'))
    await waitFor(() => expect(boton('Sí, dar de baja')).toBeDisabled())
    expect(boton('Cancelar')).toBeDisabled()
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    baja.terminar()

    expect(await screen.findByRole('status')).toHaveTextContent('ANA LÓPEZ quedó dado de baja.')
    expect(desactivar).toHaveBeenCalledWith('c2')
    await waitFor(() => expect(screen.queryByRole('rowheader', { name: 'ANA LÓPEZ' })).not.toBeInTheDocument())
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
