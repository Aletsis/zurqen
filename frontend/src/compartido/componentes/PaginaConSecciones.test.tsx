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
const selector = () => screen.getByRole('combobox', { name: 'Sección de Ajustes' })

describe('PaginaConSecciones (RF-NUC-03)', () => {
  it('junta las secciones por grupo, en la lista y en el selector', () => {
    renderEn('/ajustes/usuarios')

    const personas = within(submenu()).getByRole('region', { name: 'Personas' })
    expect(within(personas).getByRole('heading', { name: 'Personas' })).toBeInTheDocument()
    expect(within(personas).getAllByRole('link').map((l) => [l.textContent, l.getAttribute('href')])).toEqual([
      ['Usuarios', '/ajustes/usuarios'],
      ['Permisos', '/ajustes/permisos'],
    ])
    const grupo = within(selector()).getByRole('group', { name: 'Sistema' })
    expect(within(grupo).getAllByRole('option').map((o) => o.textContent)).toEqual(['Bitácora'])
  })

  it('el submenú sigue a la vista al cambiar de sección y marca la actual', () => {
    renderEn('/ajustes/usuarios')

    fireEvent.click(within(submenu()).getByRole('link', { name: 'Bitácora' }))

    expect(titulo()).toBe('Página de bitácora')
    expect(within(submenu()).getByRole('link', { current: 'page' })).toHaveTextContent('Bitácora')
    expect(selector()).toHaveValue('/ajustes/bitacora')
  })

  it('el selector también cambia de sección', () => {
    renderEn('/ajustes/usuarios')

    fireEvent.change(selector(), { target: { value: '/ajustes/permisos' } })

    expect(titulo()).toBe('Página de permisos')
  })

  it.each(['/ajustes', '/ajustes/no-existe'])('%s lleva a la primera sección', (ruta) => {
    renderEn(ruta)

    expect(titulo()).toBe('Página de usuarios')
  })

  it('no muestra las secciones sin permiso ni los grupos que quedan vacíos', () => {
    renderEn('/ajustes/bitacora', conSesion({ permisos: ['AdministrarUsuarios', 'ConfigurarPermisos'] }))

    expect(titulo()).toBe('Página de usuarios')
    expect(within(submenu()).getAllByRole('region').map((r) => r.getAttribute('aria-label'))).toEqual(['Personas'])
  })

  it('con una sola sección la abre sin submenú', () => {
    renderEn('/ajustes', conSesion({ permisos: ['VerBitacora'] }))

    expect(titulo()).toBe('Página de bitácora')
    expect(screen.queryByRole('navigation')).not.toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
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
