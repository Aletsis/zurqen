import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { buscarClaveSat } from '../../../compartido/catalogos/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { JUAREZ, JUAREZ_CAPTURADA } from '../../../pruebas/direcciones.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type Empresa,
  type PaginaDeSucursales,
  type Sucursal,
  activarSucursal,
  crearSucursal,
  desactivarSucursal,
  editarSucursal,
  listarSucursales,
  obtenerEmpresa,
} from '../api.ts'
import Sucursales from './Sucursales.tsx'

vi.mock('../api.ts', () => ({
  listarSucursales: vi.fn(),
  crearSucursal: vi.fn(),
  editarSucursal: vi.fn(),
  desactivarSucursal: vi.fn(),
  activarSucursal: vi.fn(),
  obtenerEmpresa: vi.fn(),
}))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ buscarClaveSat: vi.fn() }))

const listar = vi.mocked(listarSucursales)
const crear = vi.mocked(crearSucursal)
const editar = vi.mocked(editarSucursal)
const desactivar = vi.mocked(desactivarSucursal)
const activar = vi.mocked(activarSucursal)
const empresa = vi.mocked(obtenerEmpresa)

const MATRIZ: Sucursal = {
  id: 's1',
  clave: 'MATRIZ',
  nombre: 'Matriz',
  codigoPostal: '64000',
  direccion: null,
  activa: true,
}
const NORTE: Sucursal = {
  id: 's2',
  clave: 'NORTE',
  nombre: 'Norte',
  codigoPostal: '06600',
  direccion: { ...JUAREZ, codigoPostal: '06600' },
  activa: true,
}
const CAPTURADA = { ...JUAREZ_CAPTURADA, codigoPostal: '06600' }
const EMPRESA: Empresa = {
  rfc: 'ABC010101AB1',
  razonSocial: 'ABC',
  regimenFiscal: '601',
  codigoPostal: '64000',
  domicilio: JUAREZ,
  sinRetencionDeIsr: false,
  estimuloFronterizo: 'Ninguno',
  logotipo: null,
}
const SOLO_MATRIZ = 'Es la única activa; para desactivarla, primero activa o agrega otra.'

const pagina = (elementos: Sucursal[], siguienteCursor: string | null = null): PaginaDeSucursales => ({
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
const botonDe = (nombre: string, boton: string) => within(tarjeta(nombre)).getByRole('button', { name: boton })
const boton = (nombre: string) => screen.getByRole('button', { name: nombre })
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })

function llenarDireccion() {
  escribir('Calle', 'Av. Juárez')
  escribir('Número exterior', '12')
  escribir('Colonia', 'Centro')
  escribir('Código postal', '06600')
  escribir('Municipio o alcaldía', 'Monterrey')
}

/** Abre el alta con los campos obligatorios llenos, para poder enviarla. */
function llenarAlta() {
  fireEvent.click(boton('Agregar sucursal'))
  escribir('Clave', 'norte')
  escribir('Nombre', 'Norte')
  llenarDireccion()
}

const montar = () =>
  render(
    <ConContexto valor={contextoFalso(conSesion())}>
      <Sucursales />
    </ConContexto>,
  )

async function renderizar(...sucursales: Sucursal[]) {
  listar.mockResolvedValue(pagina(sucursales))
  montar()
  await screen.findByRole('heading', { name: 'Sucursales' })
}

describe('Sucursales (RF-NUC-14)', () => {
  beforeEach(() => {
    for (const falsa of [listar, crear, editar, desactivar, activar]) falsa.mockReset()
    vi.mocked(buscarClaveSat).mockReset().mockResolvedValue(null)
    empresa.mockReset().mockResolvedValue({ ...EMPRESA, domicilio: null })
  })

  it('mientras carga lo dice', () => {
    listar.mockReturnValue(new Promise(() => {}))
    montar()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando sucursales…')
  })

  it('si no se pudieron leer muestra el motivo', async () => {
    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    montar()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.getByRole('heading', { name: 'Sucursales' })).toBeInTheDocument()
  })

  it('muestra cada sucursal con su clave, su código postal y su estado', async () => {
    await renderizar(MATRIZ, { ...NORTE, activa: false })

    expect(tarjeta('Matriz')).toHaveTextContent('Clave: MATRIZ')
    expect(tarjeta('Matriz')).toHaveTextContent('Código postal de expedición: 64000')
    expect(tarjeta('Matriz')).not.toHaveTextContent('Desactivada')
    expect(tarjeta('Matriz')).toHaveTextContent('Falta la dirección completa')
    expect(tarjeta('Norte')).toHaveTextContent('Av. Juárez 12, Centro, C.P. 06600, Monterrey, Nuevo León')
    expect(tarjeta('Norte')).not.toHaveTextContent('Falta la dirección')
    expect(tarjeta('Norte')).toHaveTextContent('Desactivada')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('no ofrece desactivar la única activa y explica por qué', async () => {
    await renderizar(MATRIZ, { ...NORTE, activa: false })

    expect(botonDe('Matriz', 'Desactivar')).toBeDisabled()
    expect(tarjeta('Matriz')).toHaveTextContent(SOLO_MATRIZ)
    expect(botonDe('Norte', 'Activar')).toBeEnabled()
    expect(tarjeta('Norte')).not.toHaveTextContent(SOLO_MATRIZ)
  })

  it('con más páginas no supone que es la única activa, y las carga', async () => {
    const segunda = pendiente<PaginaDeSucursales>()
    listar.mockResolvedValueOnce(pagina([MATRIZ], 'c1')).mockReturnValueOnce(segunda.promesa)
    montar()
    const mas = await screen.findByRole('button', { name: 'Cargar más' })
    expect(botonDe('Matriz', 'Desactivar')).toBeEnabled()
    expect(tarjeta('Matriz')).not.toHaveTextContent(SOLO_MATRIZ)

    fireEvent.click(mas)
    await waitFor(() => expect(mas).toBeDisabled())
    segunda.terminar(pagina([NORTE]))

    expect(await screen.findByRole('listitem', { name: 'Norte' })).toBeInTheDocument()
    expect(listar.mock.calls.map(([cursor]) => cursor)).toEqual([undefined, 'c1'])
    expect(tarjeta('Matriz')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('agrega una sucursal y vuelve a leer la lista', async () => {
    await renderizar(MATRIZ)
    crear.mockResolvedValue(NORTE)
    fireEvent.click(boton('Agregar sucursal'))
    expect(screen.getByRole('dialog', { name: 'Agregar sucursal' })).toBeInTheDocument()
    expect([campo('Clave'), campo('Nombre'), campo('Código postal')].map((c) => c.value)).toEqual(['', '', ''])

    escribir('Clave', 'norte')
    escribir('Nombre', 'Norte')
    llenarDireccion()
    listar.mockResolvedValue(pagina([MATRIZ, NORTE]))
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('listitem', { name: 'Norte' })).toBeInTheDocument()
    expect(crear).toHaveBeenCalledWith({ clave: 'norte', nombre: 'Norte', direccion: CAPTURADA })
    expect(editar).not.toHaveBeenCalled()
    expect(screen.getByRole('status')).toHaveTextContent('Norte quedó agregada.')
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
  })

  it('edita con los datos actuales a la vista', async () => {
    await renderizar(MATRIZ, NORTE)
    editar.mockResolvedValue({ ...NORTE, nombre: 'Centro' })
    fireEvent.click(botonDe('Norte', 'Editar'))
    expect(screen.getByRole('dialog', { name: 'Editar Norte' })).toBeInTheDocument()
    expect([campo('Clave'), campo('Nombre'), campo('Código postal')].map((c) => c.value)).toEqual([
      'NORTE',
      'Norte',
      '06600',
    ])

    escribir('Nombre', 'Centro')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Datos de Centro guardados.')
    expect(editar).toHaveBeenCalledWith('s2', { clave: 'NORTE', nombre: 'Centro', direccion: CAPTURADA })
    expect(crear).not.toHaveBeenCalled()
  })

  it('a una sucursal sin dirección le conserva el código postal y se puede copiar el domicilio fiscal', async () => {
    empresa.mockResolvedValue({ ...EMPRESA, domicilio: { ...JUAREZ, codigoPostal: '64010' } })
    editar.mockResolvedValue(MATRIZ)
    await renderizar(MATRIZ)
    fireEvent.click(botonDe('Matriz', 'Editar'))
    expect(campo('Código postal')).toHaveValue('64000')
    expect(campo('Calle')).toHaveValue('')

    fireEvent.click(await screen.findByRole('button', { name: 'Usar el domicilio fiscal' }))
    expect(campo('Calle')).toHaveValue('Av. Juárez')
    fireEvent.click(boton('Guardar'))

    await waitFor(() =>
      expect(editar).toHaveBeenCalledWith('s1', {
        clave: 'MATRIZ',
        nombre: 'Matriz',
        direccion: { ...JUAREZ_CAPTURADA, codigoPostal: '64010' },
      }),
    )
  })

  it('sin domicilio fiscal completo, o si no se puede leer, no ofrece copiarlo', async () => {
    empresa.mockRejectedValue(new ApiError(500, 'Falló.'))
    await renderizar(MATRIZ)
    fireEvent.click(boton('Agregar sucursal'))
    await waitFor(() => expect(empresa).toHaveBeenCalled())

    expect(screen.queryByRole('button', { name: 'Usar el domicilio fiscal' })).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('dice de qué estado es el código postal', async () => {
    vi.mocked(buscarClaveSat).mockImplementation(async (_, clave) =>
      clave === '64000'
        ? { clave, descripcion: 'Nuevo León', vigenteDesde: '2022-01-01', vigenteHasta: null, atributos: {} }
        : null,
    )
    await renderizar(MATRIZ)
    fireEvent.click(boton('Agregar sucursal'))
    const cp = campo('Código postal')
    expect(cp).not.toHaveAccessibleDescription()
    expect(screen.getByRole('group', { name: 'Dirección' })).toHaveTextContent(
      'Su código postal es el lugar de expedición de las facturas de esta sucursal.',
    )

    escribir('Código postal', ' 64000 ')
    await waitFor(() => expect(cp).toHaveAccessibleDescription('Nuevo León'))
    expect(buscarClaveSat).toHaveBeenCalledWith('CodigoPostal', '64000', expect.anything())

    escribir('Código postal', '99999')
    await waitFor(() => expect(cp).toHaveAccessibleDescription('No está vigente en el catálogo del SAT.'))
  })

  it('los errores del servidor van en su campo y no cierran el diálogo', async () => {
    await renderizar(MATRIZ)
    crear.mockRejectedValueOnce(
      new ApiError(400, 'Revisa los datos.', {
        errors: { clave: ['Clave mala.'], nombre: ['Nombre malo.'], 'direccion.codigoPostal': ['CP malo.'], 'direccion.calle': ['Calle mala.'] },
      }),
    )
    crear.mockRejectedValueOnce(new ApiError(409, 'Ya hay otra sucursal con la clave MATRIZ.'))
    const otro = pendiente<Sucursal>()
    crear.mockReturnValueOnce(otro.promesa)
    llenarAlta()

    fireEvent.click(boton('Guardar'))
    await waitFor(() => expect(campo('Clave')).toHaveAccessibleDescription(/^Clave mala\./))
    expect(campo('Nombre')).toHaveAccessibleDescription('Nombre malo.')
    expect(campo('Código postal')).toHaveAccessibleDescription(/^CP malo\./)
    expect(campo('Calle')).toHaveAccessibleDescription('Calle mala.')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Ya hay otra sucursal con la clave MATRIZ.')
    expect(screen.getByRole('dialog')).toBeInTheDocument()

    fireEvent.click(boton('Guardar'))
    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
    otro.terminar(NORTE)
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('mientras guarda no se puede cerrar ni enviar otra vez', async () => {
    await renderizar(MATRIZ)
    const alta = pendiente<Sucursal>()
    crear.mockReturnValue(alta.promesa)
    llenarAlta()

    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(boton('Cancelar')).toBeDisabled()
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
    expect(screen.getByRole('dialog')).toBeInTheDocument()
    alta.terminar(NORTE)
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('cancelar cierra el diálogo sin guardar', async () => {
    await renderizar(MATRIZ)
    fireEvent.click(boton('Agregar sucursal'))

    fireEvent.click(boton('Cancelar'))

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(crear).not.toHaveBeenCalled()
  })

  it('desactivar pide confirmación', async () => {
    await renderizar(MATRIZ, NORTE)
    const baja = pendiente<Sucursal>()
    desactivar.mockReturnValue(baja.promesa)
    fireEvent.click(botonDe('Norte', 'Desactivar'))
    const grupo = () => screen.getByRole('group', { name: 'Confirmar desactivar Norte' })
    expect(grupo()).toHaveTextContent('Sus datos se conservan')
    fireEvent.click(within(grupo()).getByRole('button', { name: 'Cancelar' }))
    expect(screen.queryByRole('group')).not.toBeInTheDocument()
    expect(desactivar).not.toHaveBeenCalled()

    fireEvent.click(botonDe('Norte', 'Desactivar'))
    fireEvent.click(boton('Sí, desactivar'))
    await waitFor(() => expect(boton('Sí, desactivar')).toBeDisabled())
    expect(boton('Cancelar')).toBeDisabled()
    expect(botonDe('Matriz', 'Editar')).toBeDisabled()
    expect(botonDe('Matriz', 'Desactivar')).toBeDisabled()
    listar.mockResolvedValue(pagina([MATRIZ, { ...NORTE, activa: false }]))
    baja.terminar({ ...NORTE, activa: false })

    await waitFor(() => expect(tarjeta('Norte')).toHaveTextContent('Desactivada'))
    expect(desactivar).toHaveBeenCalledWith('s2')
    expect(activar).not.toHaveBeenCalled()
    expect(screen.getByRole('status')).toHaveTextContent('Norte quedó desactivada; sus datos se conservan.')
    expect(screen.queryByRole('group')).not.toBeInTheDocument()
  })

  it('activar no pide confirmación', async () => {
    await renderizar(MATRIZ, { ...NORTE, activa: false })
    activar.mockResolvedValue(NORTE)
    listar.mockResolvedValue(pagina([MATRIZ, NORTE]))

    fireEvent.click(botonDe('Norte', 'Activar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Norte quedó activa.')
    expect(activar).toHaveBeenCalledWith('s2')
    expect(desactivar).not.toHaveBeenCalled()
    await waitFor(() => expect(tarjeta('Norte')).not.toHaveTextContent('Desactivada'))
  })

  it('si el servidor se niega muestra el motivo, y la siguiente acción lo quita', async () => {
    await renderizar(MATRIZ, NORTE)
    desactivar.mockRejectedValue(new ApiError(422, 'Norte es la única sucursal activa.'))
    fireEvent.click(botonDe('Norte', 'Desactivar'))
    fireEvent.click(boton('Sí, desactivar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Norte es la única sucursal activa.')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()

    fireEvent.click(botonDe('Matriz', 'Editar'))

    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
  })

  it.each([
    ['Agregar sucursal', () => boton('Agregar sucursal')],
    ['Editar', () => botonDe('Matriz', 'Editar')],
    ['Desactivar', () => botonDe('Matriz', 'Desactivar')],
  ])('%s quita el aviso anterior', async (_, siguiente) => {
    await renderizar(MATRIZ, { ...NORTE, activa: false })
    activar.mockResolvedValue(NORTE)
    listar.mockResolvedValue(pagina([MATRIZ, NORTE]))
    fireEvent.click(botonDe('Norte', 'Activar'))
    await screen.findByText('Norte quedó activa.')
    await waitFor(() => expect(siguiente()).toBeEnabled())

    fireEvent.click(siguiente())

    expect(screen.queryByText('Norte quedó activa.')).not.toBeInTheDocument()
  })
})
