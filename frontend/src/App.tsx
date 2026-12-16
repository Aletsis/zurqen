import { Navigate, Outlet, Route, Routes } from 'react-router-dom'
import ModuloPendiente from './compartido/componentes/ModuloPendiente.tsx'
import Navegacion from './compartido/componentes/Navegacion.tsx'
import ActivarSegundoFactor from './compartido/sesion/ActivarSegundoFactor.tsx'
import CambiarContrasena from './compartido/sesion/CambiarContrasena.tsx'
import IniciarSesion from './compartido/sesion/IniciarSesion.tsx'
import MenuDeUsuario from './compartido/sesion/MenuDeUsuario.tsx'
import ProveedorDeSesion from './compartido/sesion/ProveedorDeSesion.tsx'
import RutaProtegida, {
  RUTA_CAMBIAR_CONTRASENA,
  RUTA_INICIAR_SESION,
  RUTA_SEGUNDO_FACTOR,
} from './compartido/sesion/RutaProtegida.tsx'
import { modulos } from './modulos/index.ts'
import Inicio from './modulos/inicio/paginas/Inicio.tsx'

/** Menú lateral y contenido: todo lo que se ve con una sesión. */
function Principal() {
  return (
    <div className="app">
      <Navegacion modulos={modulos} pie={<MenuDeUsuario />} />
      <main className="content">
        <Outlet />
      </main>
    </div>
  )
}

export default function App() {
  return (
    <ProveedorDeSesion>
      <Routes>
        <Route path={RUTA_INICIAR_SESION} element={<IniciarSesion />} />
        <Route element={<RutaProtegida />}>
          <Route path={RUTA_CAMBIAR_CONTRASENA} element={<CambiarContrasena />} />
          <Route path={RUTA_SEGUNDO_FACTOR} element={<ActivarSegundoFactor />} />
          <Route element={<Principal />}>
            <Route path="/" element={<Inicio />} />
            {modulos.map(({ pagina: Pagina, ...m }) => (
              <Route key={m.ruta} path={`${m.ruta}/*`} element={Pagina ? <Pagina /> : <ModuloPendiente {...m} />} />
            ))}
            <Route path="*" element={<Navigate to="/" replace />} />
          </Route>
        </Route>
      </Routes>
    </ProveedorDeSesion>
  )
}
