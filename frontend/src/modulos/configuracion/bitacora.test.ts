import { describe, expect, it } from 'vitest'
import type { RegistroDeBitacora } from './api.ts'
import { SIN_FILTROS, aFiltro, formatearFecha, quien, sobreQuien } from './bitacora.ts'
import { nombreDeAccion } from './textos.ts'

const registro = (cambios: Partial<RegistroDeBitacora> = {}): RegistroDeBitacora => ({
  id: 'r1',
  fecha: '2026-12-16T18:30:00Z',
  usuario: { id: 'u1', nombre: 'Ana López', correo: 'ana@empresa.mx' },
  personaAfectada: { id: 'u1', nombre: 'Ana López', correo: 'ana@empresa.mx' },
  origen: 'Web',
  accion: 'sesion.iniciada',
  entidad: 'usuario',
  entidadId: 'u1',
  antes: null,
  despues: null,
  ip: '203.0.113.7',
  ...cambios,
})

describe('bitácora (RF-NUC-05)', () => {
  it('sin filtros no manda nada', () => {
    expect(aFiltro(SIN_FILTROS)).toEqual({ usuario: undefined, accion: undefined, desde: undefined, hasta: undefined })
  })

  it('manda días completos en la hora local: hasta incluye ese día', () => {
    expect(aFiltro({ usuario: 'u2', accion: 'usuario.creado', desde: '2026-12-01', hasta: '2026-12-31' })).toEqual({
      usuario: 'u2',
      accion: 'usuario.creado',
      desde: new Date(2026, 11, 1).toISOString(),
      hasta: new Date(2027, 0, 1).toISOString(),
    })
  })

  it('formatea la fecha en español de México y en la hora local', () => {
    expect(formatearFecha('2026-12-16T18:30:05Z')).toBe(
      new Date('2026-12-16T18:30:05Z').toLocaleString('es-MX', { dateStyle: 'medium', timeStyle: 'medium' }),
    )
  })

  it('dice quién hizo la acción', () => {
    expect(quien(registro())).toBe('Ana López (ana@empresa.mx)')
    expect(quien(registro({ usuario: null, origen: 'Consola' }))).toBe('Consola del servidor')
    expect(quien(registro({ usuario: null }))).toBe('Sin persona')
    expect(quien(registro({ usuario: { id: 'u9', nombre: null, correo: null } }))).toBe(
      'Persona que ya no está en la empresa',
    )
  })

  it('dice sobre quién fue la acción solo si fue sobre otra persona', () => {
    const beto = { id: 'u2', nombre: 'Beto Ruiz', correo: 'beto@empresa.mx' }
    expect(sobreQuien(registro({ personaAfectada: beto }))).toBe('Sobre Beto Ruiz (beto@empresa.mx)')
    expect(sobreQuien(registro({ usuario: null, origen: 'Consola', personaAfectada: beto }))).toBe(
      'Sobre Beto Ruiz (beto@empresa.mx)',
    )
    expect(sobreQuien(registro({ personaAfectada: { id: 'u9', nombre: null, correo: null } }))).toBe(
      'Sobre una persona que ya no está en la empresa',
    )
    expect(sobreQuien(registro())).toBeNull()
    expect(sobreQuien(registro({ entidad: 'serie', entidadId: 's1', personaAfectada: null }))).toBeNull()
  })

  it.each([
    ['sesion.iniciada', 'Inicio de sesión'],
    ['sesion.cerrada', 'Cierre de sesión'],
    ['sesion.cuenta-bloqueada', 'Cuenta bloqueada'],
    ['segundo-factor.activacion-iniciada', 'Activación del segundo factor iniciada'],
    ['segundo-factor.activado', 'Segundo factor activado'],
    ['segundo-factor.restablecido', 'Segundo factor restablecido'],
    ['permisos.cambiados', 'Permisos cambiados'],
    ['usuario.creado', 'Persona dada de alta'],
    ['usuario.funciones-cambiadas', 'Funciones cambiadas'],
    ['usuario.desactivado', 'Persona desactivada'],
    ['usuario.contrasena-restablecida', 'Contraseña restablecida'],
    ['usuario.contrasena-cambiada', 'Contraseña cambiada'],
    ['empresa.creada', 'Empresa dada de alta'],
    ['serie.creada', 'Serie de folios creada'],
  ])('nombra la acción %s como "%s"', (accion, nombre) => {
    expect(nombreDeAccion(accion)).toBe(nombre)
  })

  it('una acción desconocida se muestra con su clave', () => {
    expect(nombreDeAccion('csd.cargado')).toBe('csd.cargado')
  })
})
