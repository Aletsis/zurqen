import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { type ReactNode, useState } from 'react'
import { ApiError } from '../api/errores.ts'

const REINTENTOS = 2

/**
 * Solo se reintenta lo que puede ser pasajero: sin respuesta o un 5xx. Un 4xx daría lo mismo. Al volver a la ventana no se
 * recarga, para no cambiar datos bajo un formulario a medio llenar.
 */
const crearCliente = () =>
  new QueryClient({
    defaultOptions: {
      queries: {
        retry: (fallas, error) => fallas < REINTENTOS && !(error instanceof ApiError && error.status < 500),
        refetchOnWindowFocus: false,
      },
    },
  })

/**
 * Consultas a la API con TanStack Query (S2, D7). Cada proveedor tiene su propia memoria: se monta con la sesión y se
 * desmonta con ella, así lo que leyó una persona o una empresa nunca se le muestra a otra.
 */
export default function ProveedorDeConsultas({ children }: { children: ReactNode }) {
  const [cliente] = useState(crearCliente)
  return <QueryClientProvider client={cliente}>{children}</QueryClientProvider>
}
