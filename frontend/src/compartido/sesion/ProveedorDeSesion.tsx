import { type ReactNode, useCallback, useEffect, useMemo, useState } from 'react'
import { escucharSesionVencida } from '../api/cliente.ts'
import {
  type Sesion,
  cambiarContrasena,
  cerrarSesion,
  iniciarSesion,
  obtenerSesion,
  usarCodigoDeRecuperacion,
  verificarSegundoFactor,
} from './api.ts'
import { type ContextoDeSesion, type EstadoDeSesion, SesionContexto } from './contexto.ts'

const SIN_SESION: EstadoDeSesion = { tipo: 'sin-sesion', vencida: false }

const estadoDe = (sesion: Sesion | null): EstadoDeSesion => (sesion ? { tipo: 'con-sesion', sesion } : SIN_SESION)

/** Carga la sesión al abrir la aplicación y la comparte con todas las pantallas (RF-NUC-01, RF-NUC-02). */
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
        const { requiereSegundoFactor } = await iniciarSesion(correo, contrasena)
        if (requiereSegundoFactor) setEstado({ tipo: 'segundo-factor' })
        else await cargar()
      },
      verificar: async (codigo) => {
        await verificarSegundoFactor(codigo)
        await cargar()
      },
      recuperar: async (codigo) => {
        await usarCodigoDeRecuperacion(codigo)
        await cargar()
      },
      cerrar: async () => {
        await cerrarSesion()
        setEstado({ tipo: 'sin-sesion', vencida: false, cerrada: true })
      },
      cambiarContrasena: async (actual, nueva) => {
        await cambiarContrasena(actual, nueva)
        await cargar()
      },
      recargar: cargar,
    }),
    [estado, cargar],
  )

  return <SesionContexto value={valor}>{children}</SesionContexto>
}
