import type { DefinicionDeModulo } from '../modulos/definicion.ts'

type Props = Pick<DefinicionDeModulo, 'nombre' | 'descripcion' | 'version' | 'sprints'>

export default function ModuloPendiente({ nombre, descripcion, version, sprints }: Props) {
  return (
    <>
      <h1>{nombre}</h1>
      <p className="subtitle">{descripcion}</p>
      <div className="card">
        Este módulo llega en la {version}, en los sprints {sprints}.
      </div>
    </>
  )
}
