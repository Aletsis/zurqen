import { type MockInstance, afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  type DatosDeFactura,
  type DatosDeFacturaGlobal,
  type DatosDePac,
  calcularFactura,
  calcularFacturaGlobal,
  crearFactura,
  crearFacturaGlobal,
  descartarFactura,
  editarFactura,
  editarFacturaGlobal,
  eliminarFactura,
  guardarPac,
  guardarTextosDelPdf,
  listarFacturas,
  obtenerArchivo,
  obtenerAvisos,
  obtenerFactura,
  obtenerOpciones,
  obtenerPac,
  obtenerTextosDelPdf,
  probarPac,
  reintentarTimbrado,
  timbrarFactura,
} from './api.ts'

const RUTA = '/api/v1/facturacion/facturas'
const RUTA_DEL_PAC = '/api/v1/facturacion/pac'
const RUTA_DE_TEXTOS = '/api/v1/facturacion/textos-del-pdf'
const textos = {
  mostrarObservaciones: true,
  fijo: { mostrar: true, texto: 'Gracias' },
  deContado: { mostrar: false, texto: null },
  deCredito: { mostrar: false, texto: null },
}
const pac: DatosDePac = { proveedor: 'Simulado', ambiente: 'Pruebas', acceso: 'Token', usuario: null, secreto: 'x' }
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
  quitarRetencionDeIsr: false, descuento: null,
}
const RUTA_GLOBAL = '/api/v1/facturacion/facturas-globales'
const ventas = [{ folio: 'T-1', total: '116', iva: 'Tasa16' as const }]
const global: DatosDeFacturaGlobal = {
  sucursalId: 's1',
  serieId: 'f1',
  periodicidad: 'Mensual',
  mes: 12,
  anio: 2026,
  formaPago: '01',
  observaciones: '',
  ventas,
}
const porCalcular = { clienteId: 'c1', partidas, quitarRetencionDeIsr: true, descuento: null }

describe('API de facturas (RF-FAC-01)', () => {
  let fetch: MockInstance<typeof globalThis.fetch>
  const peticion = () => fetch.mock.calls[0][0] as Request

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json({ id: 'x1' }))
  })
  afterEach(() => void vi.restoreAllMocks())

  it('lista con la búsqueda, el filtro y el cursor, y lo vacío no lo manda', async () => {
    await listarFacturas('aceros', true, 'cur1')
    await listarFacturas('', false)

    const urls = fetch.mock.calls.map(([p]) => new URL((p as Request).url))
    expect(urls.map((u) => u.pathname)).toEqual([RUTA, RUTA])
    expect(urls.map((u) => u.search)).toEqual(['?buscar=aceros&porAtender=true&cursor=cur1', ''])
  })

  it.each(['pdf', 'xml'] as const)('descarga el %s sin cambiarle nada (RF-FAC-06)', async (formato) => {
    const bytes = new Uint8Array([0x25, 0xff, 0x00])
    fetch.mockImplementation(async () => new Response(bytes))

    const archivo = await obtenerArchivo('x1', formato)

    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/x1/${formato}`)
    expect(new Uint8Array(await archivo.arrayBuffer())).toEqual(bytes)
  })

  it('si no se puede descargar, dice por qué', async () => {
    fetch.mockImplementation(async () => Response.json({ detail: 'La factura todavía no está timbrada.' }, { status: 409 }))

    await expect(obtenerArchivo('x1', 'pdf')).rejects.toThrow('La factura todavía no está timbrada.')
  })

  it.each([
    ['lee una', () => obtenerFactura('x1'), `${RUTA}/x1`],
    ['lee las sucursales y series', () => obtenerOpciones(), `${RUTA}/opciones`],
    ['lee los avisos', () => obtenerAvisos(), `${RUTA}/avisos`],
    ['lee el PAC', () => obtenerPac(), RUTA_DEL_PAC],
    ['lee los textos del PDF', () => obtenerTextosDelPdf(), RUTA_DE_TEXTOS],
  ])('%s', async (_, llamar, ruta) => {
    await expect(llamar()).resolves.toEqual({ id: 'x1' })

    expect([peticion().method, new URL(peticion().url).pathname]).toEqual(['GET', ruta])
  })

  it.each([
    ['crea', () => crearFactura(datos), 'POST', RUTA, datos],
    ['edita', () => editarFactura('x1', datos), 'PUT', `${RUTA}/x1`, datos],
    ['calcula', () => calcularFactura('x1', porCalcular), 'POST', `${RUTA}/calcular`, { facturaId: 'x1', ...porCalcular }],
    ['crea la global', () => crearFacturaGlobal(global), 'POST', RUTA_GLOBAL, global],
    ['edita la global', () => editarFacturaGlobal('x1', global), 'PUT', `${RUTA_GLOBAL}/x1`, global],
    ['calcula la global', () => calcularFacturaGlobal(ventas), 'POST', `${RUTA_GLOBAL}/calcular`, { ventas }],
    ['descarta', () => descartarFactura('x1', 'Ya no.'), 'POST', `${RUTA}/x1/descartar`, { motivo: 'Ya no.' }],
    ['guarda el PAC', () => guardarPac(pac), 'PUT', RUTA_DEL_PAC, pac],
    ['guarda los textos del PDF', () => guardarTextosDelPdf(textos), 'PUT', RUTA_DE_TEXTOS, textos],
  ])('%s con los datos en el cuerpo', async (_, llamar, metodo, ruta, cuerpo) => {
    await expect(llamar()).resolves.toEqual({ id: 'x1' })

    expect([peticion().method, new URL(peticion().url).pathname]).toEqual([metodo, ruta])
    await expect(peticion().json()).resolves.toEqual(cuerpo)
  })

  it('timbra con su clave de idempotencia y reintenta (RF-FAC-02, RF-FAC-04)', async () => {
    await timbrarFactura('x1', 'clave-1')
    await reintentarTimbrado('x1')

    const [timbrar, reintentar] = fetch.mock.calls.map(([p]) => p as Request)
    expect([timbrar.method, new URL(timbrar.url).pathname]).toEqual(['POST', `${RUTA}/x1/timbrar`])
    expect(timbrar.headers.get('Idempotency-Key')).toBe('clave-1')
    expect([reintentar.method, new URL(reintentar.url).pathname]).toEqual(['POST', `${RUTA}/x1/reintentar`])
  })

  it('probar el PAC regresa el problema, o null si sirve', async () => {
    fetch.mockImplementation(async () => Response.json({ problema: 'Contraseña incorrecta.' }))
    await expect(probarPac(pac)).resolves.toBe('Contraseña incorrecta.')
    expect([peticion().method, new URL(peticion().url).pathname]).toEqual(['POST', `${RUTA_DEL_PAC}/probar`])
    await expect(peticion().json()).resolves.toEqual(pac)

    fetch.mockImplementation(async () => Response.json({ problema: null }))
    await expect(probarPac(pac)).resolves.toBeNull()
  })

  it('elimina, y si no existe lanza el mensaje del servidor', async () => {
    fetch.mockImplementation(async () => new Response(null, { status: 204 }))
    await expect(eliminarFactura('x1')).resolves.toBeUndefined()
    expect([peticion().method, new URL(peticion().url).pathname]).toEqual(['DELETE', `${RUTA}/x1`])

    fetch.mockImplementation(async () => Response.json({ detail: 'La factura no existe.' }, { status: 404 }))
    await expect(eliminarFactura('x1')).rejects.toThrow('La factura no existe.')
  })
})
