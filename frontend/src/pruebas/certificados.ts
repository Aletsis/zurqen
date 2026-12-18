import type { Certificado } from '../compartido/certificados/api.ts'

/** Un certificado vigente como lo regresa la API. */
export const certificadoDePrueba = (cambios: Partial<Certificado> = {}): Certificado => ({
  numero: '30001000000500003416',
  rfc: 'ABC010101AB1',
  vigenteDesde: '2025-03-01T18:00:00+00:00',
  // Ya es 2 de marzo en UTC, pero todavía 1 en el centro de México.
  vigenteHasta: '2029-03-02T05:00:00+00:00',
  diasParaVencer: 800,
  estado: 'Vigente',
  ...cambios,
})
