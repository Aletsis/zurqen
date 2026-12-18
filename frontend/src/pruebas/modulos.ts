import type { Modulo } from '../modulos/configuracion/api.ts'

/** Módulos como los regresa la API: el Núcleo y dos de prueba, Comercial y Facturación (que depende de Comercial). */
export const modulosDePrueba = (activos: readonly string[] = [], cambios: Partial<Record<string, Partial<Modulo>>> = {}) =>
  [
    {
      clave: 'nucleo',
      nombre: 'Núcleo',
      descripcion: 'Empresas, personas y permisos.',
      base: true,
      activo: true,
      dependencias: [],
      contratado: true,
    },
    {
      clave: 'comercial',
      nombre: 'Comercial',
      descripcion: 'Clientes y cotizaciones.',
      base: false,
      activo: activos.includes('comercial'),
      dependencias: [],
      contratado: true,
    },
    {
      clave: 'facturacion',
      nombre: 'Facturación',
      descripcion: 'CFDI 4.0.',
      base: false,
      activo: activos.includes('facturacion'),
      dependencias: ['comercial'],
      contratado: true,
    },
  ].map((m): Modulo => ({ ...m, ...cambios[m.clave] }))
