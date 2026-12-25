import { describe, expect, it } from 'vitest'
import { modulos } from './index.ts'

describe('módulos registrados', () => {
  it('siguen el orden del menú', () => {
    expect(modulos.map((m) => m.nombre)).toEqual(['Comercial', 'Facturación', 'Impuestos', 'Contabilidad', 'Configuración'])
  })

  it('tienen rutas únicas de primer nivel', () => {
    const rutas = modulos.map((m) => m.ruta)

    expect(new Set(rutas).size).toBe(rutas.length)
    for (const ruta of rutas) expect(ruta).toMatch(/^\/[a-z]+$/)
  })

  it('solo Contabilidad llega en la V2; los demás, en la V1', () => {
    expect(modulos.filter((m) => m.version === 'V2').map((m) => m.ruta)).toEqual(['/contabilidad'])
    expect(modulos.filter((m) => m.version === 'V1')).toHaveLength(modulos.length - 1)
  })

  it.each(modulos.map((m) => [m.nombre, m] as const))('%s tiene descripción y sprints del plan', (_nombre, modulo) => {
    expect(modulo.descripcion).toMatch(/^[A-ZÁÉÍÓÚ].{20,}\.$/)
    expect(modulo.sprints).toMatch(/^S\d+ (a|y) S\d+$/)
  })

  it('Comercial, Facturación y Configuración se ocultan a quien no tiene sus permisos; los demás no piden ninguno aún', () => {
    const conPermisos = Object.fromEntries(modulos.filter((m) => m.permisos).map((m) => [m.ruta, m.permisos]))

    expect(conPermisos).toEqual({
      '/comercial': ['VerClientes', 'AdministrarClientes', 'VerProductos', 'AdministrarProductos', 'CambiarPrecios'],
      '/facturacion': ['VerFacturas', 'Timbrar'],
      '/configuracion': [
        'ConfigurarEmpresa',
        'ConfigurarCertificados',
        'AdministrarModulos',
        'AdministrarUsuarios',
        'EditarDatosDePersonas',
        'ConfigurarPermisos',
        'AdministrarSeries',
        'ConfigurarPac',
        'VerBitacora',
      ],
    })
  })

  it('cada uno pertenece a un módulo del servidor; Configuración, al Núcleo (RF-NUC-13)', () => {
    expect(modulos.map((m) => m.clave)).toEqual(['comercial', 'facturacion', 'impuestos', 'contabilidad', 'nucleo'])
  })

  it('Comercial, Facturación y Configuración tienen su página', () => {
    expect(modulos.filter((m) => m.pagina).map((m) => m.ruta)).toEqual(['/comercial', '/facturacion', '/configuracion'])
  })
})
