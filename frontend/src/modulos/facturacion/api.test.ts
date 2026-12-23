import { type MockInstance, afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  type DatosDeFactura,
  calcularFactura,
  crearFactura,
  editarFactura,
  eliminarFactura,
  listarFacturas,
  obtenerFactura,
  obtenerOpciones,
} from './api.ts'

const RUTA = '/api/v1/facturacion/facturas'
const partidas = [{ productoId: 'p1', cantidad: '1', valorUnitario: '10' }]
const datos: DatosDeFactura = {
  sucursalId: 's1',
  serieId: 'f1',
  clienteId: 'c1',
  usoCfdi: 'G03',
  metodoPago: 'PUE',
  formaPago: '03',
  observaciones: '',
  partidas,
}

describe('API de facturas (RF-FAC-01)', () => {
  let fetch: MockInstance<typeof globalThis.fetch>
  const peticion = () => fetch.mock.calls[0][0] as Request

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json({ id: 'x1' }))
  })
  afterEach(() => void vi.restoreAllMocks())

  it('lista con la búsqueda y el cursor, y sin búsqueda no la manda', async () => {
    await listarFacturas('aceros', 'cur1')
    await listarFacturas('')

    const urls = fetch.mock.calls.map(([p]) => new URL((p as Request).url))
    expect(urls.map((u) => u.pathname)).toEqual([RUTA, RUTA])
    expect(urls.map((u) => u.search)).toEqual(['?buscar=aceros&cursor=cur1', ''])
  })

  it.each([
    ['lee una', () => obtenerFactura('x1'), `${RUTA}/x1`],
    ['lee las sucursales y series', () => obtenerOpciones(), `${RUTA}/opciones`],
  ])('%s', async (_, llamar, ruta) => {
    await expect(llamar()).resolves.toEqual({ id: 'x1' })

    expect([peticion().method, new URL(peticion().url).pathname]).toEqual(['GET', ruta])
  })

  it.each([
    ['crea', () => crearFactura(datos), 'POST', RUTA, datos],
    ['edita', () => editarFactura('x1', datos), 'PUT', `${RUTA}/x1`, datos],
    ['calcula', () => calcularFactura('x1', partidas), 'POST', `${RUTA}/calcular`, { facturaId: 'x1', partidas }],
  ])('%s con los datos en el cuerpo', async (_, llamar, metodo, ruta, cuerpo) => {
    await expect(llamar()).resolves.toEqual({ id: 'x1' })

    expect([peticion().method, new URL(peticion().url).pathname]).toEqual([metodo, ruta])
    await expect(peticion().json()).resolves.toEqual(cuerpo)
  })

  it('elimina, y si no existe lanza el mensaje del servidor', async () => {
    fetch.mockImplementation(async () => new Response(null, { status: 204 }))
    await expect(eliminarFactura('x1')).resolves.toBeUndefined()
    expect([peticion().method, new URL(peticion().url).pathname]).toEqual(['DELETE', `${RUTA}/x1`])

    fetch.mockImplementation(async () => Response.json({ detail: 'La factura no existe.' }, { status: 404 }))
    await expect(eliminarFactura('x1')).rejects.toThrow('La factura no existe.')
  })
})
