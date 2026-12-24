import { describe, expect, it } from 'vitest'
import type { RegistroDeBitacora } from './api.ts'
import { ACCIONES_DE_SESION, SIN_FILTROS, aFiltro, detalleDeSesion, formatearFecha, quien, sobreQuien } from './bitacora.ts'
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
    expect(quien(registro({ usuario: null, origen: 'Tarea' }))).toBe('Tarea automática de ZURQEN')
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
    [{ metodo: 'Contrasena' }, 'Con contraseña'],
    [{ metodo: 'Autenticador' }, 'Con contraseña y código de la app'],
    [{ metodo: 'CodigoDeRecuperacion', codigosDeRecuperacionRestantes: 9 }, 'Con contraseña y código de recuperación (le quedan 9)'],
    [{ metodo: 'CodigoDeRecuperacion', codigosDeRecuperacionRestantes: 0 }, 'Con contraseña y código de recuperación (le quedan 0)'],
    [{ metodo: 'Autenticador', codigosDeRecuperacionRestantes: null }, 'Con contraseña y código de la app'],
    [{ metodo: 'Otro' }, null],
    [null, null],
    ['Autenticador', null],
  ])('el inicio de sesión con %j se lee "%s"', (despues, texto) => {
    expect(detalleDeSesion(registro({ despues }))).toBe(texto)
  })

  it('el bloqueo dice el motivo y hasta cuándo', () => {
    const hasta = '2026-12-17T00:40:26Z'
    const bloqueo = (despues: unknown) => registro({ accion: 'sesion.cuenta-bloqueada', despues })

    expect(detalleDeSesion(bloqueo({ motivo: 'Contrasena', bloqueadaHasta: hasta }))).toBe(
      `Por contraseñas incorrectas, hasta el ${formatearFecha(hasta)}`,
    )
    expect(detalleDeSesion(bloqueo({ motivo: 'CodigoDelSegundoFactor', bloqueadaHasta: hasta }))).toBe(
      `Por códigos del segundo factor incorrectos, hasta el ${formatearFecha(hasta)}`,
    )
    expect(detalleDeSesion(bloqueo({ motivo: 'Otro', bloqueadaHasta: hasta }))).toBeNull()
    expect(detalleDeSesion(bloqueo({ motivo: 'Contrasena' }))).toBeNull()
    expect(detalleDeSesion(bloqueo({ motivo: 'Contrasena', bloqueadaHasta: 5 }))).toBeNull()
  })

  it('las demás acciones no tienen detalle de sesión, y solo las de sesión se resumen', () => {
    expect(detalleDeSesion(registro({ accion: 'sesion.cerrada', despues: { metodo: 'Autenticador' } }))).toBeNull()
    expect(detalleDeSesion(registro({ accion: 'usuario.creado', despues: { metodo: 'Autenticador' } }))).toBeNull()
    const pareceBloqueo = { motivo: 'Contrasena', bloqueadaHasta: '2026-12-17T00:40:26Z' }
    expect(detalleDeSesion(registro({ accion: 'usuario.desactivado', despues: pareceBloqueo }))).toBeNull()
    expect([...ACCIONES_DE_SESION]).toEqual(['sesion.iniciada', 'sesion.cerrada', 'sesion.cuenta-bloqueada'])
  })

  it.each([
    ['sesion.iniciada', 'Inicio de sesión'],
    ['sesion.cerrada', 'Cierre de sesión'],
    ['sesion.cuenta-bloqueada', 'Cuenta bloqueada'],
    ['segundo-factor.activacion-iniciada', 'Activación del segundo factor iniciada'],
    ['segundo-factor.activado', 'Segundo factor activado'],
    ['segundo-factor.restablecido', 'Segundo factor restablecido'],
    ['permisos.cambiados', 'Permisos cambiados'],
    ['funcion.creada', 'Función agregada'],
    ['funcion.renombrada', 'Función renombrada'],
    ['funcion.eliminada', 'Función eliminada'],
    ['producto.precio-cambiado', 'Precio del producto o servicio cambiado'],
    ['usuario.creado', 'Persona dada de alta'],
    ['usuario.funciones-cambiadas', 'Funciones cambiadas'],
    ['usuario.desactivado', 'Persona desactivada'],
    ['usuario.contrasena-restablecida', 'Contraseña restablecida'],
    ['usuario.contrasena-cambiada', 'Contraseña cambiada'],
    ['empresa.creada', 'Empresa dada de alta'],
    ['serie.creada', 'Serie de folios creada'],
    ['serie.editada', 'Prefijo de la serie cambiado'],
    ['serie.activada', 'Serie de folios activada'],
    ['serie.desactivada', 'Serie de folios desactivada'],
    ['serie.predeterminada-elegida', 'Serie predeterminada cambiada'],
    ['modulo.activado', 'Módulo activado'],
    ['modulo.desactivado', 'Módulo desactivado'],
    ['direccion_de_cliente.creada', 'Dirección de cliente agregada'],
    ['direccion_de_cliente.editada', 'Dirección de cliente cambiada'],
    ['direccion_de_cliente.predeterminada', 'Dirección predeterminada de cliente cambiada'],
    ['direccion_de_cliente.desactivada', 'Dirección de cliente dada de baja'],
    ['producto.creado', 'Producto o servicio dado de alta'],
    ['producto.editado', 'Datos del producto o servicio cambiados'],
    ['producto.desactivado', 'Producto o servicio dado de baja'],
  ])('nombra la acción %s como "%s"', (accion, nombre) => {
    expect(nombreDeAccion(accion)).toBe(nombre)
  })

  it('una acción desconocida se muestra con su clave', () => {
    expect(nombreDeAccion('csd.cargado')).toBe('csd.cargado')
  })
})
