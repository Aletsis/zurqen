import type { components } from '../api/esquema.ts'

/** Una dirección en México como la regresa la API; el estado sale del código postal. */
export type Direccion = components['schemas']['DireccionDto']

/** Los campos de una dirección en un formulario: el estado no se captura. */
export const CAMPOS_DE_DIRECCION = [
  'calle',
  'numeroExterior',
  'numeroInterior',
  'colonia',
  'codigoPostal',
  'municipio',
] as const

export type ValoresDeDireccion = Record<(typeof CAMPOS_DE_DIRECCION)[number], string>

/** Los valores para el formulario: vacíos, o los de una dirección guardada. */
export const valoresDeDireccion = (d?: Direccion | null): ValoresDeDireccion => ({
  calle: d?.calle ?? '',
  numeroExterior: d?.numeroExterior ?? '',
  numeroInterior: d?.numeroInterior ?? '',
  colonia: d?.colonia ?? '',
  codigoPostal: d?.codigoPostal ?? '',
  municipio: d?.municipio ?? '',
})

/** En un renglón, como se escribe en México: «Av. Juárez 12 int. 4B, Centro, C.P. 64000, Monterrey, Nuevo León». */
export const lineaDeDireccion = (d: Direccion): string =>
  `${d.calle} ${d.numeroExterior}${d.numeroInterior ? ` int. ${d.numeroInterior}` : ''}, ${d.colonia}, ` +
  `C.P. ${d.codigoPostal}, ${d.municipio}, ${d.estado}`
