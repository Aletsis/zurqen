import { api } from '../../compartido/api/cliente.ts'
import { cumplir, exigir } from '../../compartido/api/errores.ts'
import type { components } from '../../compartido/api/esquema.ts'

export type Cliente = components['schemas']['ClienteDto']
export type PaginaDeClientes = components['schemas']['PaginaOfClienteDto']
/**
 * Lo que se captura de un cliente; el servidor valida, y un correo o un teléfono vacíos quedan sin dato. Los datos
 * fiscales van completos o null: sin ellos no se le puede facturar a su nombre.
 */
export type DatosDeCliente = {
  nombre: string
  datosFiscales: components['schemas']['DatosFiscalesCapturados'] | null
  correo: string
  telefono: string
}

/** Un lugar de entrega o servicio de un cliente (RF-COM-07). */
export type DireccionDeCliente = components['schemas']['DireccionDeClienteDto']
/** Lo que se captura de una dirección de cliente; sus errores llegan en "direccion.<campo>". */
export type DatosDeDireccionDeCliente = components['schemas']['DireccionDeClienteCapturada']

/** Un producto o servicio (RF-COM-03). Su precio viaja como texto, en pesos y antes de impuestos. */
export type Producto = components['schemas']['ProductoDto']
export type PaginaDeProductos = components['schemas']['PaginaOfProductoDto']
/** Lo que se captura de un producto o servicio; el servidor valida. */
export type DatosDeProducto = components['schemas']['ProductoCapturado']
/** Al editarlo: todo menos el precio, que cambia quien tiene CambiarPrecios. */
export type CambiosDeProducto = components['schemas']['CambiosDeProducto']
export type IvaPorDefecto = NonNullable<Producto['iva']>
/** La que hace un cliente que es persona moral (RF-FIS-03). */
export type RetencionDeIva = Producto['retencionDeIva']

/**
 * Clientes activos de la empresa activa, en orden de alta (RF-COM-01), cuyo nombre, RFC o nombre fiscal tiene las
 * palabras de `buscar`; exige VerClientes o AdministrarClientes.
 */
export const listarClientes = (buscar: string, cursor?: string, signal?: AbortSignal): Promise<PaginaDeClientes> =>
  exigir(api.GET('/api/v1/comercial/clientes', { params: { query: { buscar: buscar || undefined, cursor } }, signal }))

/** El servidor niega un RFC que ya tiene otro cliente activo (409, RF-COM-02). */
export const crearCliente = (datos: DatosDeCliente): Promise<Cliente> =>
  exigir(api.POST('/api/v1/comercial/clientes', { body: datos }))

export const editarCliente = (id: string, datos: DatosDeCliente): Promise<Cliente> =>
  exigir(api.PUT('/api/v1/comercial/clientes/{id}', { params: { path: { id } }, body: datos }))

/** Baja lógica: deja de listarse y sus documentos se conservan. */
export const desactivarCliente = (id: string): Promise<void> =>
  cumplir(api.POST('/api/v1/comercial/clientes/{id}/desactivar', { params: { path: { id } } }))

/** Las direcciones activas del cliente, la predeterminada primero; exige VerClientes o AdministrarClientes. */
export const listarDireccionesDeCliente = (clienteId: string, signal?: AbortSignal): Promise<DireccionDeCliente[]> =>
  exigir(api.GET('/api/v1/comercial/clientes/{id}/direcciones', { params: { path: { id: clienteId } }, signal }))

/** La primera queda como predeterminada. */
export const agregarDireccionDeCliente = (
  clienteId: string,
  datos: DatosDeDireccionDeCliente,
): Promise<DireccionDeCliente> =>
  exigir(api.POST('/api/v1/comercial/clientes/{id}/direcciones', { params: { path: { id: clienteId } }, body: datos }))

export const editarDireccionDeCliente = (
  clienteId: string,
  direccionId: string,
  datos: DatosDeDireccionDeCliente,
): Promise<DireccionDeCliente> =>
  exigir(
    api.PUT('/api/v1/comercial/clientes/{id}/direcciones/{direccionId}', {
      params: { path: { id: clienteId, direccionId } },
      body: datos,
    }),
  )

/** La que se propone al cotizar o pedir. */
export const predeterminarDireccionDeCliente = (clienteId: string, direccionId: string): Promise<void> =>
  cumplir(
    api.POST('/api/v1/comercial/clientes/{id}/direcciones/{direccionId}/predeterminar', {
      params: { path: { id: clienteId, direccionId } },
    }),
  )

/** Baja lógica; si era la predeterminada, pasa a serlo la más antigua. */
export const desactivarDireccionDeCliente = (clienteId: string, direccionId: string): Promise<void> =>
  cumplir(
    api.POST('/api/v1/comercial/clientes/{id}/direcciones/{direccionId}/desactivar', {
      params: { path: { id: clienteId, direccionId } },
    }),
  )

/**
 * Productos y servicios activos de la empresa activa, en orden de alta (RF-COM-03), cuyo número de identificación,
 * descripción o clave del SAT tiene las palabras de `buscar`; exige VerProductos, AdministrarProductos o CambiarPrecios.
 */
export const listarProductos = (buscar: string, cursor?: string, signal?: AbortSignal): Promise<PaginaDeProductos> =>
  exigir(api.GET('/api/v1/comercial/productos', { params: { query: { buscar: buscar || undefined, cursor } }, signal }))

/** Exige AdministrarProductos y CambiarPrecios: el alta pone el precio. */
export const crearProducto = (datos: DatosDeProducto): Promise<Producto> =>
  exigir(api.POST('/api/v1/comercial/productos', { body: datos }))

export const editarProducto = (id: string, datos: CambiosDeProducto): Promise<Producto> =>
  exigir(api.PUT('/api/v1/comercial/productos/{id}', { params: { path: { id } }, body: datos }))

/** Solo el precio; exige CambiarPrecios. */
export const cambiarPrecio = (id: string, precioUnitario: string): Promise<Producto> =>
  exigir(api.PUT('/api/v1/comercial/productos/{id}/precio', { params: { path: { id } }, body: { precioUnitario } }))

/** Baja lógica: deja de listarse y los documentos que lo usaron lo conservan. */
export const desactivarProducto = (id: string): Promise<void> =>
  cumplir(api.POST('/api/v1/comercial/productos/{id}/desactivar', { params: { path: { id } } }))
