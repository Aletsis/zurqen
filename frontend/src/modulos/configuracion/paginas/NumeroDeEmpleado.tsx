import { useMutation } from '@tanstack/react-query'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { cambiarNumeroDeEmpleadoObligatorio } from '../api.ts'

/**
 * Configuración › Número de empleado obligatorio (RF-NUC-11). Al cambiarlo se recarga la sesión, que es de donde las
 * pantallas leen el ajuste.
 */
export default function NumeroDeEmpleado() {
  const { estado, recargar } = useSesion()
  const obligatorio = estado.tipo === 'con-sesion' && estado.sesion.empresa.numeroDeEmpleadoObligatorio
  const cambiar = useMutation({
    mutationFn: async (valor: boolean) => {
      await cambiarNumeroDeEmpleadoObligatorio(valor)
      await recargar()
    },
  })

  return (
    <>
      <h1>Número de empleado obligatorio</h1>
      <p className="subtitle">Decide si cada persona debe tener su número de empleado. El cambio queda en la bitácora.</p>
      <div className="card">
        <label className="permiso">
          <input
            type="checkbox"
            checked={obligatorio}
            disabled={cambiar.isPending}
            aria-describedby="ayuda-ajuste-numero"
            onChange={(e) => cambiar.mutate(e.target.checked)}
          />
          <span>El número de empleado es obligatorio</span>
        </label>
        <small id="ayuda-ajuste-numero" className="ayuda">
          Se pide al dar de alta y al editar a una persona. Quien aún no lo tiene puede seguir entrando.
        </small>
        {cambiar.error && (
          <p className="error" role="alert">
            {mensajeDeError(cambiar.error)}
          </p>
        )}
      </div>
    </>
  )
}
