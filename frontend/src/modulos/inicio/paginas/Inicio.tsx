import { Link } from 'react-router-dom'
import AvisoDeCertificados from '../../../compartido/certificados/AvisoDeCertificados.tsx'
import type { DefinicionDeModulo } from '../../../compartido/modulos/definicion.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'

/** Lo primero que se ve al entrar: qué hay que atender y a dónde puede ir cada quien. */
export default function Inicio({ modulos }: { modulos: readonly DefinicionDeModulo[] }) {
  const { estado } = useSesion()
  if (estado.tipo !== 'con-sesion') return null
  const { usuario, empresa } = estado.sesion

  return (
    <>
      <h1>Inicio</h1>
      <p className="subtitle">
        Hola, {usuario.nombre}. Estás trabajando en {empresa.razonSocial}.
      </p>
      <AvisoDeCertificados />
      {modulos.length === 0 ? (
        <p>Tus funciones todavía no te dan acceso a ningún módulo. Pídelo a alguien de Dirección.</p>
      ) : (
        <ul className="accesos" aria-label="Tus módulos">
          {modulos.map(({ ruta, nombre, descripcion, contador: Contador }) => (
            <li key={ruta} className="card">
              <h2>
                <Link to={ruta}>{nombre}</Link>
                {Contador && <Contador />}
              </h2>
              <p>{descripcion}</p>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
