import { api } from '../../compartido/api/cliente.ts'
import { cumplir, exigir } from '../../compartido/api/errores.ts'
import type { components } from '../../compartido/api/esquema.ts'

/** Una factura (RF-FAC-01). Sus montos viajan como texto, en pesos, y solo los calcula el servidor. */
export type Factura = components['schemas']['FacturaDto']
export type FacturaDeLista = components['schemas']['FacturaDeListaDto']
export type PaginaDeFacturas = components['schemas']['PaginaOfFacturaDeListaDto']
/** Lo que se captura de una factura; el servidor valida. */
export type DatosDeFactura = components['schemas']['FacturaCapturada']
export type PartidaCapturada = components['schemas']['PartidaCapturada']
export type FacturaCalculada = components['schemas']['FacturaCalculadaDto']
export type Totales = components['schemas']['TotalesDto']
/** Una sucursal activa con sus series de facturas. */
export type SucursalParaFacturar = components['schemas']['SucursalParaFacturarDto']

/**
 * Facturas de la empresa activa, de la más reciente a la más antigua, cuyo cliente tiene las palabras de `buscar` en sus
 * nombres o su RFC; exige VerFacturas o Timbrar.
 */
export const listarFacturas = (buscar: string, cursor?: string, signal?: AbortSignal): Promise<PaginaDeFacturas> =>
  exigir(api.GET('/api/v1/facturacion/facturas', { params: { query: { buscar: buscar || undefined, cursor } }, signal }))

/** Con sus avisos: lo que hoy impediría timbrarla. */
export const obtenerFactura = (id: string, signal?: AbortSignal): Promise<Factura> =>
  exigir(api.GET('/api/v1/facturacion/facturas/{id}', { params: { path: { id } }, signal }))

/** Las sucursales y series que se pueden elegir; exige Timbrar, como todo lo que sigue. */
export const obtenerOpciones = (signal?: AbortSignal): Promise<SucursalParaFacturar[]> =>
  exigir(api.GET('/api/v1/facturacion/facturas/opciones', { signal }))

/** Los importes de lo capturado, sin guardar. Con `facturaId`, admite los precios que ese borrador ya tenía. */
export const calcularFactura = (
  facturaId: string | null,
  partidas: PartidaCapturada[],
  signal?: AbortSignal,
): Promise<FacturaCalculada> =>
  exigir(api.POST('/api/v1/facturacion/facturas/calcular', { body: { facturaId, partidas }, signal }))

export const crearFactura = (datos: DatosDeFactura): Promise<Factura> =>
  exigir(api.POST('/api/v1/facturacion/facturas', { body: datos }))

export const editarFactura = (id: string, datos: DatosDeFactura): Promise<Factura> =>
  exigir(api.PUT('/api/v1/facturacion/facturas/{id}', { params: { path: { id } }, body: datos }))

/** Solo un borrador, que no tiene folio ni validez fiscal. */
export const eliminarFactura = (id: string): Promise<void> =>
  cumplir(api.DELETE('/api/v1/facturacion/facturas/{id}', { params: { path: { id } } }))
