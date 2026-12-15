type Props = {
  nombre: string
  fase: number
  descripcion: string
}

export default function ModuloPendiente({ nombre, fase, descripcion }: Props) {
  return (
    <>
      <h1>{nombre}</h1>
      <p className="subtitle">{descripcion}</p>
      <div className="card">Este módulo se construye en la fase {fase} del roadmap.</div>
    </>
  )
}
