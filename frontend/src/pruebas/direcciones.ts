import type { Direccion } from '../compartido/direcciones/direccion.ts'

export const JUAREZ: Direccion = {
  calle: 'Av. Juárez',
  numeroExterior: '12',
  numeroInterior: null,
  colonia: 'Centro',
  codigoPostal: '64000',
  municipio: 'Monterrey',
  estado: 'Nuevo León',
}

/** Lo que manda el formulario al guardar {@link JUAREZ} sin cambios. */
export const JUAREZ_CAPTURADA = {
  calle: 'Av. Juárez',
  numeroExterior: '12',
  numeroInterior: '',
  colonia: 'Centro',
  codigoPostal: '64000',
  municipio: 'Monterrey',
}
