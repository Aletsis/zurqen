import { describe, expect, it } from 'vitest'
import { modulos } from './index.ts'

describe('módulos registrados', () => {
  it('siguen el orden del menú', () => {
    expect(modulos.map((m) => m.nombre)).toEqual(['Comercial', 'Facturación', 'Configuración'])
  })

  it('tienen rutas únicas de primer nivel', () => {
    const rutas = modulos.map((m) => m.ruta)

    expect(new Set(rutas).size).toBe(rutas.length)
    for (const ruta of rutas) expect(ruta).toMatch(/^\/[a-z]+$/)
  })

  it.each(modulos.map((m) => [m.nombre, m] as const))('%s dice qué se puede hacer en él', (_nombre, modulo) => {
    expect(modulo.descripcion).toMatch(/^[A-ZÁÉÍÓÚ].{20,}\.$/)
  })

  it('se ocultan a quien no tiene ninguno de sus permisos', () => {
    const conPermisos = Object.fromEntries(modulos.map((m) => [m.ruta, m.permisos]))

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
        'ConfigurarTextosDelPdf',
        'VerBitacora',
      ],
    })
  })

  it('cada uno pertenece a un módulo del servidor; Configuración, al Núcleo (RF-NUC-13)', () => {
    expect(modulos.map((m) => m.clave)).toEqual(['comercial', 'facturacion', 'nucleo'])
  })
})
