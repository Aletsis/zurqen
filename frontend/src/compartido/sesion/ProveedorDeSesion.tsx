import { type ReactNode, useCallback, useEffect, useMemo, useState } from 'react'
import { escucharSesionVencida } from '../api/cliente.ts'
import { type Sesion, cambiarContrasena, cerrarSesion, iniciarSesion, obtenerSesion } from './api.ts'
import { type ContextoDeSesion, type EstadoDeSesion, SesionContexto } from './contexto.ts'

const SIN_SESION: EstadoDeSesion = { tipo: 'sin-sesion', vencida: false }

const estadoDe = (sesion: Sesion | null): EstadoDeSesion => (sesion ? { tipo: 'con-sesion', sesion } : SIN_SESION)

/** Carga la sesión al abrir la aplicación y la comparte con todas las pantallas (RF-NUC-01). */
export default function ProveedorDeSesion({ children }: { children: ReactNode }) {
  const [estado, setEstado] = useState<EstadoDeSesion>({ tipo: 'cargando' })

  const cargar = useCallback(async () => setEstado(estadoDe(await obtenerSesion())), [])

  useEffect(() => {
    const ctrl = new AbortController()
    obtenerSesion(ctrl.signal).then(
      (sesion) => setEstado(estadoDe(sesion)),
      // Si la API no responde, se muestra el inicio de sesión: ahí se verá el error al intentar entrar.
      () => {
        if (!ctrl.signal.aborted) setEstado(SIN_SESION)
      },
    )
    return () => ctrl.abort()
  }, [])

  useEffect(
    () =>
      escucharSesionVencida(() =>
        setEstado((actual) => (actual.tipo === 'con-sesion' ? { tipo: 'sin-sesion', vencida: true } : actual)),
      ),
    [],
  )

  const valor = useMemo<ContextoDeSesion>(
    () => ({
      estado,
      iniciar: async (correo, contrasena) => {
        await iniciarSesion(correo, contrasena)
        await cargar()
      },
      cerrar: async () => {
        await cerrarSesion()
        setEstado(SIN_SESION)
      },
      cambiarContrasena: async (actual, nueva) => {
        await cambiarContrasena(actual, nueva)
        await cargar()
      },
    }),
    [estado, cargar],
  )

  return <SesionContexto value={valor}>{children}</SesionContexto>
}
