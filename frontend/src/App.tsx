import { useEffect, useRef } from 'react'
import { Navigate, Outlet, Route, Routes, useLocation } from 'react-router-dom'
import ModuloPendiente from './compartido/componentes/ModuloPendiente.tsx'
import Navegacion from './compartido/componentes/Navegacion.tsx'
import ActivarSegundoFactor from './compartido/sesion/ActivarSegundoFactor.tsx'
import CambiarContrasena from './compartido/sesion/CambiarContrasena.tsx'
import IniciarSesion from './compartido/sesion/IniciarSesion.tsx'
import MenuDeUsuario from './compartido/sesion/MenuDeUsuario.tsx'
import ProveedorDeSesion from './compartido/sesion/ProveedorDeSesion.tsx'
import { useSesion } from './compartido/sesion/contexto.ts'
import { tieneAlguno } from './compartido/sesion/permisos.ts'
import RutaProtegida, {
  RUTA_CAMBIAR_CONTRASENA,
  RUTA_INICIAR_SESION,
  RUTA_SEGUNDO_FACTOR,
} from './compartido/sesion/RutaProtegida.tsx'
import { modulos } from './modulos/index.ts'
import Inicio from './modulos/inicio/paginas/Inicio.tsx'

/**
 * Menú lateral y contenido: todo lo que se ve con una sesión. El menú oculta los módulos para los que la persona no
 * tiene permiso (RF-NUC-03). Cada cambio de página vuelve a leer la sesión, así un cambio de permisos o un segundo
 * factor que se volvió obligatorio aplica en el siguiente clic.
 */
function Principal() {
  const { estado, recargar } = useSesion()
  const { pathname } = useLocation()
  const primera = useRef(true)

  useEffect(() => {
    if (primera.current) {
      primera.current = false
      return
    }
    // Si falla, la pantalla sigue igual: la siguiente petición a la API dirá si la sesión venció.
    recargar().catch(() => {})
  }, [pathname, recargar])

  const visibles = estado.tipo === 'con-sesion' ? modulos.filter((m) => tieneAlguno(estado.sesion, m.permisos)) : []

  return (
    <div className="app">
      <Navegacion modulos={visibles} pie={<MenuDeUsuario />} />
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
