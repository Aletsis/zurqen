import { api } from '../../compartido/api/cliente.ts'
import { cumplir, exigir } from '../../compartido/api/errores.ts'
import type { components } from '../../compartido/api/esquema.ts'

/** Una factura (RF-FAC-01). Sus montos viajan como texto, en pesos, y solo los calcula el servidor. */
export type Factura = components['schemas']['FacturaDto']
export type FacturaDeLista = components['schemas']['FacturaDeListaDto']
export type PaginaDeFacturas = components['schemas']['PaginaOfFacturaDeListaDto']
/** Lo que se captura de una factura; el servidor valida. */
export type DatosDeFactura = components['schemas']['FacturaCapturada']
/** RF-FAC-12: en porcentaje o en pesos. */
export type Descuento = components['schemas']['DescuentoCapturado']
export type TipoDeDescuento = components['schemas']['TipoDeDescuento']
export type PartidaCapturada = components['schemas']['PartidaCapturada']
export type FacturaCalculada = components['schemas']['FacturaCalculadaDto']
export type Totales = components['schemas']['TotalesDto']
/** Lo que alguien debe atender para que se siga timbrando (RF-FAC-11). */
export type AvisosDeTimbrado = components['schemas']['AvisosDeTimbradoDto']
/** Los PAC que se pueden elegir y la cuenta de la empresa, sin su contraseña (RF-FAC-10). */
export type Pac = components['schemas']['PacDto']
export type CuentaDePac = components['schemas']['CuentaDePacDto']
export type DatosDePac = components['schemas']['PacCapturado']
/** Qué dicen los PDF de las facturas (RF-FAC-13). */
export type TextosDelPdf = components['schemas']['TextosDelPdfDto']
/** Lo que se captura de una factura global (RF-FAC-14); el servidor valida. */
export type DatosDeFacturaGlobal = components['schemas']['FacturaGlobalCapturada']
/** Una venta de la factura global: su total ya incluye el IVA. */
export type Venta = components['schemas']['VentaDto']
export type VentasDeArchivo = components['schemas']['VentasDeArchivoDto']
/** Una sucursal activa con sus series de facturas. */
export type SucursalParaFacturar = components['schemas']['SucursalParaFacturarDto']

/**
 * Facturas de la empresa activa, de la más reciente a la más antigua, cuyo cliente tiene las palabras de `buscar` en sus
 * nombres o su RFC; exige VerFacturas o Timbrar. Con `porAtender`, solo las que cuentan los avisos.
 */
export const listarFacturas = (
  buscar: string,
  porAtender: boolean,
  cursor?: string,
  signal?: AbortSignal,
): Promise<PaginaDeFacturas> =>
  exigir(
    api.GET('/api/v1/facturacion/facturas', {
      params: { query: { buscar: buscar || undefined, porAtender: porAtender || undefined, cursor } },
      signal,
    }),
  )

export const obtenerAvisos = (signal?: AbortSignal): Promise<AvisosDeTimbrado> =>
  exigir(api.GET('/api/v1/facturacion/facturas/avisos', { signal }))

/** Con sus avisos: lo que hoy impediría timbrarla. */
export const obtenerFactura = (id: string, signal?: AbortSignal): Promise<Factura> =>
  exigir(api.GET('/api/v1/facturacion/facturas/{id}', { params: { path: { id } }, signal }))

export type FormatoDeFactura = 'pdf' | 'xml'

/** El XML o el PDF de una factura timbrada (RF-FAC-06); basta con VerFacturas. */
export const obtenerArchivo = (id: string, formato: FormatoDeFactura): Promise<Blob> => {
  const opciones = { params: { path: { id } }, parseAs: 'blob' } as const
  return exigir(
    formato === 'pdf'
      ? api.GET('/api/v1/facturacion/facturas/{id}/pdf', opciones)
      : api.GET('/api/v1/facturacion/facturas/{id}/xml', opciones),
  )
}

/** Las sucursales y series que se pueden elegir; exige Timbrar, como todo lo que sigue. */
export const obtenerOpciones = (signal?: AbortSignal): Promise<SucursalParaFacturar[]> =>
  exigir(api.GET('/api/v1/facturacion/facturas/opciones', { signal }))

/** De lo que dependen los importes; sin cliente se calcula sin retenciones (RF-FIS-03). */
export type DatosPorCalcular = {
  clienteId: string | null
  partidas: PartidaCapturada[]
  quitarRetencionDeIsr: boolean
  descuento: Descuento | null
}

/** Los importes de lo capturado, sin guardar. Con `facturaId`, admite los precios que ese borrador ya tenía. */
export const calcularFactura = (
  facturaId: string | null,
  datos: DatosPorCalcular,
  signal?: AbortSignal,
): Promise<FacturaCalculada> =>
  exigir(api.POST('/api/v1/facturacion/facturas/calcular', { body: { facturaId, ...datos }, signal }))

export const crearFactura = (datos: DatosDeFactura): Promise<Factura> =>
  exigir(api.POST('/api/v1/facturacion/facturas', { body: datos }))

export const editarFactura = (id: string, datos: DatosDeFactura): Promise<Factura> =>
  exigir(api.PUT('/api/v1/facturacion/facturas/{id}', { params: { path: { id } }, body: datos }))

/** Los totales de unas ventas, sin guardar. */
export const calcularFacturaGlobal = (ventas: Venta[], signal?: AbortSignal): Promise<Totales> =>
  exigir(api.POST('/api/v1/facturacion/facturas-globales/calcular', { body: { ventas }, signal }))

/**
 * Las ventas de un archivo de Excel o CSV, revisadas y sin guardar (RF-FAC-15). Si algo está mal, el error dice en qué filas. Con la
 * sucursal también revisa que no estén en otra factura global; `facturaId` es la que se edita.
 */
export const leerVentasDeArchivo = (
  archivo: File,
  sucursalId: string | null,
  facturaId: string | null,
): Promise<VentasDeArchivo> =>
  exigir(
    api.POST('/api/v1/facturacion/facturas-globales/leer-archivo', {
      body: {},
      bodySerializer: () => {
        const formulario = new FormData()
        formulario.append('archivo', archivo)
        if (sucursalId) formulario.append('sucursalId', sucursalId)
        if (facturaId) formulario.append('facturaId', facturaId)
        return formulario
      },
    }),
  )

export const crearFacturaGlobal = (datos: DatosDeFacturaGlobal): Promise<Factura> =>
  exigir(api.POST('/api/v1/facturacion/facturas-globales', { body: datos }))

export const editarFacturaGlobal = (id: string, datos: DatosDeFacturaGlobal): Promise<Factura> =>
  exigir(api.PUT('/api/v1/facturacion/facturas-globales/{id}', { params: { path: { id } }, body: datos }))

/** Solo un borrador, que no tiene folio ni validez fiscal. */
export const eliminarFactura = (id: string): Promise<void> =>
  cumplir(api.DELETE('/api/v1/facturacion/facturas/{id}', { params: { path: { id } } }))

/**
 * Le da folio, la sella y la deja por timbrar; el Worker la manda al PAC (RF-FAC-02).
 * @param clave La misma en cada reintento de la misma petición: así nunca se emite dos veces.
 */
export const timbrarFactura = (id: string, clave: string): Promise<Factura> =>
  exigir(
    api.POST('/api/v1/facturacion/facturas/{id}/timbrar', {
      params: { path: { id }, header: { 'Idempotency-Key': clave } },
    }),
  )

/** Le pregunta otra vez al PAC, sin esperar al próximo intento (RF-FAC-04). */
export const reintentarTimbrado = (id: string): Promise<Factura> =>
  exigir(api.POST('/api/v1/facturacion/facturas/{id}/reintentar', { params: { path: { id } } }))

/** Da por terminada una que no se timbró; conserva su folio (RF-FAC-11). */
export const descartarFactura = (id: string, motivo: string): Promise<Factura> =>
  exigir(api.POST('/api/v1/facturacion/facturas/{id}/descartar', { params: { path: { id } }, body: { motivo } }))

/** Exige ConfigurarPac, como lo que sigue. */
export const obtenerPac = (signal?: AbortSignal): Promise<Pac> => exigir(api.GET('/api/v1/facturacion/pac', { signal }))

export const guardarPac = (datos: DatosDePac): Promise<CuentaDePac> =>
  exigir(api.PUT('/api/v1/facturacion/pac', { body: datos }))

/** Comprueba las credenciales sin guardarlas ni timbrar; regresa por qué no sirven, o null. */
export const probarPac = async (datos: DatosDePac): Promise<string | null> =>
  (await exigir(api.POST('/api/v1/facturacion/pac/probar', { body: datos }))).problema

/** Exige ConfigurarTextosDelPdf, como guardarlos. */
export const obtenerTextosDelPdf = (signal?: AbortSignal): Promise<TextosDelPdf> =>
  exigir(api.GET('/api/v1/facturacion/textos-del-pdf', { signal }))

export const guardarTextosDelPdf = (textos: TextosDelPdf): Promise<TextosDelPdf> =>
  exigir(api.PUT('/api/v1/facturacion/textos-del-pdf', { body: textos }))
