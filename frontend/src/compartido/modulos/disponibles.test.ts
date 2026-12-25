import { describe, expect, it } from 'vitest'
import { sesionDePrueba } from '../../pruebas/sesion.ts'
import type { DefinicionDeModulo } from './definicion.ts'
import { estaActivo, modulosDelMenu } from './disponibles.ts'

const pagina = () => null
const ventas: DefinicionDeModulo = {
  clave: 'ventas',
  ruta: '/ventas',
  nombre: 'Ventas',
  descripcion: '',
  pagina,
}
const facturas: DefinicionDeModulo = { ...ventas, clave: 'facturas', ruta: '/facturas', permisos: ['VerFacturas'] }
const libros: DefinicionDeModulo = { ...ventas, clave: 'libros', ruta: '/libros' }

describe('módulos de la empresa (RF-NUC-13)', () => {
  it('está activo solo si la sesión lo incluye', () => {
    expect(estaActivo(sesionDePrueba({ modulos: ['nucleo', 'ventas'] }), ventas)).toBe(true)
    expect(estaActivo(sesionDePrueba({ modulos: ['nucleo'] }), ventas)).toBe(false)
  })

  it('el menú pide que esté activo y que la persona tenga alguno de sus permisos', () => {
    const modulos = [ventas, facturas, libros]

    expect(modulosDelMenu(sesionDePrueba({ modulos: ['ventas', 'facturas'] }), modulos)).toEqual([ventas, facturas])
    expect(modulosDelMenu(sesionDePrueba({ modulos: ['facturas', 'libros'], permisos: [] }), modulos)).toEqual([libros])
  })
})
