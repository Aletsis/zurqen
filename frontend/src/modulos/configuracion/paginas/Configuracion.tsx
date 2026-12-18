import type { ComponentType, ReactNode } from 'react'
import { Link, Navigate, Route, Routes } from 'react-router-dom'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { type Permiso, tieneAlguno } from '../../../compartido/sesion/permisos.ts'
import { CONFIGURACION } from '../textos.ts'
import Bitacora from './Bitacora.tsx'
import Certificados from './Certificados.tsx'
import Empresa from './Empresa.tsx'
import FuncionesYPermisos from './FuncionesYPermisos.tsx'
import Modulos from './Modulos.tsx'
import Series from './Series.tsx'
import Sucursales from './Sucursales.tsx'
import Usuarios from './Usuarios.tsx'

type Seccion = {
  ruta: string
  nombre: string
  descripcion: string
  permisos: readonly Permiso[]
  pagina: ComponentType
}

const SECCIONES: readonly Seccion[] = [
  {
    ruta: 'empresa',
    nombre: 'Empresa',
    descripcion: 'Datos fiscales como en la constancia, logotipo y ajustes de la empresa.',
    permisos: ['ConfigurarEmpresa'],
    pagina: Empresa,
  },
  {
    ruta: 'sucursales',
    nombre: 'Sucursales',
    descripcion: 'Desde dónde opera la empresa y el código postal de expedición de cada lugar.',
    permisos: ['ConfigurarEmpresa'],
    pagina: Sucursales,
  },
  {
    ruta: 'series',
    nombre: 'Series de folios',
    descripcion: 'Cómo se numeran las cotizaciones, facturas, notas de crédito y pagos de cada sucursal.',
    permisos: ['AdministrarSeries'],
    pagina: Series,
  },
  {
    ruta: 'certificados',
    nombre: 'CSD y e.firma',
    descripcion: 'Los certificados del SAT con los que la empresa factura y descarga sus comprobantes.',
    permisos: ['ConfigurarCertificados'],
    pagina: Certificados,
  },
  {
    ruta: 'usuarios',
    nombre: 'Usuarios',
    descripcion: 'Quién entra a la empresa, sus datos, con qué funciones, y sus contraseñas temporales.',
    permisos: ['AdministrarUsuarios', 'EditarDatosDePersonas'],
    pagina: Usuarios,
  },
  {
    ruta: 'permisos',
    nombre: 'Funciones y permisos',
    descripcion: 'Qué puede hacer cada función en la empresa y a cuáles se exige segundo factor.',
    permisos: ['ConfigurarPermisos'],
    pagina: FuncionesYPermisos,
  },
  {
    ruta: 'modulos',
    nombre: 'Módulos',
    descripcion: 'Qué módulos usa la empresa: actívalos o desactívalos sin perder datos.',
    permisos: ['AdministrarModulos'],
    pagina: Modulos,
  },
  {
    ruta: 'bitacora',
    nombre: 'Bitácora',
    descripcion: 'Quién hizo qué y cuándo: cada entrada, salida y cambio de datos de la empresa.',
    permisos: ['VerBitacora'],
    pagina: Bitacora,
  },
]

/** Solo muestra la sección a quien tiene su permiso; a los demás los regresa al inicio de Configuración. */
function ConPermiso({ permisos, children }: { permisos: readonly Permiso[]; children: ReactNode }) {
  const { estado } = useSesion()
  const puede = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, permisos)
  return puede ? children : <Navigate to={CONFIGURACION.ruta} replace />
}

function Secciones() {
  const { estado } = useSesion()
  const visibles = SECCIONES.filter((s) => estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, s.permisos))

  return (
    <>
      <h1>{CONFIGURACION.nombre}</h1>
      <p className="subtitle">{CONFIGURACION.descripcion}</p>
      <ul className="secciones">
        {visibles.map((s) => (
          <li key={s.ruta} className="card">
            <Link to={s.ruta}>{s.nombre}</Link>
            <p>{s.descripcion}</p>
          </li>
        ))}
      </ul>
    </>
  )
}

/** Configuración (RF-NUC-03): cada sección tiene su ruta y exige su permiso. */
export default function Configuracion() {
  return (
    <Routes>
      <Route index element={<Secciones />} />
      {SECCIONES.map(({ ruta, permisos, pagina: Pagina }) => (
        <Route
          key={ruta}
          path={ruta}
          element={
            <ConPermiso permisos={permisos}>
              <Pagina />
            </ConPermiso>
          }
        />
      ))}
      <Route path="*" element={<Navigate to={CONFIGURACION.ruta} replace />} />
    </Routes>
  )
}
