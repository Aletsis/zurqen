import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { type CuentaDePac, type DatosDePac, type Pac, guardarPac, obtenerPac, probarPac } from '../api.ts'
import { FACTURAS } from '../consultas.ts'
import { ACCESOS, AMBIENTES, enDiaYHora } from '../textos.ts'

const CONSULTA = ['pac']
const CAMPOS = ['proveedor', 'ambiente', 'acceso', 'usuario', 'secreto'] as const

type Valores = {
  proveedor: string
  ambiente: CuentaDePac['ambiente']
  acceso: CuentaDePac['acceso']
  usuario: string
  secreto: string
}

type Resultado = { texto: string; mal: boolean }

/** RF-FAC-10: elegir el PAC y guardar sus credenciales, o solo comprobarlas. */
function Formulario({ pac, onGuardado }: { pac: Pac; onGuardado: (cuenta: CuentaDePac) => void }) {
  const { proveedores, cuenta } = pac
  const [ocupado, setOcupado] = useState<'guardar' | 'probar' | null>(null)
  const [resultado, setResultado] = useState<Resultado | null>(null)
  // Si el servidor ya no ofrece el que tenía, se propone el primero.
  const inicial = proveedores.find((p) => p.clave === cuenta?.proveedor) ?? proveedores[0]
  const form = useForm<Valores>({
    defaultValues: {
      proveedor: inicial.clave,
      ambiente: inicial.ambientes.find((a) => a === cuenta?.ambiente) ?? inicial.ambientes[0],
      acceso: inicial.formasDeAcceso.find((a) => a === cuenta?.acceso) ?? inicial.formasDeAcceso[0],
      usuario: cuenta?.usuario ?? '',
      secreto: '',
    },
  })
  const { register, setValue, setError, control } = form
  const { errors } = form.formState
  const valores = useWatch({ control }) as Valores
  const elegido = proveedores.find((p) => p.clave === valores.proveedor) ?? inicial
  const conUsuario = valores.acceso === 'UsuarioYContrasena'
  const mismaCuenta =
    cuenta !== null &&
    cuenta.proveedor === valores.proveedor &&
    cuenta.ambiente === valores.ambiente &&
    cuenta.acceso === valores.acceso &&
    (!conUsuario || cuenta.usuario === valores.usuario.trim())

  const enviar = (accion: 'guardar' | 'probar', hacer: (datos: DatosDePac) => Promise<Resultado>) =>
    form.handleSubmit(async (v) => {
      setOcupado(accion)
      setResultado(null)
      try {
        setResultado(await hacer({ ...v, usuario: conUsuario ? v.usuario : null }))
      } catch (e) {
        const texto = mostrarErrores(e, CAMPOS, setError)
        setResultado(texto === null ? null : { texto, mal: true })
      } finally {
        setOcupado(null)
      }
    })

  const guardar = enviar('guardar', async (datos) => {
    onGuardado(await guardarPac(datos))
    // La contraseña no debe quedarse en la página.
    setValue('secreto', '')
    return { texto: 'PAC guardado.', mal: false }
  })
  const probar = enviar('probar', async (datos) => {
    const problema = await probarPac(datos)
    return problema === null
      ? { texto: `${elegido.nombre} aceptó las credenciales.`, mal: false }
      : { texto: problema, mal: true }
  })

  return (
    <form className="formulario" aria-label="Cuenta del PAC" onSubmit={(e) => void guardar(e)}>
      <Campo etiqueta="PAC" error={errors.proveedor?.message}>
        {(c) => (
          <select
            {...c}
            {...register('proveedor', {
              onChange: (e) => {
                const nuevo = proveedores.find((p) => p.clave === e.target.value) ?? inicial
                setValue('ambiente', nuevo.ambientes[0])
                setValue('acceso', nuevo.formasDeAcceso[0])
              },
            })}
          >
            {proveedores.map((p) => (
              <option key={p.clave} value={p.clave}>
                {p.nombre}
              </option>
            ))}
          </select>
        )}
      </Campo>
      {elegido.sella && (
        <p className="nota">
          {elegido.nombre} pone el sello de tus facturas: usa una cuenta con el mismo RFC de la empresa y, en su portal, completa
          el perfil fiscal, sube el CSD y agrega el código postal de cada sucursal como lugar de expedición. ZURQEN agrega ahí tus
          series: no las uses para nada más.
        </p>
      )}
      <Campo etiqueta="Ambiente" error={errors.ambiente?.message}>
        {(c) => (
          <select {...c} {...register('ambiente')}>
            {elegido.ambientes.map((a) => (
              <option key={a} value={a}>
                {AMBIENTES[a]}
              </option>
            ))}
          </select>
        )}
      </Campo>
      <Campo etiqueta="Acceso" error={errors.acceso?.message}>
        {(c) => (
          <select {...c} {...register('acceso')}>
            {elegido.formasDeAcceso.map((a) => (
              <option key={a} value={a}>
                {ACCESOS[a]}
              </option>
            ))}
          </select>
        )}
      </Campo>
      {conUsuario && (
        <Campo etiqueta="Usuario" error={errors.usuario?.message}>
          {(c) => <input {...c} {...register('usuario')} required maxLength={200} autoComplete="off" />}
        </Campo>
      )}
      <Campo
        etiqueta={conUsuario ? 'Contraseña' : 'Token'}
        error={errors.secreto?.message}
        ayuda={mismaCuenta ? 'Déjalo vacío para conservar el guardado.' : 'De tu cuenta en el PAC, no de ZURQEN.'}
      >
        {(c) => (
          <input
            {...c}
            {...register('secreto')}
            type="password"
            // Como en el CSD: que el navegador no ponga la de ZURQEN.
            autoComplete="new-password"
            required={!mismaCuenta}
          />
        )}
      </Campo>
      {resultado && (
        <p className={resultado.mal ? 'error' : 'aviso'} role={resultado.mal ? 'alert' : 'status'}>
          {resultado.texto}
        </p>
      )}
      <div className="acciones">
        <button type="submit" className="boton" disabled={ocupado !== null}>
          {ocupado === 'guardar' ? 'Guardando…' : 'Guardar PAC'}
        </button>
        <button
          type="button"
          className="boton-secundario"
          disabled={ocupado !== null}
          onClick={(e) => {
            // Con las mismas revisiones del navegador que al guardar.
            if (e.currentTarget.form?.reportValidity()) void probar()
          }}
        >
          {ocupado === 'probar' ? 'Probando…' : 'Probar conexión'}
        </button>
      </div>
    </form>
  )
}

/** Configuración › PAC (RF-FAC-10): es de Facturación y se abre desde Configuración, junto al CSD y las series. */
export default function ConfiguracionDelPac() {
  const consultas = useQueryClient()
  const { data, error } = useQuery({ queryKey: CONSULTA, queryFn: ({ signal }) => obtenerPac(signal) })

  return (
    <>
      <h1>PAC</h1>
      <p className="subtitle">
        El proveedor que certifica tus facturas ante el SAT. Contrátalo directamente con él: aquí solo se guarda con qué
        cuenta entrar.
      </p>
      {error && (
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      )}
      {data ? (
        <section className="card">
          {data.cuenta?.pausa && (
            <p className="error">
              El timbrado está detenido desde el {enDiaYHora(data.cuenta.pausa.desde)}: {data.cuenta.pausa.motivo} Al guardar
              otras credenciales se reanuda.
            </p>
          )}
          {!data.cuenta && <p>La empresa todavía no tiene PAC: hace falta para timbrar.</p>}
          {data.proveedores.length === 0 ? (
            <p>Este servidor todavía no ofrece ningún PAC.</p>
          ) : (
            <Formulario
              pac={data}
              onGuardado={(cuenta) => {
                consultas.setQueryData<Pac>(CONSULTA, (previo) => previo && { ...previo, cuenta })
                void consultas.invalidateQueries({ queryKey: FACTURAS })
              }}
            />
          )}
          <p className="nota">
            Las credenciales se guardan cifradas y no se vuelven a mostrar. Lo que ya estaba por timbrar termina con el PAC que
            tenía. Cada cambio queda en la bitácora.
          </p>
        </section>
      ) : (
        !error && (
          <p className="cargando" role="status">
            Cargando el PAC…
          </p>
        )
      )}
    </>
  )
}
