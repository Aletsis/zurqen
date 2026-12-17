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
  cambiarFunciones,
  crearUsuario,
  desactivarUsuario,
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
  cambiarFunciones: vi.fn(),
  desactivarUsuario: vi.fn(),
  restablecerContrasena: vi.fn(),
  restablecerSegundoFactor: vi.fn(),
}))

const listar = vi.mocked(listarUsuarios)
const funcionesAsignables = vi.mocked(listarFuncionesAsignables)
const crear = vi.mocked(crearUsuario)
const cambiar = vi.mocked(cambiarFunciones)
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
  nombre: 'Beto Ruiz',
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
  nombre: 'Ana López',
  correo: 'ana@empresa.mx',
  funciones: [FUNCIONES.Direccion],
  segundoFactorActivo: true,
})
const BETO = persona()
const CARLA = persona({
  id: 'u3',
  nombre: 'Carla Díaz',
  correo: 'carla@empresa.mx',
  activo: false,
  funciones: [FUNCIONES.Administracion, FUNCIONES.Direccion],
})

/** Sesión de alguien de Administración (u4) con AdministrarUsuarios, sin Dirección. */
const SIN_DIRECCION = conSesion({
  usuario: { id: 'u4', correo: 'diana@empresa.mx', nombre: 'Diana' },
  funciones: [FUNCIONES.Administracion],
  permisos: ['AdministrarUsuarios'],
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

describe('Usuarios (RF-NUC-03)', () => {
  beforeEach(() => {
    listar.mockReset().mockResolvedValue({ elementos: [ANA, BETO, CARLA], siguienteCursor: null })
    funcionesAsignables.mockReset().mockResolvedValue(FUNCIONES_ASIGNABLES)
    crear.mockReset()
    cambiar.mockReset()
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
    expect(within(ana).getAllByRole('button').map((b) => b.textContent)).toEqual(['Cambiar funciones'])
    const beto = tarjeta('Beto Ruiz')
    expect(within(beto).getByText('beto@empresa.mx')).toBeInTheDocument()
    expect(within(beto).getAllByRole('button').map((b) => b.textContent)).toEqual([
      'Cambiar funciones',
      'Restablecer contraseña',
      'Desactivar',
    ])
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
      elementos: [persona({ debeCambiarContrasena: true }), persona({ id: 'u5', nombre: 'Eva', activo: false, debeCambiarContrasena: true })],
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
        usuario: persona({ id: 'u9', nombre: 'Eva Mora', correo: 'eva@empresa.mx' }),
        contrasenaTemporal: 'temp-oral-1234',
      })
      await abrir()
      escribir('Nombre', 'Eva Mora')
      escribir('Correo', 'eva@empresa.mx')
      fireEvent.click(casilla('Administración', formulario()))
      fireEvent.click(casilla('Ventas', formulario()))
      fireEvent.click(casilla('Administración', formulario()))

      fireEvent.click(boton('Dar de alta'))

      expect(boton('Dando de alta…')).toBeDisabled()
      const temporal = await screen.findByRole('region', { name: 'Contraseña temporal de Eva Mora' })
      expect(crear).toHaveBeenCalledWith({ nombre: 'Eva Mora', correo: 'eva@empresa.mx', funciones: [FUNCIONES.Ventas.id] })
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
      escribir('Correo', 'beto@empresa.mx')

      fireEvent.click(boton('Dar de alta'))

      expect(await within(formulario()).findByRole('alert')).toHaveTextContent('Ya existe una persona con ese correo.')
      expect(within(formulario()).getByRole('group', { name: 'Funciones' })).not.toHaveAccessibleDescription()
    })

    it('abre con los campos vacíos y el correo como correo', async () => {
      await abrir()

      expect(within(formulario()).getByLabelText('Nombre')).toHaveValue('')
      expect(within(formulario()).getByLabelText('Nombre')).toHaveAttribute('type', 'text')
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
  })

  describe('funciones', () => {
    async function editar(nombre: string, estado?: EstadoDeSesion) {
      const contexto = renderCon(estado)
      await cargada()
      fireEvent.click(boton('Cambiar funciones', tarjeta(nombre)))
      return contexto
    }

    it('cambia las funciones y actualiza la tarjeta', async () => {
      cambiar.mockResolvedValue(persona({ funciones: [FUNCIONES.Administracion] }))
      const { recargar } = await editar('Beto Ruiz')
      const beto = tarjeta('Beto Ruiz')
      expect(casilla('Ventas', beto).checked).toBe(true)

      fireEvent.click(casilla('Ventas', beto))
      fireEvent.click(casilla('Administración', beto))
      fireEvent.click(boton('Guardar funciones', beto))

      expect(await screen.findByRole('status')).toHaveTextContent(
        'Funciones de Beto Ruiz guardadas. Aplican en su siguiente clic.',
      )
      expect(cambiar).toHaveBeenCalledWith('u2', [FUNCIONES.Administracion.id])
      expect(within(beto).getByText('Administración')).toBeInTheDocument()
      expect(within(beto).queryByRole('checkbox')).not.toBeInTheDocument()
      expect(recargar).not.toHaveBeenCalled()
    })

    it('al cambiar las propias funciones vuelve a leer la sesión', async () => {
      cambiar.mockResolvedValue({ ...ANA, funciones: [FUNCIONES.Ventas, FUNCIONES.Direccion] })
      const { recargar } = await editar('Ana López')
      const ana = tarjeta('Ana López')

      fireEvent.click(casilla('Ventas', ana))
      fireEvent.click(boton('Guardar funciones', ana))

      await waitFor(() => expect(recargar).toHaveBeenCalled())
      expect(cambiar).toHaveBeenCalledWith('u1', [FUNCIONES.Direccion.id, FUNCIONES.Ventas.id])
    })

    it('nadie puede quitarse Dirección desde la pantalla', async () => {
      await editar('Ana López')

      const direccion = casilla('Dirección', tarjeta('Ana López'))
      expect(direccion).toBeDisabled()
      expect(direccion.checked).toBe(true)
      expect(direccion).toHaveAccessibleDescription('No puedes quitarte Dirección.')
    })

    it('Dirección puede dar o quitar Dirección a otra persona', async () => {
      await editar('Beto Ruiz')

      expect(casilla('Dirección', tarjeta('Beto Ruiz'))).toBeEnabled()
    })

    it('Dirección puede quitarle Dirección a otra persona de Dirección', async () => {
      listar.mockResolvedValue({
        elementos: [ANA, persona({ nombre: 'Fer', funciones: [FUNCIONES.Ventas, FUNCIONES.Direccion] })],
        siguienteCursor: null,
      })
      await editar('Fer', conSesion({ funciones: [FUNCIONES.Ventas, FUNCIONES.Direccion] }))

      const direccion = casilla('Dirección', tarjeta('Fer'))
      expect(direccion.checked).toBe(true)
      expect(direccion).toBeEnabled()
      expect(direccion).not.toHaveAccessibleDescription()
    })

    it('quien no es de Dirección se puede dar otras funciones, pero no Dirección', async () => {
      listar.mockResolvedValue({
        elementos: [persona({ id: 'u4', nombre: 'Diana', funciones: [FUNCIONES.Administracion] })],
        siguienteCursor: null,
      })
      await editar('Diana', SIN_DIRECCION)

      expect(casilla('Dirección', tarjeta('Diana'))).toBeDisabled()
      expect(casilla('Ventas', tarjeta('Diana'))).toBeEnabled()
    })

    it('un rechazo del servidor se muestra y deja la edición abierta', async () => {
      cambiar.mockRejectedValue(new ApiError(422, 'Debe quedar alguien de Dirección.'))
      await editar('Beto Ruiz')

      fireEvent.click(boton('Guardar funciones', tarjeta('Beto Ruiz')))

      expect(await screen.findByRole('alert')).toHaveTextContent('Debe quedar alguien de Dirección.')
      expect(boton('Guardar funciones', tarjeta('Beto Ruiz'))).toBeEnabled()
    })

    it('cancelar descarta la edición', async () => {
      await editar('Beto Ruiz')

      fireEvent.click(boton('Cancelar', tarjeta('Beto Ruiz')))

      expect(within(tarjeta('Beto Ruiz')).queryByRole('checkbox')).not.toBeInTheDocument()
      expect(cambiar).not.toHaveBeenCalled()
    })

    it('mientras guarda deshabilita la edición', async () => {
      cambiar.mockReturnValue(new Promise(() => {}))
      await editar('Beto Ruiz')

      fireEvent.click(boton('Guardar funciones', tarjeta('Beto Ruiz')))

      expect(boton('Guardar funciones', tarjeta('Beto Ruiz'))).toBeDisabled()
      expect(boton('Cancelar', tarjeta('Beto Ruiz'))).toBeDisabled()
      expect(casilla('Ventas', tarjeta('Beto Ruiz'))).toBeDisabled()
      expect(boton('Cambiar funciones', tarjeta('Ana López'))).toBeDisabled()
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
        'Cambiar funciones',
        'Restablecer contraseña',
        'Desactivar',
      ])
    })

    it('un aviso anterior se borra al pedir restablecerlo', async () => {
      desactivarApi.mockResolvedValue(persona({ id: 'u3', nombre: 'Carla Díaz', activo: false }))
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

    fireEvent.click(boton('Cambiar funciones', tarjeta('Ana López')))

    expect(screen.queryByText(/ya no tiene acceso/)).not.toBeInTheDocument()
  })

  it('quien no es de Dirección no ve acciones sobre alguien de Dirección', async () => {
    listar.mockResolvedValue({ elementos: [ANA, BETO, CARLA, { ...CARLA, id: 'u6', nombre: 'Gaby', activo: true }], siguienteCursor: null })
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
