import { type MockInstance, afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  type CambiosDeProducto,
  type DatosDeProducto,
  type Producto,
  cambiarPrecio,
  crearProducto,
  desactivarProducto,
  editarProducto,
  listarProductos,
} from './api.ts'

const RUTA = '/api/v1/comercial/productos'
const cambios: CambiosDeProducto = {
  descripcion: 'Laptop',
  numeroIdentificacion: '',
  claveProdServ: '43211503',
  claveUnidad: 'H87',
  objetoImp: '02',
  iva: 'Tasa16',
  retencionDeIva: 'Ninguna',
}
const datos: DatosDeProducto = { ...cambios, precioUnitario: '15,999.90' }
const producto: Producto = {
  id: 'p1',
  descripcion: 'Laptop',
  numeroIdentificacion: null,
  claveProdServ: '43211503',
  claveUnidad: 'H87',
  precioUnitario: '15999.90',
  objetoImp: '02',
  iva: 'Tasa16',
  retencionDeIva: 'Ninguna',
}

describe('API de productos y servicios (RF-COM-03)', () => {
  let fetch: MockInstance<typeof globalThis.fetch>
  const peticion = () => fetch.mock.calls[0][0] as Request

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json(producto))
  })
  afterEach(() => void vi.restoreAllMocks())

  it('lista con la búsqueda y el cursor, y sin búsqueda no la manda', async () => {
    const pagina = { elementos: [producto], siguienteCursor: null }
    fetch.mockImplementation(async () => Response.json(pagina))

    await expect(listarProductos('laptop', 'cur1')).resolves.toEqual(pagina)
    await listarProductos('')

    const urls = fetch.mock.calls.map(([p]) => new URL((p as Request).url))
    expect(urls.map((u) => u.pathname)).toEqual([RUTA, RUTA])
    expect(urls.map((u) => u.search)).toEqual(['?buscar=laptop&cursor=cur1', ''])
  })

  it.each([
    ['agrega', () => crearProducto(datos), 'POST', RUTA, datos],
    ['edita', () => editarProducto('p1', cambios), 'PUT', `${RUTA}/p1`, cambios],
    ['cambia el precio', () => cambiarPrecio('p1', '1.50'), 'PUT', `${RUTA}/p1/precio`, { precioUnitario: '1.50' }],
  ])('%s con los datos en el cuerpo', async (_, llamar, metodo, ruta, cuerpo) => {
    await expect(llamar()).resolves.toEqual(producto)

    expect(peticion().method).toBe(metodo)
    expect(new URL(peticion().url).pathname).toBe(ruta)
    await expect(peticion().json()).resolves.toEqual(cuerpo)
  })

  it('da de baja sin esperar datos', async () => {
    fetch.mockResolvedValue(new Response(null, { status: 204 }))

    await expect(desactivarProducto('p1')).resolves.toBeUndefined()

    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/p1/desactivar`)
  })
})
