import { Navigate, Route, Routes } from 'react-router-dom'
import ModuloPendiente from './compartido/componentes/ModuloPendiente.tsx'
import Navegacion from './compartido/componentes/Navegacion.tsx'
import { modulos } from './modulos/index.ts'
import Inicio from './modulos/inicio/paginas/Inicio.tsx'

export default function App() {
  return (
    <div className="app">
      <Navegacion modulos={modulos} />
      <main className="content">
        <Routes>
          <Route path="/" element={<Inicio />} />
          {modulos.map(({ pagina: Pagina, ...m }) => (
            <Route key={m.ruta} path={`${m.ruta}/*`} element={Pagina ? <Pagina /> : <ModuloPendiente {...m} />} />
          ))}
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
    </div>
  )
}
