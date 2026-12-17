import type { DefinicionDeModulo } from '../../compartido/modulos/definicion.ts'

export const facturacion: DefinicionDeModulo = {
  clave: 'facturacion',
  ruta: '/facturacion',
  nombre: 'Facturación',
  descripcion:
    'CFDI 4.0 de ingreso de contado (PUE) y a crédito (PPD), complemento de pagos, cancelación y facturas de proveedores descargadas del SAT.',
  version: 'V1',
  sprints: 'S3 a S5',
  permisos: ['VerFacturas'],
}
