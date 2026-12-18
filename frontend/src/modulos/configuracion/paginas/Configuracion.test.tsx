import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { obtenerCertificados } from '../../../compartido/certificados/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { modulosDePrueba } from '../../../pruebas/modulos.ts'
import { matrizDePrueba } from '../../../pruebas/permisos.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  listarBitacora,
  listarFuncionesAsignables,
  listarModulos,
  listarSeries,
  listarSucursales,
  listarTodasLasSucursales,
  listarUsuarios,
  obtenerEmpresa,
  obtenerFiltrosDeBitacora,
  obtenerPermisos,
} from '../api.ts'
import Configuracion from './Configuracion.tsx'

vi.mock('../api.ts', () => ({
  obtenerPermisos: vi.fn(),
  cambiarPermisos: vi.fn(),
  listarUsuarios: vi.fn(),
  listarFuncionesAsignables: vi.fn(),
  listarBitacora: vi.fn(),
  obtenerFiltrosDeBitacora: vi.fn(),
  listarModulos: vi.fn(),
  cambiarModulo: vi.fn(),
  obtenerEmpresa: vi.fn(),
  listarSucursales: vi.fn(),
  listarTodasLasSucursales: vi.fn(),
  listarSeries: vi.fn(),
  crearSerie: vi.fn(),
  cambiarPrefijoDeSerie: vi.fn(),
  elegirSeriePredeterminada: vi.fn(),
  desactivarSerie: vi.fn(),
  activarSerie: vi.fn(),
}))

vi.mock('../../../compartido/certificados/api.ts', () => ({
  CONSULTA_DE_CERTIFICADOS: ['certificados'],
  obtenerCertificados: vi.fn(),
}))

const renderEn = (ruta: string, estado = conSesion()) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter initialEntries={[ruta]}>
        <Routes>
          <Route path="/configuracion/*" element={<Configuracion />} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )

describe('Configuracion', () => {
  beforeEach(() => {
    vi.mocked(obtenerPermisos).mockReset().mockResolvedValue(matrizDePrueba())
    vi.mocked(listarUsuarios).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
    vi.mocked(listarFuncionesAsignables).mockReset().mockResolvedValue([])
    vi.mocked(listarBitacora).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
    vi.mocked(obtenerFiltrosDeBitacora).mockReset().mockResolvedValue({ personas: [], acciones: [] })
    vi.mocked(obtenerEmpresa).mockReset().mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    vi.mocked(obtenerCertificados).mockReset().mockResolvedValue({ csd: null, eFirma: null })
    vi.mocked(listarSucursales).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
    vi.mocked(listarTodasLasSucursales).mockReset().mockResolvedValue([])
    vi.mocked(listarSeries).mockReset().mockResolvedValue({ elementos: [], siguienteCursor: null })
    vi.mocked(listarModulos).mockReset().mockResolvedValue(modulosDePrueba())
  })

  it('a Dirección le muestra Empresa, Sucursales, Series de folios, CSD y e.firma, Usuarios, Funciones y permisos, Módulos y Bitácora', () => {
    renderEn('/configuracion')

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(screen.getAllByRole('link').map((l) => [l.textContent, l.getAttribute('href')])).toEqual([
      ['Empresa', '/configuracion/empresa'],
      ['Sucursales', '/configuracion/sucursales'],
      ['Series de folios', '/configuracion/series'],
      ['CSD y e.firma', '/configuracion/certificados'],
      ['Usuarios', '/configuracion/usuarios'],
      ['Funciones y permisos', '/configuracion/permisos'],
      ['Módulos', '/configuracion/modulos'],
      ['Bitácora', '/configuracion/bitacora'],
    ])
  })

  it('con solo AdministrarUsuarios muestra solo Usuarios', () => {
    renderEn('/configuracion', conSesion({ permisos: ['AdministrarUsuarios'] }))

    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Usuarios'])
  })

  it('con AdministrarUsuarios abre Usuarios', async () => {
    renderEn('/configuracion/usuarios', conSesion({ permisos: ['AdministrarUsuarios'] }))

    expect(await screen.findByRole('heading', { name: 'Usuarios' })).toBeInTheDocument()
    expect(listarUsuarios).toHaveBeenCalled()
  })

  it('con solo EditarDatosDePersonas muestra y abre Usuarios (RF-NUC-11)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['EditarDatosDePersonas'] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Usuarios'])

    fireEvent.click(screen.getByRole('link', { name: 'Usuarios' }))

    expect(await screen.findByRole('heading', { name: 'Usuarios' })).toBeInTheDocument()
    expect(listarUsuarios).toHaveBeenCalled()
  })

  it('sin AdministrarUsuarios ni EditarDatosDePersonas, ir directo a Usuarios regresa a Configuración', () => {
    renderEn('/configuracion/usuarios', conSesion({ permisos: ['ConfigurarPermisos'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(listarUsuarios).not.toHaveBeenCalled()
  })

  it('sin ConfigurarPermisos no muestra la sección', () => {
    renderEn('/configuracion', conSesion({ permisos: ['VerBitacora'] }))

    expect(screen.queryByRole('link', { name: 'Funciones y permisos' })).not.toBeInTheDocument()
  })

  it('con ConfigurarPermisos abre Funciones y permisos', async () => {
    renderEn('/configuracion/permisos')

    expect(await screen.findByRole('combobox', { name: 'Función' })).toBeInTheDocument()
  })

  it('sin ConfigurarPermisos, ir directo a la matriz regresa a Configuración', () => {
    renderEn('/configuracion/permisos', conSesion({ permisos: ['VerBitacora'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(obtenerPermisos).not.toHaveBeenCalled()
  })

  it('sin sesión no muestra secciones', () => {
    renderEn('/configuracion/permisos', { tipo: 'cargando' })

    expect(screen.queryByRole('link')).not.toBeInTheDocument()
    expect(obtenerPermisos).not.toHaveBeenCalled()
  })

  it('una subruta desconocida regresa a Configuración', () => {
    renderEn('/configuracion/no-existe')

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
  })

  it('con solo VerBitacora muestra y abre la Bitácora (RF-NUC-05)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['VerBitacora'] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Bitácora'])
    screen.getByRole('link', { name: 'Bitácora' }).click()

    expect(await screen.findByRole('heading', { name: 'Bitácora' })).toBeInTheDocument()
    expect(listarBitacora).toHaveBeenCalled()
  })

  it('sin VerBitacora, ir directo a la Bitácora regresa a Configuración', () => {
    renderEn('/configuracion/bitacora', conSesion({ permisos: ['AdministrarUsuarios'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(listarBitacora).not.toHaveBeenCalled()
  })

  it('con AdministrarModulos muestra y abre Módulos (RF-NUC-13)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['AdministrarModulos'] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Módulos'])
    fireEvent.click(screen.getByRole('link', { name: 'Módulos' }))

    expect(await screen.findByRole('listitem', { name: 'Comercial' })).toBeInTheDocument()
    expect(listarModulos).toHaveBeenCalled()
  })

  it('sin AdministrarModulos, ir directo a Módulos regresa a Configuración', () => {
    renderEn('/configuracion/modulos', conSesion({ permisos: ['VerBitacora'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(listarModulos).not.toHaveBeenCalled()
  })

  it('con ConfigurarEmpresa muestra y abre Empresa (RF-NUC-06)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['ConfigurarEmpresa'] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Empresa', 'Sucursales'])
    fireEvent.click(screen.getByRole('link', { name: 'Empresa' }))

    expect(await screen.findByRole('heading', { name: 'Empresa' })).toBeInTheDocument()
    expect(obtenerEmpresa).toHaveBeenCalled()
  })

  it('sin ConfigurarEmpresa, ir directo a Empresa regresa a Configuración', () => {
    renderEn('/configuracion/empresa', conSesion({ permisos: ['AdministrarUsuarios'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(obtenerEmpresa).not.toHaveBeenCalled()
  })

  it('con ConfigurarEmpresa abre Sucursales (RF-NUC-14)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['ConfigurarEmpresa'] }))
    fireEvent.click(screen.getByRole('link', { name: 'Sucursales' }))

    expect(await screen.findByRole('heading', { name: 'Sucursales' })).toBeInTheDocument()
    expect(listarSucursales).toHaveBeenCalled()
  })

  it('sin ConfigurarEmpresa, ir directo a Sucursales regresa a Configuración', () => {
    renderEn('/configuracion/sucursales', conSesion({ permisos: ['AdministrarUsuarios'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(listarSucursales).not.toHaveBeenCalled()
  })

  it('con AdministrarSeries muestra y abre Series de folios (RF-NUC-09)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['AdministrarSeries'] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['Series de folios'])
    fireEvent.click(screen.getByRole('link', { name: 'Series de folios' }))

    expect(await screen.findByRole('heading', { name: 'Series de folios' })).toBeInTheDocument()
    expect(listarSeries).toHaveBeenCalled()
  })

  it('sin AdministrarSeries, ir directo a Series regresa a Configuración', () => {
    renderEn('/configuracion/series', conSesion({ permisos: ['ConfigurarEmpresa'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(listarSeries).not.toHaveBeenCalled()
  })

  it('con ConfigurarCertificados muestra y abre CSD y e.firma (RF-NUC-07)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['ConfigurarCertificados'] }))
    expect(screen.getAllByRole('link').map((l) => l.textContent)).toEqual(['CSD y e.firma'])
    fireEvent.click(screen.getByRole('link', { name: 'CSD y e.firma' }))

    expect(await screen.findByRole('heading', { name: 'CSD y e.firma' })).toBeInTheDocument()
    expect(obtenerCertificados).toHaveBeenCalled()
  })

  it('sin ConfigurarCertificados, ir directo a CSD y e.firma regresa a Configuración', () => {
    renderEn('/configuracion/certificados', conSesion({ permisos: ['ConfigurarEmpresa'] }))

    expect(screen.getByRole('heading', { name: 'Configuración' })).toBeInTheDocument()
    expect(obtenerCertificados).not.toHaveBeenCalled()
  })
})
