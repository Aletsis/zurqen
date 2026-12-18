import { api } from '../../compartido/api/cliente.ts'
import { cumplir, exigir } from '../../compartido/api/errores.ts'
import type { components } from '../../compartido/api/esquema.ts'

export type Cliente = components['schemas']['ClienteDto']
export type PaginaDeClientes = components['schemas']['PaginaOfClienteDto']
/** Lo que se captura de un cliente; el servidor valida, y un correo o un teléfono vacíos quedan sin dato. */
export type DatosDeCliente = {
  rfc: string
  nombreFiscal: string
  regimenFiscal: string
  codigoPostal: string
  usoCfdi: string
  correo: string
  telefono: string
}

/**
 * Clientes activos de la empresa activa, en orden de alta (RF-COM-01), cuyo RFC o nombre tiene las palabras de `buscar`;
 * exige VerClientes o AdministrarClientes.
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
