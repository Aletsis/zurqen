import type { FiltroDeBitacora, RegistroDeBitacora } from './api.ts'

/** Lo que muestra y manda Configuración › Bitácora (RF-NUC-05; S1, PR 8), sin React para probarlo aparte. */

/** Lo que hay en el formulario: ids, claves y fechas `AAAA-MM-DD` tal como las da el campo; vacío no filtra. */
export type Formulario = { usuario: string; accion: string; desde: string; hasta: string }

export const SIN_FILTROS: Formulario = { usuario: '', accion: '', desde: '', hasta: '' }

/** Medianoche local del día indicado, más `dias`, en ISO 8601 (UTC). */
const inicioDelDia = (fecha: string, dias = 0) => {
  const [anio, mes, dia] = fecha.split('-').map(Number)
  return new Date(anio, mes - 1, dia + dias).toISOString()
}

/** La pantalla pide días completos: "hasta" incluye ese día, así que se manda la medianoche del siguiente. */
export function aFiltro(f: Formulario): FiltroDeBitacora {
  return {
    usuario: f.usuario || undefined,
    accion: f.accion || undefined,
    desde: f.desde ? inicioDelDia(f.desde) : undefined,
    hasta: f.hasta ? inicioDelDia(f.hasta, 1) : undefined,
  }
}

const FECHA = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'medium' })

export const formatearFecha = (iso: string) => FECHA.format(new Date(iso))

/** Quién hizo la acción: la persona, la consola del servidor o alguien que ya no se ve en la empresa. */
export function quien(r: RegistroDeBitacora): string {
  if (r.usuario === null) return r.origen === 'Consola' ? 'Consola del servidor' : 'Sin persona'
  if (r.usuario.nombre === null) return 'Persona que ya no está en la empresa'
  return `${r.usuario.nombre} (${r.usuario.correo})`
}

/**
 * Sobre quién fue la acción, si fue sobre otra persona (restablecer su segundo factor, darla de alta…); null si no fue
 * sobre una persona o si fue sobre quien la hizo.
 */
export function sobreQuien(r: RegistroDeBitacora): string | null {
  const afectada = r.personaAfectada
  if (afectada === null || afectada.id === r.usuario?.id) return null
  if (afectada.nombre === null) return 'Sobre una persona que ya no está en la empresa'
  return `Sobre ${afectada.nombre} (${afectada.correo})`
}
