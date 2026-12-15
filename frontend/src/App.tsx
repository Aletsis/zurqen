import { NavLink, Navigate, Route, Routes } from 'react-router-dom'
import Inicio from './pages/Inicio.tsx'
import ModuloPendiente from './pages/ModuloPendiente.tsx'

const modulos = [
  { ruta: '/clientes', nombre: 'Clientes', fase: 1, descripcion: 'Clientes, contactos y oportunidades.' },
  { ruta: '/cotizaciones', nombre: 'Cotizaciones', fase: 1, descripcion: 'Cotizaciones con versiones, PDF y envío por correo.' },
  { ruta: '/facturas', nombre: 'Facturas', fase: 2, descripcion: 'CFDI 4.0: ingreso, egreso y complemento de pagos.' },
  { ruta: '/contabilidad', nombre: 'Contabilidad', fase: 3, descripcion: 'Catálogo de cuentas, pólizas y reportes SAT.' },
]

export default function App() {
  return (
    <div className="app">
      <nav className="sidebar" aria-label="Módulos">
        <div className="brand">ZURQEN</div>
        <NavLink to="/" end className="nav-link">
          Inicio
        </NavLink>
        {modulos.map((m) => (
          <NavLink key={m.ruta} to={m.ruta} className="nav-link">
            {m.nombre}
          </NavLink>
        ))}
      </nav>
      <main className="content">
        <Routes>
          <Route path="/" element={<Inicio />} />
          {modulos.map((m) => (
            <Route
              key={m.ruta}
              path={m.ruta}
              element={<ModuloPendiente nombre={m.nombre} fase={m.fase} descripcion={m.descripcion} />}
            />
          ))}
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
    </div>
  )
}
