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
