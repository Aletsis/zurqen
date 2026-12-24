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

const SIN_PERSONA: Readonly<Record<RegistroDeBitacora['origen'], string>> = {
  Web: 'Sin persona',
  Consola: 'Consola del servidor',
  Tarea: 'Tarea automática de ZURQEN',
}

/** Quién hizo la acción: la persona, la consola del servidor, una tarea o alguien que ya no se ve en la empresa. */
export function quien(r: RegistroDeBitacora): string {
  if (r.usuario === null) return SIN_PERSONA[r.origen]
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

/** Inicios, cierres y bloqueos de sesión: no cambian datos, así que se resumen en una línea y no en "Ver el cambio". */
export const ACCIONES_DE_SESION: ReadonlySet<string> = new Set([
  'sesion.iniciada',
  'sesion.cerrada',
  'sesion.cuenta-bloqueada',
])

const METODOS_DE_INICIO: Readonly<Record<string, string>> = {
  Contrasena: 'Con contraseña',
  Autenticador: 'Con contraseña y código de la app',
  CodigoDeRecuperacion: 'Con contraseña y código de recuperación',
}

const MOTIVOS_DE_BLOQUEO: Readonly<Record<string, string>> = {
  Contrasena: 'Por contraseñas incorrectas',
  CodigoDelSegundoFactor: 'Por códigos del segundo factor incorrectos',
}

/** Lee un campo del "después"; si no es un objeto (null, texto, número) no tiene el campo. */
const campo = (despues: unknown, nombre: string): unknown => (Object(despues) as Record<string, unknown>)[nombre]

/**
 * Cómo fue el inicio o por qué se bloqueó la cuenta, para la línea del registro; null en las demás acciones o si el
 * registro no trae lo que se espera (así un cambio del backend no muestra textos a medias).
 */
export function detalleDeSesion(r: RegistroDeBitacora): string | null {
  if (r.accion === 'sesion.iniciada') {
    const metodo = METODOS_DE_INICIO[String(campo(r.despues, 'metodo'))]
    const restantes = campo(r.despues, 'codigosDeRecuperacionRestantes')
    if (!metodo) return null
    return typeof restantes === 'number' ? `${metodo} (le quedan ${restantes})` : metodo
  }
  if (r.accion === 'sesion.cuenta-bloqueada') {
    const motivo = MOTIVOS_DE_BLOQUEO[String(campo(r.despues, 'motivo'))]
    const hasta = campo(r.despues, 'bloqueadaHasta')
    if (!motivo || typeof hasta !== 'string') return null
    return `${motivo}, hasta el ${formatearFecha(hasta)}`
  }
  return null
}
