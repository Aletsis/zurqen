import { vi } from 'vitest'
import type { Sesion } from '../compartido/sesion/api.ts'
import { type ContextoDeSesion, type EstadoDeSesion } from '../compartido/sesion/contexto.ts'

export const sesionDePrueba = (cambios: Partial<Sesion> = {}): Sesion => ({
  usuario: { id: 'u1', correo: 'ana@empresa.mx', nombre: 'Ana López' },
  empresa: { id: 'e1', rfc: 'ABC010101AB1', razonSocial: 'ABC SA DE CV', numeroDeEmpleadoObligatorio: false },
  funciones: [{ id: '01a27fb5-0000-7000-8000-000000000003', nombre: 'Dirección' }],
  permisos: [
    'ConfigurarEmpresa',
    'ConfigurarCertificados',
    'AdministrarModulos',
    'AdministrarUsuarios',
    'EditarDatosDePersonas',
    'ConfigurarPermisos',
    'VerBitacora',
    'AdministrarSeries',
    'VerFacturas',
    'Timbrar',
    'Cancelar',
    'ConfigurarPac',
    'ConfigurarTextosDelPdf',
  ],
  modulos: ['nucleo'],
  debeCambiarContrasena: false,
  segundoFactor: { activo: true, obligatorio: true, debeActivar: false, codigosDeRecuperacionRestantes: 10 },
  ...cambios,
})

export const conSesion = (cambios: Partial<Sesion> = {}): EstadoDeSesion => ({
  tipo: 'con-sesion',
  sesion: sesionDePrueba(cambios),
})

/** Contexto de sesión falso: el estado que se indique y funciones espía. */
export function contextoFalso(estado: EstadoDeSesion, cambios: Partial<ContextoDeSesion> = {}): ContextoDeSesion {
  return {
    estado,
    iniciar: vi.fn().mockResolvedValue(undefined),
    verificar: vi.fn().mockResolvedValue(undefined),
    recuperar: vi.fn().mockResolvedValue(undefined),
    cerrar: vi.fn().mockResolvedValue(undefined),
    cambiarContrasena: vi.fn().mockResolvedValue(undefined),
    recargar: vi.fn().mockResolvedValue(undefined),
    ...cambios,
  }
}
