import { type MockInstance, afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  type Cliente,
  type DatosDeDireccionDeCliente,
  type DireccionDeCliente,
  agregarDireccionDeCliente,
  crearCliente,
  desactivarCliente,
  desactivarDireccionDeCliente,
  editarCliente,
  editarDireccionDeCliente,
  listarClientes,
  listarDireccionesDeCliente,
  predeterminarDireccionDeCliente,
} from './api.ts'

const RUTA = '/api/v1/comercial/clientes'
const domicilio = {
  calle: 'Av. Juárez',
  numeroExterior: '12',
  numeroInterior: null,
  colonia: 'Centro',
  codigoPostal: '64000',
  municipio: 'Monterrey',
}
const datos = {
  nombre: 'Aceros',
  datosFiscales: { rfc: 'ABC010101AB1', nombreFiscal: 'ACEROS', regimenFiscal: '601', usoCfdi: 'G03', domicilio },
  correo: '',
  telefono: '',
}
const cliente: Cliente = {
  id: 'c1',
  nombre: 'Aceros',
  datosFiscales: {
    rfc: 'ABC010101AB1',
    nombreFiscal: 'ACEROS',
    regimenFiscal: '601',
    codigoPostal: '64000',
    usoCfdi: 'G03',
    domicilio: { ...domicilio, estado: 'Nuevo León' },
  },
  correo: null,
  telefono: null,
}
const datosDeDireccion: DatosDeDireccionDeCliente = {
  nombre: 'Bodega',
  direccion: domicilio,
  referencias: '',
  recibe: '',
  telefono: '',
  paraEntrega: true,
  paraServicio: false,
}
const direccion: DireccionDeCliente = {
  id: 'd1',
  nombre: 'Bodega',
  direccion: { ...domicilio, estado: 'Nuevo León' },
  referencias: null,
  recibe: null,
  telefono: null,
  paraEntrega: true,
  paraServicio: false,
  predeterminada: true,
}

describe('API de clientes (RF-COM-01, RF-COM-07)', () => {
  let fetch: MockInstance<typeof globalThis.fetch>
  const peticion = () => fetch.mock.calls[0][0] as Request

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json(cliente))
  })
  afterEach(() => fetch.mockRestore())

  it('lista por páginas lo que se busca', async () => {
    const pagina = { elementos: [cliente], siguienteCursor: 'c2' }
    fetch.mockResolvedValue(Response.json(pagina))

    await expect(listarClientes('aceros ñ', 'c1')).resolves.toEqual(pagina)

    const url = new URL(peticion().url)
    expect(peticion().method).toBe('GET')
    expect(url.pathname).toBe(RUTA)
    expect(Object.fromEntries(url.searchParams)).toEqual({ buscar: 'aceros ñ', cursor: 'c1' })
  })

  it('sin nada que buscar no manda el parámetro', async () => {
    await listarClientes('')

    expect(new URL(peticion().url).search).toBe('')
  })

  it.each([
    ['agrega', () => crearCliente(datos), 'POST', RUTA],
    ['edita', () => editarCliente('c1', datos), 'PUT', `${RUTA}/c1`],
  ])('%s con los datos en el cuerpo', async (_, llamar, metodo, ruta) => {
    await expect(llamar()).resolves.toEqual(cliente)

    expect(peticion().method).toBe(metodo)
    expect(new URL(peticion().url).pathname).toBe(ruta)
    await expect(peticion().json()).resolves.toEqual(datos)
  })

  it('da de baja sin esperar datos', async () => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await expect(desactivarCliente('c1')).resolves.toBeUndefined()

    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/c1/desactivar`)
  })

  it('si el servidor se niega da el motivo', async () => {
    fetch.mockResolvedValue(Response.json({ detail: 'El cliente no existe.' }, { status: 404 }))

    await expect(desactivarCliente('c1')).rejects.toThrow('El cliente no existe.')
  })

  it('lista las direcciones del cliente', async () => {
    fetch.mockResolvedValue(Response.json([direccion]))

    await expect(listarDireccionesDeCliente('c1')).resolves.toEqual([direccion])

    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/c1/direcciones`)
  })

  it.each([
    ['agrega', () => agregarDireccionDeCliente('c1', datosDeDireccion), 'POST', `${RUTA}/c1/direcciones`],
    ['edita', () => editarDireccionDeCliente('c1', 'd1', datosDeDireccion), 'PUT', `${RUTA}/c1/direcciones/d1`],
  ])('%s una dirección con sus datos en el cuerpo', async (_, llamar, metodo, ruta) => {
    fetch.mockResolvedValue(Response.json(direccion))

    await expect(llamar()).resolves.toEqual(direccion)

    expect(peticion().method).toBe(metodo)
    expect(new URL(peticion().url).pathname).toBe(ruta)
    await expect(peticion().json()).resolves.toEqual(datosDeDireccion)
  })

  it.each([
    ['predetermina', () => predeterminarDireccionDeCliente('c1', 'd1'), 'predeterminar'],
    ['da de baja', () => desactivarDireccionDeCliente('c1', 'd1'), 'desactivar'],
  ])('%s una dirección sin esperar datos', async (_, llamar, accion) => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await expect(llamar()).resolves.toBeUndefined()

    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/c1/direcciones/d1/${accion}`)
  })
})
