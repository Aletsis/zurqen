import { fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import { ConContexto } from '../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../pruebas/sesion.ts'
import PaginaConSecciones, { type GrupoDeSecciones } from './PaginaConSecciones.tsx'

const GRUPOS: readonly GrupoDeSecciones[] = [
  {
    nombre: 'Personas',
    secciones: [
      { ruta: 'usuarios', nombre: 'Usuarios', permisos: ['AdministrarUsuarios'], pagina: () => <h1>Página de usuarios</h1> },
      { ruta: 'permisos', nombre: 'Permisos', permisos: ['ConfigurarPermisos'], pagina: () => <h1>Página de permisos</h1> },
    ],
  },
  {
    nombre: 'Sistema',
    secciones: [
      { ruta: 'bitacora', nombre: 'Bitácora', permisos: ['VerBitacora'], pagina: () => <h1>Página de bitácora</h1> },
    ],
  },
]

const renderEn = (ruta: string, estado = conSesion()) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter initialEntries={[ruta]}>
        <Routes>
          <Route path="/ajustes/*" element={<PaginaConSecciones ruta="/ajustes" nombre="Ajustes" grupos={GRUPOS} />} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )

const titulo = () => screen.getByRole('heading', { level: 1 }).textContent
const submenu = () => screen.getByRole('navigation', { name: 'Ajustes' })
const grupo = (name: string) => screen.getByRole('button', { name })
const abierta = (name: string) => screen.queryByRole('list', { name })

describe('PaginaConSecciones (RF-NUC-03)', () => {
  it('cada grupo es un botón que despliega sus secciones, uno a la vez', () => {
    renderEn('/ajustes/usuarios')
    expect(within(submenu()).getAllByRole('button').map((b) => b.textContent)).toEqual(['Personas', 'Sistema'])
    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(grupo('Personas')).toHaveAttribute('aria-expanded', 'false')

    fireEvent.click(grupo('Personas'))

    expect(grupo('Personas')).toHaveAttribute('aria-expanded', 'true')
    expect(grupo('Personas')).toHaveAttribute('aria-controls', abierta('Personas')!.id)
    expect(screen.getAllByRole('link').map((l) => [l.textContent, l.getAttribute('href')])).toEqual([
      ['Usuarios', '/ajustes/usuarios'],
      ['Permisos', '/ajustes/permisos'],
    ])

    fireEvent.click(grupo('Sistema'))

    expect(abierta('Personas')).not.toBeInTheDocument()
    expect(abierta('Sistema')).toBeInTheDocument()
    expect(abierta('Sistema')!.id).not.toBe(grupo('Personas').getAttribute('aria-controls'))
  })

  it('el botón también cierra su lista', () => {
    renderEn('/ajustes/usuarios')

    fireEvent.click(grupo('Personas'))
    fireEvent.click(grupo('Personas'))

    expect(abierta('Personas')).not.toBeInTheDocument()
  })

  it('al elegir una sección la abre, cierra la lista y marca su grupo', () => {
    renderEn('/ajustes/usuarios')
    expect(grupo('Personas')).toHaveClass('active')
    expect(grupo('Sistema')).not.toHaveClass('active')

    fireEvent.click(grupo('Sistema'))
    fireEvent.click(screen.getByRole('link', { name: 'Bitácora' }))

    expect(titulo()).toBe('Página de bitácora')
    expect(abierta('Sistema')).not.toBeInTheDocument()
    expect(grupo('Sistema')).toHaveClass('active')
    expect(grupo('Personas')).not.toHaveClass('active')
    fireEvent.click(grupo('Sistema'))
    expect(screen.getByRole('link', { current: 'page' })).toHaveTextContent('Bitácora')
  })

  it('Escape cierra la lista y regresa el foco a su botón', () => {
    renderEn('/ajustes/usuarios')
    fireEvent.click(grupo('Personas'))
    const enlace = screen.getByRole('link', { name: 'Permisos' })
    enlace.focus()

    fireEvent.keyDown(enlace, { key: 'a' })
    expect(abierta('Personas')).toBeInTheDocument()
    fireEvent.keyDown(enlace, { key: 'Escape' })

    expect(abierta('Personas')).not.toBeInTheDocument()
    expect(grupo('Personas')).toHaveFocus()
  })

  it('Escape en un grupo cerrado no mueve el foco ni cierra otro', () => {
    renderEn('/ajustes/usuarios')
    fireEvent.click(grupo('Personas'))

    fireEvent.keyDown(grupo('Sistema'), { key: 'Escape' })

    expect(abierta('Personas')).toBeInTheDocument()
    expect(grupo('Sistema')).not.toHaveFocus()
  })

  it.each(['pointerDown', 'focusIn'] as const)('se cierra con %s fuera del submenú, no dentro', (evento) => {
    renderEn('/ajustes/usuarios')
    fireEvent.click(grupo('Personas'))

    fireEvent[evento](screen.getByRole('link', { name: 'Permisos' }))
    expect(abierta('Personas')).toBeInTheDocument()
    fireEvent[evento](screen.getByRole('heading', { level: 1 }))

    expect(abierta('Personas')).not.toBeInTheDocument()
  })

  it.each(['/ajustes', '/ajustes/no-existe'])('%s lleva a la primera sección', (ruta) => {
    renderEn(ruta)

    expect(titulo()).toBe('Página de usuarios')
  })

  it('con un solo grupo visible, sus secciones van directo en la barra', () => {
    renderEn('/ajustes/bitacora', conSesion({ permisos: ['AdministrarUsuarios', 'ConfigurarPermisos'] }))

    expect(titulo()).toBe('Página de usuarios')
    expect(within(submenu()).queryByRole('button')).not.toBeInTheDocument()
    expect(within(submenu()).getAllByRole('link').map((l) => l.textContent)).toEqual(['Usuarios', 'Permisos'])
  })

  it('no muestra las secciones sin permiso', () => {
    renderEn('/ajustes', conSesion({ permisos: ['ConfigurarPermisos', 'VerBitacora'] }))

    fireEvent.click(grupo('Personas'))

    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Permisos'])
  })

  it('con una sola sección la abre sin submenú', () => {
    renderEn('/ajustes', conSesion({ permisos: ['VerBitacora'] }))

    expect(titulo()).toBe('Página de bitácora')
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
  })

  it('sin permiso para ninguna lo explica', () => {
    renderEn('/ajustes', conSesion({ permisos: ['VerFacturas'] }))

    expect(titulo()).toBe('Ajustes')
    expect(
      screen.getByText('Tus funciones no te dan acceso a nada de Ajustes. Si lo necesitas, pídelo a alguien de Dirección.'),
    ).toBeInTheDocument()
  })

  it('sin sesión no muestra nada', () => {
    const { container } = renderEn('/ajustes', { tipo: 'cargando' })

    expect(container).toBeEmptyDOMElement()
  })
})
