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
  version: 'V1',
  sprints: 'S2',
  pagina,
}
const facturas: DefinicionDeModulo = { ...ventas, clave: 'facturas', ruta: '/facturas', permisos: ['VerFacturas'] }
const libros: DefinicionDeModulo = { ...ventas, clave: 'libros', ruta: '/libros', pagina: undefined }

describe('módulos de la empresa (RF-NUC-13)', () => {
  it('uno con página está activo solo si la sesión lo incluye', () => {
    expect(estaActivo(sesionDePrueba({ modulos: ['nucleo', 'ventas'] }), ventas)).toBe(true)
    expect(estaActivo(sesionDePrueba({ modulos: ['nucleo'] }), ventas)).toBe(false)
  })

  it('uno sin página todavía es un aviso y no depende de la empresa', () => {
    expect(estaActivo(sesionDePrueba({ modulos: [] }), libros)).toBe(true)
  })

  it('el menú pide que esté activo y que la persona tenga alguno de sus permisos', () => {
    const modulos = [ventas, facturas, libros]

    expect(modulosDelMenu(sesionDePrueba({ modulos: ['ventas', 'facturas'] }), modulos)).toEqual(modulos)
    expect(modulosDelMenu(sesionDePrueba({ modulos: ['facturas'], permisos: [] }), modulos)).toEqual([libros])
  })
})
