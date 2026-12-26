// @vitest-environment node
// En Node porque jsdom no puede convertir su FormData con archivos en el cuerpo de una petición.
import { afterEach, expect, it, vi } from 'vitest'

afterEach(() => vi.unstubAllGlobals())

it('sube el archivo de ventas con la sucursal y la factura que se edita (RF-FAC-15)', async () => {
  const leidas = { ventas: [], totales: {} }
  const fetch = vi.fn(async (_peticion: Request) => Response.json(leidas))
  vi.stubGlobal('fetch', fetch)
  vi.stubGlobal('location', { origin: 'http://localhost' })
  const { leerVentasDeArchivo } = await import('./api.ts')
  const archivo = new File(['Folio,Total,IVA'], 'ventas.csv')

  await expect(leerVentasDeArchivo(archivo, 's1', 'x1')).resolves.toEqual(leidas)
  await leerVentasDeArchivo(archivo, null, null)

  const [completa, sola] = fetch.mock.calls.map(([p]) => p)
  expect([completa.method, new URL(completa.url).pathname]).toEqual([
    'POST',
    '/api/v1/facturacion/facturas-globales/leer-archivo',
  ])
  const formulario = await completa.formData()
  expect(await (formulario.get('archivo') as File).text()).toBe('Folio,Total,IVA')
  expect([formulario.get('sucursalId'), formulario.get('facturaId')]).toEqual(['s1', 'x1'])
  expect([...(await sola.formData()).keys()]).toEqual(['archivo'])
})
