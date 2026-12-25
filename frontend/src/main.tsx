import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider, createBrowserRouter } from 'react-router-dom'
import './index.css'
import App from './App.tsx'

// Las rutas las define App; este enrutador permite preguntar antes de salir de una página con cambios (SalirSinGuardar).
const enrutador = createBrowserRouter([
  { path: '*', element: <App />, errorElement: <p className="cargando">Algo falló en esta pantalla. Vuelve a cargar la página.</p> },
])

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <RouterProvider router={enrutador} />
  </StrictMode>,
)
