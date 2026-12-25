import { type ReactNode, useState } from 'react'
import { RouterProvider, createMemoryRouter } from 'react-router-dom'

/** Como `MemoryRouter`, pero con lo que solo da el enrutador de la aplicación: preguntar antes de salir de una página. */
export function RutasEnMemoria({ ruta, children }: { ruta: string; children: ReactNode }) {
  const [enrutador] = useState(() => createMemoryRouter([{ path: '*', element: children }], { initialEntries: [ruta] }))
  return <RouterProvider router={enrutador} />
}
