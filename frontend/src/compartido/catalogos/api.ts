import { api } from '../api/cliente.ts'
import { exigir } from '../api/errores.ts'
import type { components } from '../api/esquema.ts'

export type ClaveSat = components['schemas']['ClaveSat']
export type CatalogoSat = components['schemas']['CatalogoSat']

/** Las claves vigentes hoy de un catálogo corto, como el de regímenes (RF-FIS-01); exige VerCatalogosSat. */
export const listarClavesSat = (catalogo: CatalogoSat, signal?: AbortSignal): Promise<ClaveSat[]> =>
  exigir(
    api.GET('/api/v1/fiscal/catalogos/{catalogo}', { params: { path: { catalogo }, query: { limite: 100 } }, signal }),
  ).then((pagina) => pagina.elementos)

/** Las que más se parecen a lo que se busca, hasta 20 y la más parecida primero: si es una clave, esa clave. */
export const sugerirClavesSat = (catalogo: CatalogoSat, buscar: string, signal?: AbortSignal): Promise<ClaveSat[]> =>
  exigir(
    api.GET('/api/v1/fiscal/catalogos/{catalogo}/sugerencias', {
      params: { path: { catalogo }, query: { buscar } },
      signal,
    }),
  )

/** La clave exacta, si está vigente hoy, o null. */
export const buscarClaveSat = (catalogo: CatalogoSat, clave: string, signal?: AbortSignal): Promise<ClaveSat | null> =>
  sugerirClavesSat(catalogo, clave, signal).then((claves) => claves.find((c) => c.clave === clave) ?? null)
