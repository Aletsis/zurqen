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
  listarDireccionesDeCliente,
} from '../api.ts'
import Clientes from './Clientes.tsx'

vi.mock('../api.ts', () => ({
  listarClientes: vi.fn(),
  crearCliente: vi.fn(),
  editarCliente: vi.fn(),
  desactivarCliente: vi.fn(),
  listarDireccionesDeCliente: vi.fn(),
}))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ buscarClaveSat: vi.fn(), listarClavesSat: vi.fn() }))

const listar = vi.mocked(listarClientes)
const crear = vi.mocked(crearCliente)
const editar = vi.mocked(editarCliente)
const desactivar = vi.mocked(desactivarCliente)

const ACEROS: Cliente = {
  id: 'c1',
  nombre: 'Aceros Norte',
  datosFiscales: {
    rfc: 'ABC010101AB1',
    nombreFiscal: 'ACEROS DEL NORTE',
    regimenFiscal: '601',
    codigoPostal: '64000',
    usoCfdi: 'G03',
    domicilio: {
      calle: 'Av. Juárez',
      numeroExterior: '12',
      numeroInterior: null,
      colonia: 'Centro',
      codigoPostal: '64000',
      municipio: 'Monterrey',
      estado: 'Nuevo León',
    },
  },
  correo: 'pagos@aceros.mx',
  telefono: '8112345678',
}
const ANA: Cliente = { id: 'c2', nombre: 'Ana López', datosFiscales: null, correo: null, telefono: null }
const SIN_FISCALES = ['', '', '', '']
const SIN_DOMICILIO = ['', '', '', '', '', '']
const CON_DATOS = 'Tiene datos fiscales'
/** El encabezado de su fila: el nombre y, debajo, el fiscal. */
const NOMBRE_DE_ACEROS = 'Aceros Norte ACEROS DEL NORTE'
const AYUDA_DEL_NOMBRE = 'Exactamente como aparece en su constancia de situación fiscal.'

const clave = (c: string, fisica: boolean, moral: boolean): ClaveSat => ({
  clave: c,
  descripcion: `Clave ${c}`,
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: { fisica: String(fisica), moral: String(moral) },
})
const REGIMENES = [clave('601', false, true), clave('612', true, false), clave('616', true, false)]
const USOS = [
  clave('CN01', true, false),
  clave('CP01', true, true),
  clave('D01', true, false),
  clave('G03', true, true),
  clave('S01', true, true),
]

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
const CONTACTO = ['Nombre', 'Correo (opcional)', 'Teléfono (opcional)']
const FISCALES = ['RFC', 'Nombre fiscal', 'Régimen fiscal', 'Uso de CFDI por defecto']
const DOMICILIO = ['Calle', 'Número exterior', 'Número interior (opcional)', 'Colonia', 'Código postal', 'Municipio o alcaldía']
const DOMICILIO_DE_ACEROS = ['Av. Juárez', '12', '', 'Centro', '64000', 'Monterrey']
/** Lo que se manda del domicilio de Aceros. */
const DOMICILIO_CAPTURADO = {
  calle: 'Av. Juárez',
  numeroExterior: '12',
  numeroInterior: '',
  colonia: 'Centro',
  codigoPostal: '64000',
  municipio: 'Monterrey',
}
const valores = (etiquetas: string[]) => etiquetas.map((e) => campo(e).value)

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

/** Abre el alta con los datos fiscales a la vista. */
function abrirAltaFiscal() {
  fireEvent.click(boton('Agregar cliente'))
  fireEvent.click(campo(CON_DATOS))
}

/** Abre el alta con todo lo necesario para facturar, para poder enviarla. */
async function llenarAlta() {
  fireEvent.click(boton('Agregar cliente'))
  escribir('Nombre', 'Aceros Norte')
  fireEvent.click(campo(CON_DATOS))
  escribir('RFC', 'abc010101ab1')
  escribir('Nombre fiscal', 'ACEROS DEL NORTE')
  DOMICILIO.forEach((etiqueta, i) => escribir(etiqueta, DOMICILIO_DE_ACEROS[i]))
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
      'Nombre',
      'RFC',
      'Régimen',
      'C.P.',
      'Uso de CFDI',
      'Correo',
      'Teléfono',
      'Acciones',
    ])
    expect(within(fila(NOMBRE_DE_ACEROS)).getAllByRole('cell').slice(0, 6).map((c) => c.textContent)).toEqual([
      'ABC010101AB1',
      '601',
      '64000',
      'G03',
      'pagos@aceros.mx',
      '8112345678',
    ])
    expect(within(fila(NOMBRE_DE_ACEROS)).getByText('ACEROS DEL NORTE')).toHaveClass('ayuda')
    expect(within(fila(NOMBRE_DE_ACEROS)).queryByText('Falta el domicilio fiscal')).not.toBeInTheDocument()
    expect(within(fila('Ana López')).getAllByRole('cell').slice(0, 6).map((c) => c.textContent)).toEqual([
      'Faltan datos fiscales',
      '',
      '',
      '',
      '',
      '',
    ])
    expect(listar).toHaveBeenCalledWith('', undefined, expect.anything())
    expect(screen.getByRole('region', { name: 'Clientes de la empresa' })).toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('marca a quien le falta el domicilio fiscal, salvo al público en general', async () => {
    const antiguo = { ...ACEROS, datosFiscales: { ...ACEROS.datosFiscales!, domicilio: null } }
    const mostrador: Cliente = {
      ...ANA,
      id: 'c3',
      nombre: 'Mostrador',
      datosFiscales: { ...antiguo.datosFiscales, rfc: 'XAXX010101000', nombreFiscal: 'PUBLICO EN GENERAL' },
    }
    await renderizar(antiguo, mostrador)

    const rfc = within(fila(NOMBRE_DE_ACEROS)).getAllByRole('cell')[0]
    expect(rfc).toHaveTextContent('ABC010101AB1 Falta el domicilio fiscal')
    expect(within(rfc).getByText('Falta el domicilio fiscal')).toHaveClass('etiqueta', 'suelta')
    expect(within(fila('Mostrador PUBLICO EN GENERAL')).getAllByRole('cell')[0]).toHaveTextContent(/^XAXX010101000$/)
  })

  it('quien solo los ve puede consultar sus direcciones, pero no cambiar nada', async () => {
    listar.mockResolvedValue(pagina([ACEROS]))
    montar(conSesion({ permisos: ['VerClientes'] }))
    await screen.findByRole('table')

    expect(screen.getAllByRole('button').map((b) => b.getAttribute('aria-label') ?? b.textContent)).toEqual([
      'Direcciones de Aceros Norte',
    ])
    expect(boton('Direcciones de Aceros Norte')).toHaveTextContent(/^Direcciones$/)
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
    expect(fila(NOMBRE_DE_ACEROS)).toBeInTheDocument()
    busqueda.terminar(pagina([ANA]))
    await waitFor(() => expect(screen.queryByText('Aceros Norte')).not.toBeInTheDocument())
    expect(fila('Ana López')).toBeInTheDocument()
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

    expect(await screen.findByRole('rowheader', { name: 'Ana López' })).toBeInTheDocument()
    expect(fila(NOMBRE_DE_ACEROS)).toBeInTheDocument()
    expect(listar.mock.calls.map(([, cursor]) => cursor)).toEqual([undefined, 'cur1'])
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('agrega un cliente y vuelve a leer la lista', async () => {
    await renderizar()
    crear.mockResolvedValue(ACEROS)
    fireEvent.click(boton('Agregar cliente'))
    expect(screen.getByRole('dialog', { name: 'Agregar cliente' })).toBeInTheDocument()
    expect(valores(CONTACTO)).toEqual(['', '', ''])
    expect(campo(CON_DATOS)).not.toBeChecked()
    expect(screen.queryByLabelText('RFC')).not.toBeInTheDocument()
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    await llenarAlta()
    listar.mockResolvedValue(pagina([ACEROS]))
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('rowheader', { name: NOMBRE_DE_ACEROS })).toBeInTheDocument()
    expect(crear).toHaveBeenCalledWith({
      nombre: 'Aceros Norte',
      datosFiscales: {
        rfc: 'abc010101ab1',
        nombreFiscal: 'ACEROS DEL NORTE',
        regimenFiscal: '601',
        usoCfdi: 'G03',
        domicilio: DOMICILIO_CAPTURADO,
      },
      correo: '',
      telefono: '',
    })
    expect(editar).not.toHaveBeenCalled()
    expect(screen.getByRole('status')).toHaveTextContent('Aceros Norte quedó agregado.')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    fireEvent.click(boton('Agregar cliente'))
    expect(screen.queryByText('Aceros Norte quedó agregado.')).not.toBeInTheDocument()
  })

  it('un prospecto solo necesita su nombre', async () => {
    await renderizar()
    crear.mockResolvedValue(ANA)
    fireEvent.click(boton('Agregar cliente'))
    expect(campo('Nombre')).toBeRequired()
    expect(campo('Nombre')).toHaveAccessibleDescription(
      'Como lo conocen en la empresa. Puede ser su nombre comercial.',
    )
    expect(campo(CON_DATOS)).toHaveAccessibleDescription(
      'Hacen falta para facturarle a su nombre. Puedes agregarlos después.',
    )
    escribir('Nombre', 'Ana López')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Ana López quedó agregado.')
    expect(crear).toHaveBeenCalledWith({ nombre: 'Ana López', datosFiscales: null, correo: '', telefono: '' })
  })

  it('edita con los datos actuales a la vista', async () => {
    await renderizar(ACEROS, ANA)
    fireEvent.click(boton('Editar Ana López'))
    expect(valores(CONTACTO)).toEqual(['Ana López', '', ''])
    fireEvent.click(campo(CON_DATOS))
    expect(campo(CON_DATOS)).toHaveAccessibleDescription('Cópialos de su constancia de situación fiscal.')
    expect(valores(FISCALES)).toEqual(SIN_FISCALES)
    expect(valores(DOMICILIO)).toEqual(SIN_DOMICILIO)
    expect(screen.getByRole('group', { name: 'Domicilio fiscal' })).not.toHaveTextContent('Falta su domicilio')
    fireEvent.click(boton('Cancelar'))

    fireEvent.click(boton('Editar Aceros Norte'))
    expect(screen.getByRole('dialog', { name: 'Editar Aceros Norte' })).toBeInTheDocument()
    expect(valores(CONTACTO)).toEqual(['Aceros Norte', 'pagos@aceros.mx', '8112345678'])
    expect(valores(FISCALES)).toEqual(['ABC010101AB1', 'ACEROS DEL NORTE', '601', 'G03'])
    expect(valores(DOMICILIO)).toEqual(DOMICILIO_DE_ACEROS)
    editar.mockResolvedValue({ ...ACEROS, nombre: 'Aceros Sur' })
    escribir('Nombre', 'Aceros Sur')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Datos de Aceros Sur guardados.')
    expect(editar).toHaveBeenCalledWith('c1', {
      nombre: 'Aceros Sur',
      datosFiscales: {
        rfc: 'ABC010101AB1',
        nombreFiscal: 'ACEROS DEL NORTE',
        regimenFiscal: '601',
        usoCfdi: 'G03',
        domicilio: DOMICILIO_CAPTURADO,
      },
      correo: 'pagos@aceros.mx',
      telefono: '8112345678',
    })
    expect(crear).not.toHaveBeenCalled()
  })

  it('avisa antes de quitar los datos fiscales, y al volver a marcarlos siguen ahí', async () => {
    await renderizar(ACEROS)
    fireEvent.click(boton('Editar Aceros Norte'))
    fireEvent.click(campo(CON_DATOS))
    expect(campo(CON_DATOS)).toHaveAccessibleDescription(
      'Al guardar se quitarán los que tiene y ya no se le podrá facturar a su nombre.',
    )
    expect(screen.queryByLabelText('RFC')).not.toBeInTheDocument()
    fireEvent.click(campo(CON_DATOS))
    expect(valores(FISCALES)).toEqual(['ABC010101AB1', 'ACEROS DEL NORTE', '601', 'G03'])
    expect(valores(DOMICILIO)).toEqual(DOMICILIO_DE_ACEROS)

    fireEvent.click(campo(CON_DATOS))
    editar.mockResolvedValue({ ...ACEROS, datosFiscales: null })
    fireEvent.click(boton('Guardar'))
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
    expect(editar).toHaveBeenCalledWith('c1', {
      nombre: 'Aceros Norte',
      datosFiscales: null,
      correo: 'pagos@aceros.mx',
      telefono: '8112345678',
    })
  })

  it('a quien solo tiene el código postal le pide el resto del domicilio fiscal', async () => {
    const antiguo = { ...ACEROS, datosFiscales: { ...ACEROS.datosFiscales!, domicilio: null } }
    await renderizar(antiguo)
    fireEvent.click(boton('Editar Aceros Norte'))

    const domicilio = screen.getByRole('group', { name: 'Domicilio fiscal' })
    expect(within(domicilio).getByText('Falta su domicilio fiscal: cópialo de su constancia.')).toHaveClass('ayuda')
    expect(valores(DOMICILIO)).toEqual(['', '', '', '', '64000', ''])
    expect(['Calle', 'Número exterior', 'Colonia', 'Código postal', 'Municipio o alcaldía'].map((e) => campo(e).required))
      .toEqual([true, true, true, true, true])
    expect(campo('Número interior (opcional)')).not.toBeRequired()
    expect(campo('Número exterior')).toHaveAccessibleDescription('Si no tiene, escribe S/N.')
  })

  it('del público en general solo manda el código postal, aunque antes se haya escrito más', async () => {
    await renderizar()
    crear.mockResolvedValue(ANA)
    abrirAltaFiscal()
    escribir('Nombre', 'Mostrador')
    escribir('Calle', 'Av. Juárez')
    escribir('RFC', 'XAXX010101000')
    escribir('Código postal', '64000')
    await waitFor(() => expect(campo('Régimen fiscal')).toHaveValue('616'))
    await waitFor(() => expect(campo('Uso de CFDI por defecto')).toHaveValue('S01'))
    fireEvent.click(boton('Guardar'))

    await waitFor(() => expect(crear).toHaveBeenCalled())
    expect(crear.mock.calls[0][0].datosFiscales?.domicilio).toEqual({
      calle: '',
      numeroExterior: '',
      numeroInterior: '',
      colonia: '',
      codigoPostal: '64000',
      municipio: '',
    })
  })

  it('abre las direcciones del cliente', async () => {
    vi.mocked(listarDireccionesDeCliente).mockReset().mockResolvedValue([])
    await renderizar(ACEROS)

    fireEvent.click(boton('Direcciones de Aceros Norte'))

    expect(screen.getByRole('dialog', { name: 'Direcciones de Aceros Norte' })).toBeInTheDocument()
    expect(await screen.findByText('Todavía no tiene direcciones de entrega o servicio.')).toBeInTheDocument()
    expect(listarDireccionesDeCliente).toHaveBeenCalledWith('c1', expect.anything())
    fireEvent.click(boton('Cerrar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('las direcciones de cada cliente son suyas', async () => {
    const bodega = {
      id: 'd1',
      nombre: 'Bodega de Aceros',
      direccion: ACEROS.datosFiscales!.domicilio!,
      referencias: null,
      recibe: null,
      telefono: null,
      paraEntrega: true,
      paraServicio: false,
      predeterminada: true,
    }
    vi.mocked(listarDireccionesDeCliente)
      .mockReset()
      .mockImplementation(async (id) => (id === 'c1' ? [bodega] : []))
    await renderizar(ACEROS, ANA)

    fireEvent.click(boton('Direcciones de Aceros Norte'))
    expect(await screen.findByRole('listitem', { name: 'Bodega de Aceros' })).toBeInTheDocument()
    fireEvent.click(boton('Cerrar'))
    fireEvent.click(boton('Direcciones de Ana López'))

    expect(screen.queryByRole('listitem', { name: 'Bodega de Aceros' })).not.toBeInTheDocument()
    expect(await screen.findByText('Todavía no tiene direcciones de entrega o servicio.')).toBeInTheDocument()
  })

  it('no repite el nombre fiscal si es el mismo', async () => {
    await renderizar({ ...ACEROS, nombre: 'ACEROS DEL NORTE' })

    expect(fila('ACEROS DEL NORTE')).toBeInTheDocument()
  })

  it('solo ofrece los regímenes y usos del tipo de persona del RFC', async () => {
    await renderizar()
    abrirAltaFiscal()
    await waitFor(() => expect(opciones('Régimen fiscal')).toEqual(['', '601', '612', '616']))
    await waitFor(() => expect(opciones('Uso de CFDI por defecto')).toEqual(['', 'D01', 'G03', 'S01']))
    expect(campo('RFC')).not.toHaveAccessibleDescription()

    escribir('RFC', 'ABC010101AB1')
    expect(campo('RFC')).toHaveAccessibleDescription('Persona moral')
    expect(opciones('Régimen fiscal')).toEqual(['', '601'])
    expect(opciones('Uso de CFDI por defecto')).toEqual(['', 'G03', 'S01'])
    expect(valores(FISCALES).slice(1)).toEqual(['', '', ''])

    escribir('RFC', 'ABCD010101AB1')
    expect(campo('RFC')).toHaveAccessibleDescription('Persona física')
    expect(opciones('Régimen fiscal')).toEqual(['', '612', '616'])
  })

  it('con el RFC del público en general llena lo que fija el SAT, sin pisar el nombre', async () => {
    await renderizar()
    abrirAltaFiscal()

    escribir('RFC', ' xaxx010101000')

    expect(campo('RFC')).toHaveAccessibleDescription('Público en general')
    await waitFor(() => expect(valores(FISCALES).slice(1)).toEqual(['PUBLICO EN GENERAL', '616', 'S01']))
    expect(screen.getByRole('group', { name: 'Domicilio fiscal' })).toHaveTextContent(
      'Del público en general basta el código postal.',
    )
    expect(screen.queryByLabelText('Calle')).not.toBeInTheDocument()
    expect(campo('Código postal')).toBeRequired()

    escribir('Nombre fiscal', 'MOSTRADOR')
    escribir('RFC', 'XAXX01010100')
    escribir('RFC', 'XAXX010101000')
    expect(campo('Nombre fiscal')).toHaveValue('MOSTRADOR')
  })

  it('avisa si el nombre lleva el tipo de sociedad y de qué estado es el código postal', async () => {
    vi.mocked(buscarClaveSat).mockResolvedValue({ ...clave('64000', true, true), descripcion: 'Nuevo León' })
    await renderizar()
    abrirAltaFiscal()
    expect(campo('Nombre fiscal')).toHaveAccessibleDescription(AYUDA_DEL_NOMBRE)
    expect(campo('Teléfono (opcional)')).toHaveAccessibleDescription('10 dígitos.')

    escribir('Nombre fiscal', 'ACEROS SA DE CV')
    escribir('Código postal', ' 64000 ')

    expect(campo('Nombre fiscal')).toHaveAccessibleDescription(
      'Revisa su constancia: en el CFDI 4.0 el nombre va sin el tipo de sociedad, como "S.A. de C.V."',
    )
    await waitFor(() =>
      expect(campo('Código postal')).toHaveAccessibleDescription('Nuevo León'),
    )
    expect(buscarClaveSat).toHaveBeenCalledWith('CodigoPostal', '64000', expect.anything())
  })

  it('los errores del servidor van en su campo y no cierran el diálogo', async () => {
    await renderizar()
    const errors = {
      nombre: ['Nombre vacío.'],
      rfc: ['RFC malo.'],
      nombreFiscal: ['Nombre malo.'],
      regimenFiscal: ['Régimen malo.'],
      usoCfdi: ['Uso malo.'],
      'domicilio.calle': ['Calle mala.'],
      'domicilio.numeroExterior': ['Número malo.'],
      'domicilio.numeroInterior': ['Interior malo.'],
      'domicilio.colonia': ['Colonia mala.'],
      'domicilio.codigoPostal': ['CP malo.'],
      'domicilio.municipio': ['Municipio malo.'],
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
    const etiquetas = ['Nombre', ...FISCALES, ...DOMICILIO, 'Correo (opcional)', 'Teléfono (opcional)']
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
    fireEvent.click(boton('Dar de baja a Ana López'))
    const dialogo = screen.getByRole('dialog', { name: 'Dar de baja a Ana López' })
    expect(dialogo).toHaveTextContent('puedes volver a darlo de alta.')
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(desactivar).not.toHaveBeenCalled()

    fireEvent.click(boton('Dar de baja a Ana López'))
    fireEvent.click(boton('Sí, dar de baja'))
    expect(await screen.findByRole('alert')).toHaveTextContent('El cliente no existe.')

    listar.mockResolvedValue(pagina([ACEROS]))
    fireEvent.click(boton('Sí, dar de baja'))
    await waitFor(() => expect(boton('Sí, dar de baja')).toBeDisabled())
    expect(boton('Cancelar')).toBeDisabled()
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    baja.terminar()

    expect(await screen.findByRole('status')).toHaveTextContent('Ana López quedó dado de baja.')
    expect(desactivar).toHaveBeenCalledWith('c2')
    await waitFor(() => expect(screen.queryByRole('rowheader', { name: 'Ana López' })).not.toBeInTheDocument())
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })
})
