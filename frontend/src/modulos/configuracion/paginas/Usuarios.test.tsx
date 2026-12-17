import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import type { ContextoDeSesion, EstadoDeSesion } from '../../../compartido/sesion/contexto.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { FUNCIONES } from '../../../pruebas/permisos.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type FuncionAsignable,
  type UsuarioDeEmpresa,
  cambiarNumeroDeEmpleadoObligatorio,
  crearUsuario,
  desactivarUsuario,
  editarUsuario,
  listarFuncionesAsignables,
  listarUsuarios,
  restablecerContrasena,
  restablecerSegundoFactor,
} from '../api.ts'
import Usuarios from './Usuarios.tsx'

vi.mock('../api.ts', () => ({
  listarUsuarios: vi.fn(),
  listarFuncionesAsignables: vi.fn(),
  crearUsuario: vi.fn(),
  editarUsuario: vi.fn(),
  cambiarNumeroDeEmpleadoObligatorio: vi.fn(),
  desactivarUsuario: vi.fn(),
  restablecerContrasena: vi.fn(),
  restablecerSegundoFactor: vi.fn(),
}))

const listar = vi.mocked(listarUsuarios)
const funcionesAsignables = vi.mocked(listarFuncionesAsignables)
const crear = vi.mocked(crearUsuario)
const editar = vi.mocked(editarUsuario)
const cambiarAjuste = vi.mocked(cambiarNumeroDeEmpleadoObligatorio)
const desactivarApi = vi.mocked(desactivarUsuario)
const restablecer = vi.mocked(restablecerContrasena)
const quitarSegundoFactor = vi.mocked(restablecerSegundoFactor)

const FUNCIONES_ASIGNABLES: FuncionAsignable[] = [
  { ...FUNCIONES.Ventas, esDireccion: false },
  { ...FUNCIONES.Administracion, esDireccion: false },
  { ...FUNCIONES.Direccion, esDireccion: true },
]

const persona = (cambios: Partial<UsuarioDeEmpresa> = {}): UsuarioDeEmpresa => ({
  id: 'u2',
  nombre: 'Beto',
  apellidoPaterno: 'Ruiz',
  apellidoMaterno: null,
  nombreCompleto: 'Beto Ruiz',
  numeroDeEmpleado: null,
  correo: 'beto@empresa.mx',
  activo: true,
  funciones: [FUNCIONES.Ventas],
  segundoFactorActivo: false,
  debeCambiarContrasena: false,
  ...cambios,
})

/** Quien tiene la sesión de prueba (u1, Dirección). */
const ANA = persona({
  id: 'u1',
  nombre: 'Ana',
  apellidoPaterno: 'López',
  nombreCompleto: 'Ana López',
  correo: 'ana@empresa.mx',
  funciones: [FUNCIONES.Direccion],
  segundoFactorActivo: true,
})
const BETO = persona()
const CARLA = persona({
  id: 'u3',
  nombre: 'Carla',
  apellidoPaterno: 'Díaz',
  nombreCompleto: 'Carla Díaz',
  correo: 'carla@empresa.mx',
  activo: false,
  funciones: [FUNCIONES.Administracion, FUNCIONES.Direccion],
})

/** Sesión de alguien de Administración (u4) con AdministrarUsuarios y EditarDatosDePersonas, sin Dirección. */
const SIN_DIRECCION = conSesion({
  usuario: { id: 'u4', correo: 'diana@empresa.mx', nombre: 'Diana' },
  funciones: [FUNCIONES.Administracion],
  permisos: ['AdministrarUsuarios', 'EditarDatosDePersonas'],
})

/** Sesión de Dirección en una empresa que exige el número de empleado (RF-NUC-11). */
const CON_NUMERO_OBLIGATORIO = conSesion({
  empresa: { id: 'e1', rfc: 'ABC010101AB1', razonSocial: 'ABC SA DE CV', numeroDeEmpleadoObligatorio: true },
})

function renderCon(estado: EstadoDeSesion = conSesion()): ContextoDeSesion {
  const valor = contextoFalso(estado)
  render(
    <ConContexto valor={valor}>
      <Usuarios />
    </ConContexto>,
  )
  return valor
}

const tarjeta = (nombre: string) => screen.getByRole('listitem', { name: nombre })
const boton = (nombre: string, dentro?: HTMLElement) =>
  (dentro ? within(dentro) : screen).getByRole('button', { name: nombre })
const casilla = (nombre: string, dentro: HTMLElement) =>
  within(dentro).getByRole<HTMLInputElement>('checkbox', { name: nombre })
const cargada = () => screen.findByRole('list', { name: 'Personas de la empresa' })

describe('Usuarios (RF-NUC-03, RF-NUC-11)', () => {
  beforeEach(() => {
    listar.mockReset().mockResolvedValue({ elementos: [ANA, BETO, CARLA], siguienteCursor: null })
    funcionesAsignables.mockReset().mockResolvedValue(FUNCIONES_ASIGNABLES)
    crear.mockReset()
    editar.mockReset()
    cambiarAjuste.mockReset()
    desactivarApi.mockReset()
    restablecer.mockReset()
    quitarSegundoFactor.mockReset()
  })

  it('lista a las personas con sus funciones y su estado, y se marca a sí misma', async () => {
    renderCon()
    await cargada()

    expect(screen.getAllByRole('listitem').map((li) => li.getAttribute('aria-label'))).toEqual([
      'Ana López',
      'Beto Ruiz',
      'Carla Díaz',
    ])
    const ana = tarjeta('Ana López')
    expect(within(ana).getByText('Ana López (tú)')).toBeInTheDocument()
    expect(within(ana).getByText('Segundo factor activo')).toBeInTheDocument()
    expect(within(ana).getAllByRole('button').map((b) => b.textContent)).toEqual(['Editar datos'])
    const beto = tarjeta('Beto Ruiz')
    expect(within(beto).getByText('beto@empresa.mx')).toBeInTheDocument()
    expect(within(beto).getAllByRole('button').map((b) => b.textContent)).toEqual([
      'Editar datos',
      'Restablecer contraseña',
      'Desactivar',
    ])
    expect(within(beto).queryByText(/Número de empleado/)).not.toBeInTheDocument()
    const carla = tarjeta('Carla Díaz')
    expect(within(carla).getByText('Administración, Dirección')).toBeInTheDocument()
    expect(within(carla).getByText('Desactivada')).toBeInTheDocument()
    expect(within(carla).queryByRole('button')).not.toBeInTheDocument()
    expect(listar).toHaveBeenCalledWith(undefined, expect.any(AbortSignal))
    expect(funcionesAsignables).toHaveBeenCalledWith(expect.any(AbortSignal))
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('marca a quien aún tiene contraseña temporal', async () => {
    listar.mockResolvedValue({
      elementos: [persona({ debeCambiarContrasena: true }), persona({ id: 'u5', nombreCompleto: 'Eva', activo: false, debeCambiarContrasena: true })],
      siguienteCursor: null,
    })
    renderCon()
    await cargada()

    expect(within(tarjeta('Beto Ruiz')).getByText('Contraseña temporal')).toBeInTheDocument()
    expect(within(tarjeta('Eva')).queryByText('Contraseña temporal')).not.toBeInTheDocument()
  })

  it('muestra el mensaje si no se pudo cargar', async () => {
    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso para realizar esta acción.'))
    renderCon()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso para realizar esta acción.')
    expect(screen.getByRole('heading', { name: 'Usuarios' })).toBeInTheDocument()
  })

  it('una falla que no es de la API muestra un mensaje genérico', async () => {
    funcionesAsignables.mockRejectedValue('sin red')
    renderCon()

    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo completar la operación.')
  })

  it('mientras carga lo dice, y al salir cancela la carga sin mostrar error', async () => {
    let rechazar: (e: unknown) => void = () => {}
    listar.mockReturnValue(new Promise((_, r) => (rechazar = r)))
    const { unmount } = render(
      <ConContexto valor={contextoFalso(conSesion())}>
        <Usuarios />
      </ConContexto>,
    )

    expect(screen.getByRole('status')).toHaveTextContent('Cargando usuarios…')
    const signal = listar.mock.calls[0][1]!
    unmount()
    expect(signal.aborted).toBe(true)
    rechazar(new DOMException('Cancelada', 'AbortError'))
    await Promise.resolve()
  })

  describe('alta', () => {
    const formulario = () => screen.getByRole('form', { name: 'Agregar persona' })
    const escribir = (etiqueta: string, valor: string) =>
      fireEvent.change(within(formulario()).getByLabelText(etiqueta), { target: { value: valor } })

    async function abrir(estado?: EstadoDeSesion) {
      renderCon(estado)
      await cargada()
      fireEvent.click(boton('Agregar persona'))
    }

    it('da de alta y muestra la contraseña temporal una sola vez', async () => {
      crear.mockResolvedValue({
        usuario: persona({ id: 'u9', nombre: 'Eva', apellidoPaterno: 'Mora', nombreCompleto: 'Eva Mora', correo: 'eva@empresa.mx' }),
        contrasenaTemporal: 'temp-oral-1234',
      })
      await abrir()
      escribir('Nombre', 'Eva')
      escribir('Apellido paterno', 'Mora')
      escribir('Número de empleado (opcional)', 'e-9')
      escribir('Correo', 'eva@empresa.mx')
      fireEvent.click(casilla('Administración', formulario()))
      fireEvent.click(casilla('Ventas', formulario()))
      fireEvent.click(casilla('Administración', formulario()))

      fireEvent.click(boton('Dar de alta'))

      expect(boton('Dando de alta…')).toBeDisabled()
      const temporal = await screen.findByRole('region', { name: 'Contraseña temporal de Eva Mora' })
      expect(crear).toHaveBeenCalledWith({
        nombre: 'Eva',
        apellidoPaterno: 'Mora',
        apellidoMaterno: '',
        numeroDeEmpleado: 'e-9',
        correo: 'eva@empresa.mx',
        funciones: [FUNCIONES.Ventas.id],
      })
      expect(within(temporal).getByText(/Compártela con Eva Mora \(eva@empresa\.mx\)/)).toBeInTheDocument()
      expect(within(temporal).getByRole('status', { name: 'Contraseña temporal' })).toHaveTextContent('temp-oral-1234')
      expect(screen.queryByRole('form')).not.toBeInTheDocument()
      await waitFor(() => expect(listar).toHaveBeenCalledTimes(2))

      fireEvent.click(boton('Ya la compartí'))

      expect(screen.queryByText('temp-oral-1234')).not.toBeInTheDocument()
    })

    it('muestra los errores de cada campo y deja corregir', async () => {
      crear.mockRejectedValue(
        new ApiError(400, 'Revisa los datos.', {
          errors: { correo: ['El correo no es válido.'], funciones: ['Elige al menos una función.'] },
        }),
      )
      await abrir()
      escribir('Nombre', 'Eva')
      escribir('Apellido paterno', 'Mora')
      escribir('Correo', 'eva@empresa')

      fireEvent.click(boton('Dar de alta'))

      expect(await within(formulario()).findByText('El correo no es válido.')).toBeInTheDocument()
      expect(within(formulario()).getByLabelText('Correo')).toHaveAttribute('aria-invalid', 'true')
      expect(within(formulario()).getByLabelText('Correo')).toHaveAccessibleDescription('El correo no es válido.')
      expect(within(formulario()).getByLabelText('Nombre')).not.toHaveAttribute('aria-invalid')
      expect(within(formulario()).getByRole('group', { name: 'Funciones' })).toHaveAccessibleDescription(
        'Elige al menos una función.',
      )
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(boton('Dar de alta')).toBeEnabled()
    })

    it('un correo registrado (409) se muestra como error del formulario', async () => {
      crear.mockRejectedValue(new ApiError(409, 'Ya existe una persona con ese correo.'))
      await abrir()
      escribir('Nombre', 'Eva')
      escribir('Apellido paterno', 'Mora')
      escribir('Correo', 'beto@empresa.mx')

      fireEvent.click(boton('Dar de alta'))

      expect(await within(formulario()).findByRole('alert')).toHaveTextContent('Ya existe una persona con ese correo.')
      expect(within(formulario()).getByRole('group', { name: 'Funciones' })).not.toHaveAccessibleDescription()
    })

    it('abre con los campos vacíos, el correo como correo y solo el apellido materno y el número opcionales', async () => {
      await abrir()

      expect(within(formulario()).getByLabelText('Nombre')).toHaveValue('')
      expect(within(formulario()).getByLabelText('Nombre')).toHaveAttribute('type', 'text')
      expect(within(formulario()).getByLabelText('Nombre')).toBeRequired()
      expect(within(formulario()).getByLabelText('Apellido paterno')).toBeRequired()
      expect(within(formulario()).getByLabelText('Apellido materno (opcional)')).not.toBeRequired()
      const numero = within(formulario()).getByLabelText('Número de empleado (opcional)')
      expect(numero).not.toBeRequired()
      expect(numero).toHaveAccessibleDescription('Hasta 20 letras, números o guiones; no se repite en la empresa.')
      expect(within(formulario()).getByLabelText('Correo')).toBeRequired()
      expect(within(formulario()).getByLabelText('Correo')).toHaveValue('')
      expect(within(formulario()).getByLabelText('Correo')).toHaveAttribute('type', 'email')
      expect(within(formulario()).getAllByRole('checkbox').every((c) => !(c as HTMLInputElement).checked)).toBe(true)
    })

    it('al reintentar borra los errores anteriores', async () => {
      crear
        .mockRejectedValueOnce(
          new ApiError(400, 'Revisa los datos.', { errors: { nombre: ['Falta el nombre.', 'Es muy corto.'] } }),
        )
        .mockRejectedValueOnce(new ApiError(409, 'Ya existe una persona con ese correo.'))
        .mockRejectedValueOnce(new ApiError(422, 'Solo alguien con la función de Dirección puede hacerlo.'))
      await abrir()
      escribir('Nombre', 'E')
      escribir('Apellido paterno', 'Mora')
      escribir('Correo', 'eva@empresa.mx')

      fireEvent.click(boton('Dar de alta'))
      expect(await within(formulario()).findByText('Falta el nombre. Es muy corto.')).toBeInTheDocument()
      fireEvent.click(boton('Dar de alta'))
      expect(await within(formulario()).findByRole('alert')).toHaveTextContent('Ya existe una persona')
      expect(within(formulario()).queryByText('Falta el nombre. Es muy corto.')).not.toBeInTheDocument()
      fireEvent.click(boton('Dar de alta'))

      expect(await within(formulario()).findByText('Solo alguien con la función de Dirección puede hacerlo.')).toBeInTheDocument()
      expect(within(formulario()).getAllByRole('alert')).toHaveLength(1)
    })

    it('cancelar cierra el formulario sin dar de alta', async () => {
      await abrir()

      fireEvent.click(boton('Cancelar', formulario()))

      expect(screen.queryByRole('form')).not.toBeInTheDocument()
      expect(boton('Agregar persona')).toBeInTheDocument()
      expect(crear).not.toHaveBeenCalled()
    })

    it('se abre en un diálogo; Esc lo cierra y el foco regresa a "Agregar persona"', async () => {
      renderCon()
      await cargada()
      boton('Agregar persona').focus()
      fireEvent.click(boton('Agregar persona'))

      const dialogo = screen.getByRole('dialog', { name: 'Agregar persona' })
      expect(within(dialogo).getByRole('form', { name: 'Agregar persona' })).toBeInTheDocument()

      fireEvent(dialogo, new Event('cancel', { cancelable: true }))

      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(boton('Agregar persona')).toHaveFocus()
      expect(crear).not.toHaveBeenCalled()
    })

    it('mientras da de alta, Esc no cierra el diálogo', async () => {
      crear.mockReturnValue(new Promise(() => {}))
      await abrir()
      escribir('Nombre', 'Eva Mora')
      escribir('Apellido paterno', 'Mora')
      escribir('Correo', 'eva@empresa.mx')
      fireEvent.click(boton('Dar de alta'))

      fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))

      expect(screen.getByRole('dialog', { name: 'Agregar persona' })).toBeInTheDocument()
      expect(boton('Dando de alta…')).toBeDisabled()
    })

    it('sin Dirección no se puede dar Dirección', async () => {
      await abrir(SIN_DIRECCION)

      const direccion = casilla('Dirección', formulario())
      expect(direccion).toBeDisabled()
      expect(direccion).toHaveAccessibleDescription('Solo alguien de Dirección puede dar o quitar Dirección.')
      expect(casilla('Ventas', formulario())).not.toHaveAccessibleDescription()
      expect(casilla('Ventas', formulario())).toBeEnabled()
    })

    it('Dirección puede dar Dirección', async () => {
      await abrir()

      expect(casilla('Dirección', formulario())).toBeEnabled()
    })

    it('si la empresa exige el número de empleado, el campo es obligatorio (RF-NUC-11)', async () => {
      crear.mockRejectedValue(
        new ApiError(400, 'Revisa los datos.', {
          errors: { numeroDeEmpleado: ['El número de empleado es obligatorio en esta empresa.'] },
        }),
      )
      await abrir(CON_NUMERO_OBLIGATORIO)
      const numero = within(formulario()).getByLabelText('Número de empleado')
      expect(numero).toBeRequired()

      // El navegador no deja enviar sin él; si llegara vacío, el servidor responde 400 y se muestra en el campo.
      fireEvent.submit(formulario())

      expect(await within(formulario()).findByText('El número de empleado es obligatorio en esta empresa.')).toBeInTheDocument()
      expect(numero).toHaveAttribute('aria-invalid', 'true')
      expect(numero).toHaveAccessibleDescription(
        'El número de empleado es obligatorio en esta empresa. Hasta 20 letras, números o guiones; no se repite en la empresa.',
      )
    })
  })

  describe('editar datos', () => {
    const formulario = (nombre = 'Beto Ruiz') => screen.getByRole('form', { name: `Editar a ${nombre}` })
    const campo = (etiqueta: string | RegExp, nombre?: string) => within(formulario(nombre)).getByLabelText(etiqueta)
    const escribir = (etiqueta: string | RegExp, valor: string, nombre?: string) =>
      fireEvent.change(campo(etiqueta, nombre), { target: { value: valor } })

    async function abrir(nombre: string, estado?: EstadoDeSesion) {
      const contexto = renderCon(estado)
      await cargada()
      fireEvent.click(boton('Editar datos', tarjeta(nombre)))
      return contexto
    }

    it('abre un diálogo con los datos actuales y sin correo', async () => {
      listar.mockResolvedValue({
        elementos: [ANA, persona({ apellidoMaterno: 'Paz', nombreCompleto: 'Beto Ruiz', numeroDeEmpleado: 'E-2' })],
        siguienteCursor: null,
      })
      await abrir('Beto Ruiz')

      expect(screen.getByRole('dialog', { name: 'Editar a Beto Ruiz' })).toBeInTheDocument()
      expect(campo('Nombre')).toHaveValue('Beto')
      expect(campo('Apellido paterno')).toHaveValue('Ruiz')
      expect(campo(/Apellido materno/)).toHaveValue('Paz')
      expect(campo(/Número de empleado/)).toHaveValue('E-2')
      expect(within(formulario()).queryByLabelText('Correo')).not.toBeInTheDocument()
      expect(casilla('Ventas', formulario()).checked).toBe(true)
      expect(casilla('Administración', formulario()).checked).toBe(false)
    })

    it('guarda nombre, número y funciones y actualiza la tarjeta', async () => {
      editar.mockResolvedValue(
        persona({ nombre: 'Alberto', nombreCompleto: 'Alberto Ruiz', numeroDeEmpleado: 'E-9', funciones: [FUNCIONES.Administracion] }),
      )
      const { recargar } = await abrir('Beto Ruiz')
      escribir('Nombre', 'Alberto')
      escribir(/Número de empleado/, 'e-9')
      fireEvent.click(casilla('Ventas', formulario()))
      fireEvent.click(casilla('Administración', formulario()))

      fireEvent.click(boton('Guardar', formulario()))

      expect(boton('Guardando…', formulario())).toBeDisabled()
      expect(await screen.findByRole('status')).toHaveTextContent(
        'Datos de Alberto Ruiz guardados. Sus funciones aplican en su siguiente clic.',
      )
      expect(editar).toHaveBeenCalledWith('u2', {
        nombre: 'Alberto',
        apellidoPaterno: 'Ruiz',
        apellidoMaterno: '',
        numeroDeEmpleado: 'e-9',
        funciones: [FUNCIONES.Administracion.id],
      })
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      const alberto = tarjeta('Alberto Ruiz')
      expect(within(alberto).getByText('Administración')).toBeInTheDocument()
      expect(within(alberto).getByText('Número de empleado: E-9')).toBeInTheDocument()
      expect(recargar).not.toHaveBeenCalled()
    })

    it('al editar sus propios datos vuelve a leer la sesión', async () => {
      editar.mockResolvedValue({ ...ANA, funciones: [FUNCIONES.Ventas, FUNCIONES.Direccion] })
      const { recargar } = await abrir('Ana López')

      fireEvent.click(casilla('Ventas', formulario('Ana López')))
      fireEvent.click(boton('Guardar', formulario('Ana López')))

      await waitFor(() => expect(recargar).toHaveBeenCalled())
      expect(editar).toHaveBeenCalledWith('u1', expect.objectContaining({
        funciones: [FUNCIONES.Direccion.id, FUNCIONES.Ventas.id],
      }))
    })

    it('muestra los errores de cada campo y deja corregir', async () => {
      editar.mockRejectedValue(
        new ApiError(400, 'Revisa los datos.', {
          errors: { numeroDeEmpleado: ['El número de empleado admite hasta 20 letras, números o guiones.'] },
        }),
      )
      await abrir('Beto Ruiz')

      fireEvent.click(boton('Guardar', formulario()))

      expect(
        await within(formulario()).findByText('El número de empleado admite hasta 20 letras, números o guiones.'),
      ).toBeInTheDocument()
      expect(campo(/Número de empleado/)).toHaveAttribute('aria-invalid', 'true')
      expect(campo('Nombre')).not.toHaveAttribute('aria-invalid')
      expect(boton('Guardar', formulario())).toBeEnabled()
    })

    it('un rechazo del servidor se muestra en el diálogo, que sigue abierto', async () => {
      editar.mockRejectedValue(new ApiError(409, 'Ya hay otra persona con ese número de empleado en la empresa.'))
      await abrir('Beto Ruiz')

      fireEvent.click(boton('Guardar', formulario()))

      expect(await within(formulario()).findByRole('alert')).toHaveTextContent(
        'Ya hay otra persona con ese número de empleado en la empresa.',
      )
      expect(boton('Guardar', formulario())).toBeEnabled()
    })

    it('cancelar o Esc cierra sin guardar y el foco regresa a "Editar datos"', async () => {
      await abrir('Beto Ruiz')
      fireEvent.click(boton('Cancelar', formulario()))
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

      boton('Editar datos', tarjeta('Beto Ruiz')).focus()
      fireEvent.click(boton('Editar datos', tarjeta('Beto Ruiz')))
      fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))

      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(boton('Editar datos', tarjeta('Beto Ruiz'))).toHaveFocus()
      expect(editar).not.toHaveBeenCalled()
    })

    it('nadie puede quitarse Dirección desde la pantalla', async () => {
      await abrir('Ana López')

      const direccion = casilla('Dirección', formulario('Ana López'))
      expect(direccion).toBeDisabled()
      expect(direccion.checked).toBe(true)
      expect(direccion).toHaveAccessibleDescription('No puedes quitarte Dirección.')
    })

    it('Dirección puede dar o quitar Dirección a otra persona', async () => {
      await abrir('Beto Ruiz')

      expect(casilla('Dirección', formulario())).toBeEnabled()
    })

    it('Dirección puede quitarle Dirección a otra persona de Dirección', async () => {
      listar.mockResolvedValue({
        elementos: [ANA, persona({ nombreCompleto: 'Fer', funciones: [FUNCIONES.Ventas, FUNCIONES.Direccion] })],
        siguienteCursor: null,
      })
      await abrir('Fer', conSesion({ funciones: [FUNCIONES.Ventas, FUNCIONES.Direccion] }))

      const direccion = casilla('Dirección', formulario('Fer'))
      expect(direccion.checked).toBe(true)
      expect(direccion).toBeEnabled()
      expect(direccion).not.toHaveAccessibleDescription()
    })

    it('quien no es de Dirección se puede dar otras funciones, pero no Dirección', async () => {
      listar.mockResolvedValue({
        elementos: [persona({ id: 'u4', nombreCompleto: 'Diana', funciones: [FUNCIONES.Administracion] })],
        siguienteCursor: null,
      })
      await abrir('Diana', SIN_DIRECCION)

      expect(casilla('Dirección', formulario('Diana'))).toBeDisabled()
      expect(casilla('Ventas', formulario('Diana'))).toBeEnabled()
    })

    it('si la empresa exige el número de empleado, el campo es obligatorio', async () => {
      await abrir('Beto Ruiz', CON_NUMERO_OBLIGATORIO)

      expect(campo('Número de empleado')).toBeRequired()
    })
  })

  describe('permisos separados (RF-NUC-03)', () => {
    it('quien solo edita datos no da de alta ni toca los accesos', async () => {
      renderCon(conSesion({ permisos: ['EditarDatosDePersonas'] }))
      await cargada()

      expect(screen.queryByRole('button', { name: 'Agregar persona' })).not.toBeInTheDocument()
      expect(within(tarjeta('Beto Ruiz')).getAllByRole('button').map((b) => b.textContent)).toEqual(['Editar datos'])
      expect(within(tarjeta('Ana López')).getAllByRole('button').map((b) => b.textContent)).toEqual(['Editar datos'])
    })

    it('quien solo administra usuarios no edita datos ni ve acciones sobre sí', async () => {
      renderCon(conSesion({ permisos: ['AdministrarUsuarios'] }))
      await cargada()

      expect(boton('Agregar persona')).toBeInTheDocument()
      expect(within(tarjeta('Beto Ruiz')).getAllByRole('button').map((b) => b.textContent)).toEqual([
        'Restablecer contraseña',
        'Desactivar',
      ])
      expect(within(tarjeta('Ana López')).queryByRole('button')).not.toBeInTheDocument()
      expect(within(tarjeta('Ana López')).queryByText(/Solo alguien de Dirección/)).not.toBeInTheDocument()
    })
  })

  describe('número de empleado (RF-NUC-11)', () => {
    const ajuste = () => screen.getByRole('region', { name: 'Número de empleado' })
    const interruptor = () => within(ajuste()).getByRole<HTMLInputElement>('checkbox', {
      name: 'El número de empleado es obligatorio',
    })

    it('si la empresa lo exige, marca a las personas activas que no lo tienen', async () => {
      listar.mockResolvedValue({
        elementos: [ANA, persona({ numeroDeEmpleado: 'E-2' }), CARLA],
        siguienteCursor: null,
      })
      renderCon(CON_NUMERO_OBLIGATORIO)
      await cargada()

      expect(within(tarjeta('Ana López')).getByText('Falta número de empleado')).toBeInTheDocument()
      expect(within(tarjeta('Beto Ruiz')).queryByText('Falta número de empleado')).not.toBeInTheDocument()
      expect(within(tarjeta('Beto Ruiz')).getByText('Número de empleado: E-2')).toBeInTheDocument()
      expect(within(tarjeta('Carla Díaz')).queryByText('Falta número de empleado')).not.toBeInTheDocument()
    })

    it('si no lo exige, no marca a nadie', async () => {
      renderCon()
      await cargada()

      expect(screen.queryByText('Falta número de empleado')).not.toBeInTheDocument()
    })

    it('quien configura la empresa lo enciende y se vuelve a leer la sesión', async () => {
      cambiarAjuste.mockResolvedValue({ numeroDeEmpleadoObligatorio: true })
      const { recargar } = renderCon()
      await cargada()
      expect(interruptor().checked).toBe(false)
      expect(interruptor()).toHaveAccessibleDescription(
        'Se pide al dar de alta y al editar a una persona. Quien aún no lo tiene puede seguir entrando.',
      )

      fireEvent.click(interruptor())

      expect(interruptor()).toBeDisabled()
      await waitFor(() => expect(recargar).toHaveBeenCalled())
      expect(cambiarAjuste).toHaveBeenCalledWith(true)
      await waitFor(() => expect(interruptor()).toBeEnabled())
    })

    it('encendido se puede apagar', async () => {
      cambiarAjuste.mockResolvedValue({ numeroDeEmpleadoObligatorio: false })
      renderCon(CON_NUMERO_OBLIGATORIO)
      await cargada()
      expect(interruptor().checked).toBe(true)

      fireEvent.click(interruptor())

      await waitFor(() => expect(cambiarAjuste).toHaveBeenCalledWith(false))
    })

    it('si no se pudo cambiar lo dice y deja reintentar', async () => {
      cambiarAjuste.mockRejectedValue(new ApiError(403, 'No tienes permiso para realizar esta acción.'))
      const { recargar } = renderCon()
      await cargada()

      fireEvent.click(interruptor())

      expect(await within(ajuste()).findByRole('alert')).toHaveTextContent('No tienes permiso para realizar esta acción.')
      expect(interruptor()).toBeEnabled()
      expect(recargar).not.toHaveBeenCalled()
    })

    it('al reintentar borra el error anterior', async () => {
      cambiarAjuste.mockRejectedValueOnce(new ApiError(500, 'Falla.')).mockResolvedValueOnce({
        numeroDeEmpleadoObligatorio: true,
      })
      renderCon()
      await cargada()
      fireEvent.click(interruptor())
      await within(ajuste()).findByRole('alert')

      fireEvent.click(interruptor())

      await waitFor(() => expect(within(ajuste()).queryByRole('alert')).not.toBeInTheDocument())
    })

    it('sin ConfigurarEmpresa no se muestra el ajuste', async () => {
      renderCon(SIN_DIRECCION)
      await cargada()

      expect(screen.queryByRole('region', { name: 'Número de empleado' })).not.toBeInTheDocument()
    })
  })

  describe('desactivar', () => {
    async function confirmar() {
      renderCon()
      await cargada()
      fireEvent.click(boton('Desactivar', tarjeta('Beto Ruiz')))
      return within(tarjeta('Beto Ruiz')).getByRole('group', { name: 'Confirmar desactivación' })
    }

    it('pide confirmar y desactiva', async () => {
      desactivarApi.mockResolvedValue(persona({ activo: false }))
      const confirmacion = await confirmar()
      expect(confirmacion).toHaveTextContent('Beto Ruiz perderá el acceso a la empresa y se cerrarán sus sesiones.')

      fireEvent.click(boton('Sí, desactivar', confirmacion))

      expect(await screen.findByRole('status')).toHaveTextContent(
        'Beto Ruiz ya no tiene acceso a la empresa y se cerraron sus sesiones.',
      )
      expect(desactivarApi).toHaveBeenCalledWith('u2')
      expect(within(tarjeta('Beto Ruiz')).getByText('Desactivada')).toBeInTheDocument()
      expect(within(tarjeta('Beto Ruiz')).queryByRole('button')).not.toBeInTheDocument()
    })

    it('cancelar no desactiva', async () => {
      const confirmacion = await confirmar()

      fireEvent.click(boton('Cancelar', confirmacion))

      expect(boton('Desactivar', tarjeta('Beto Ruiz'))).toBeInTheDocument()
      expect(desactivarApi).not.toHaveBeenCalled()
    })

    it('un rechazo del servidor se muestra', async () => {
      desactivarApi.mockRejectedValue(new ApiError(422, 'Solo alguien con la función de Dirección puede hacerlo.'))
      const confirmacion = await confirmar()

      fireEvent.click(boton('Sí, desactivar', confirmacion))

      expect(await screen.findByRole('alert')).toHaveTextContent('Solo alguien con la función de Dirección puede hacerlo.')
      expect(boton('Sí, desactivar', confirmacion)).toBeEnabled()
    })
  })

  describe('segundo factor (RF-NUC-02)', () => {
    const CON_SEGUNDO_FACTOR = persona({ segundoFactorActivo: true })

    async function confirmar() {
      listar.mockResolvedValue({ elementos: [ANA, CON_SEGUNDO_FACTOR, CARLA], siguienteCursor: null })
      renderCon()
      await cargada()
      fireEvent.click(boton('Restablecer segundo factor', tarjeta('Beto Ruiz')))
      return within(tarjeta('Beto Ruiz')).getByRole('group', { name: 'Confirmar restablecer el segundo factor' })
    }

    it('solo se ofrece para otra persona que lo tiene activo', async () => {
      listar.mockResolvedValue({ elementos: [ANA, BETO, CARLA], siguienteCursor: null })
      renderCon()
      await cargada()

      expect(within(tarjeta('Ana López')).queryByRole('button', { name: 'Restablecer segundo factor' })).toBeNull()
      expect(within(tarjeta('Beto Ruiz')).queryByRole('button', { name: 'Restablecer segundo factor' })).toBeNull()
    })

    it('pide confirmar, lo quita y avisa que tendrá que activarlo de nuevo', async () => {
      quitarSegundoFactor.mockResolvedValue(BETO)
      const confirmacion = await confirmar()
      expect(confirmacion).toHaveTextContent(
        'Beto Ruiz ya no podrá entrar con su app ni con sus códigos de recuperación y se cerrarán sus sesiones.',
      )

      fireEvent.click(boton('Sí, restablecer', confirmacion))

      expect(await screen.findByRole('status')).toHaveTextContent(
        'Se quitó el segundo factor de Beto Ruiz y se cerraron sus sesiones. Si su función lo exige, tendrá que ' +
          'activarlo de nuevo al entrar.',
      )
      expect(quitarSegundoFactor).toHaveBeenCalledWith('u2')
      const beto = tarjeta('Beto Ruiz')
      expect(within(beto).queryByText('Segundo factor activo')).not.toBeInTheDocument()
      expect(within(beto).getAllByRole('button').map((b) => b.textContent)).toEqual([
        'Editar datos',
        'Restablecer contraseña',
        'Desactivar',
      ])
    })

    it('un aviso anterior se borra al pedir restablecerlo', async () => {
      desactivarApi.mockResolvedValue(persona({ id: 'u3', nombreCompleto: 'Carla Díaz', activo: false }))
      listar.mockResolvedValue({
        elementos: [ANA, CON_SEGUNDO_FACTOR, { ...CARLA, activo: true, funciones: [FUNCIONES.Ventas] }],
        siguienteCursor: null,
      })
      renderCon()
      await cargada()
      fireEvent.click(boton('Desactivar', tarjeta('Carla Díaz')))
      fireEvent.click(boton('Sí, desactivar'))
      await screen.findByText(/ya no tiene acceso/)

      fireEvent.click(boton('Restablecer segundo factor', tarjeta('Beto Ruiz')))

      expect(screen.queryByText(/ya no tiene acceso/)).not.toBeInTheDocument()
    })

    it('cancelar no lo quita', async () => {
      const confirmacion = await confirmar()

      fireEvent.click(boton('Cancelar', confirmacion))

      expect(boton('Restablecer segundo factor', tarjeta('Beto Ruiz'))).toBeInTheDocument()
      expect(quitarSegundoFactor).not.toHaveBeenCalled()
    })

    it('un rechazo del servidor se muestra y deja la confirmación abierta', async () => {
      quitarSegundoFactor.mockRejectedValue(
        new ApiError(422, 'Esa persona también pertenece a otra empresa: su segundo factor solo se puede restablecer.'),
      )
      const confirmacion = await confirmar()

      fireEvent.click(boton('Sí, restablecer', confirmacion))

      expect(await screen.findByRole('alert')).toHaveTextContent('Esa persona también pertenece a otra empresa')
      expect(boton('Sí, restablecer', confirmacion)).toBeEnabled()
      expect(within(tarjeta('Beto Ruiz')).getByText('Segundo factor activo')).toBeInTheDocument()
    })
  })

  it('restablecer la contraseña muestra la temporal de esa persona', async () => {
    restablecer.mockResolvedValue('nueva-temporal-99')
    renderCon()
    await cargada()

    fireEvent.click(boton('Restablecer contraseña', tarjeta('Beto Ruiz')))

    const temporal = await screen.findByRole('region', { name: 'Contraseña temporal de Beto Ruiz' })
    expect(restablecer).toHaveBeenCalledWith('u2')
    expect(within(temporal).getByText(/Compártela con Beto Ruiz \(beto@empresa\.mx\)/)).toBeInTheDocument()
    expect(within(temporal).getByRole('status', { name: 'Contraseña temporal' })).toHaveTextContent('nueva-temporal-99')
  })

  it('un aviso anterior se borra al iniciar otra acción', async () => {
    desactivarApi.mockResolvedValue(persona({ activo: false }))
    renderCon()
    await cargada()
    fireEvent.click(boton('Desactivar', tarjeta('Beto Ruiz')))
    fireEvent.click(boton('Sí, desactivar'))
    await screen.findByText(/ya no tiene acceso/)

    fireEvent.click(boton('Editar datos', tarjeta('Ana López')))

    expect(screen.queryByText(/ya no tiene acceso/)).not.toBeInTheDocument()
  })

  it('quien no es de Dirección no ve acciones sobre alguien de Dirección', async () => {
    listar.mockResolvedValue({ elementos: [ANA, BETO, CARLA, { ...CARLA, id: 'u6', nombreCompleto: 'Gaby', activo: true }], siguienteCursor: null })
    renderCon(SIN_DIRECCION)
    await cargada()
    expect(within(tarjeta('Gaby')).queryByRole('button')).not.toBeInTheDocument()

    const ana = tarjeta('Ana López')
    expect(within(ana).queryByRole('button')).not.toBeInTheDocument()
    expect(within(ana).getByText('Solo alguien de Dirección puede dar o quitar Dirección.')).toBeInTheDocument()
    expect(within(ana).queryByText(/\(tú\)/)).not.toBeInTheDocument()
    expect(within(tarjeta('Beto Ruiz')).getAllByRole('button')).toHaveLength(3)
    expect(within(tarjeta('Carla Díaz')).queryByText('Solo alguien de Dirección puede dar o quitar Dirección.')).not.toBeInTheDocument()
  })

  it('sin sesión cargada nadie es "tú" ni de Dirección', async () => {
    renderCon({ tipo: 'cargando' })
    await cargada()

    expect(screen.queryByText(/\(tú\)/)).not.toBeInTheDocument()
    expect(within(tarjeta('Ana López')).queryByRole('button')).not.toBeInTheDocument()
  })

  describe('paginación', () => {
    beforeEach(() => {
      listar.mockResolvedValueOnce({ elementos: [ANA], siguienteCursor: 'cursor-1' })
    })

    it('carga la página siguiente al final de la lista', async () => {
      listar.mockResolvedValueOnce({ elementos: [BETO], siguienteCursor: null })
      renderCon()
      await cargada()

      fireEvent.click(boton('Cargar más'))

      await screen.findByRole('listitem', { name: 'Beto Ruiz' })
      expect(listar).toHaveBeenLastCalledWith('cursor-1')
      expect(screen.getAllByRole('listitem')).toHaveLength(2)
      expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
    })

    it('si falla lo dice y deja reintentar', async () => {
      listar.mockRejectedValueOnce(new ApiError(500, 'Falla del servidor.'))
      renderCon()
      await cargada()

      fireEvent.click(boton('Cargar más'))

      expect(await screen.findByRole('alert')).toHaveTextContent('Falla del servidor.')
      expect(boton('Cargar más')).toBeEnabled()
    })
  })
})
