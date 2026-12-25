import { fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { obtenerCertificados } from '../../../compartido/certificados/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { modulosDePrueba } from '../../../pruebas/modulos.ts'
import { matrizDePrueba } from '../../../pruebas/permisos.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { obtenerPac, obtenerTextosDelPdf } from '../../facturacion/api.ts'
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

vi.mock('../../facturacion/api.ts', () => ({ obtenerPac: vi.fn(), obtenerTextosDelPdf: vi.fn() }))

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
    vi.mocked(obtenerPac).mockReset().mockResolvedValue({ proveedores: [], cuenta: null })
    const oculto = { mostrar: false, texto: null }
    vi.mocked(obtenerTextosDelPdf)
      .mockReset()
      .mockResolvedValue({ mostrarObservaciones: true, fijo: oculto, deContado: oculto, deCredito: oculto })
    vi.mocked(listarModulos).mockReset().mockResolvedValue(modulosDePrueba())
  })

  it('a Dirección le muestra todas las secciones, por grupo', async () => {
    renderEn('/configuracion/bitacora')

    const submenu = screen.getByRole('navigation', { name: 'Configuración' })
    expect(
      within(submenu)
        .getAllByRole('button')
        .map((g) => {
          fireEvent.click(g)
          return [
            g.textContent,
            ...within(submenu)
              .getAllByRole('link')
              .map((l) => `${l.textContent} ${l.getAttribute('href')}`),
          ]
        }),
    ).toEqual([
      ['Empresa', 'Datos fiscales y logotipo /configuracion/empresa', 'Sucursales /configuracion/sucursales'],
      [
        'Facturación',
        'CSD y e.firma /configuracion/certificados',
        'Series de folios /configuracion/series',
        'PAC /configuracion/pac',
        'Textos del PDF /configuracion/textos-del-pdf',
      ],
      [
        'Personas y accesos',
        'Usuarios /configuracion/usuarios',
        'Funciones y permisos /configuracion/permisos',
        'Número de empleado obligatorio /configuracion/numero-de-empleado',
      ],
      ['Sistema', 'Módulos /configuracion/modulos', 'Bitácora /configuracion/bitacora'],
    ])
    expect(await screen.findByRole('heading', { name: 'Bitácora' })).toBeInTheDocument()
  })

  it('con ConfigurarEmpresa lleva a los datos de la empresa y muestra lo que puede cambiar (RF-NUC-06, RF-NUC-14)', async () => {
    renderEn('/configuracion', conSesion({ permisos: ['ConfigurarEmpresa'] }))

    expect(await screen.findByRole('heading', { name: 'Datos fiscales y logotipo' })).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: /^(Empresa|Facturación|Personas y accesos|Sistema)$/ }).map((b) => b.textContent)).toEqual([
      'Empresa',
      'Personas y accesos',
    ])
  })

  it.each([
    ['ConfigurarEmpresa', 'sucursales', 'Sucursales'],
    ['ConfigurarEmpresa', 'numero-de-empleado', 'Número de empleado obligatorio'],
    ['ConfigurarCertificados', 'certificados', 'CSD y e.firma'],
    ['AdministrarSeries', 'series', 'Series de folios'],
    ['ConfigurarPac', 'pac', 'PAC'],
    ['ConfigurarTextosDelPdf', 'textos-del-pdf', 'Textos del PDF'],
    ['AdministrarUsuarios', 'usuarios', 'Usuarios'],
    ['EditarDatosDePersonas', 'usuarios', 'Usuarios'],
    ['ConfigurarPermisos', 'permisos', 'Funciones y permisos'],
    ['AdministrarModulos', 'modulos', 'Módulos'],
    ['VerBitacora', 'bitacora', 'Bitácora'],
  ] as const)('con solo %s abre %s', async (permiso, ruta, titulo) => {
    renderEn(`/configuracion/${ruta}`, conSesion({ permisos: [permiso] }))

    expect(await screen.findByRole('heading', { level: 1, name: titulo })).toBeInTheDocument()
  })

  it.each([
    ['empresa', obtenerEmpresa],
    ['sucursales', listarSucursales],
    ['certificados', obtenerCertificados],
    ['series', listarSeries],
    ['pac', obtenerPac],
    ['textos-del-pdf', obtenerTextosDelPdf],
    ['usuarios', listarUsuarios],
    ['permisos', obtenerPermisos],
    ['modulos', listarModulos],
  ])('sin su permiso, ir directo a %s lleva a lo que sí puede ver', async (ruta, leer) => {
    renderEn(`/configuracion/${ruta}`, conSesion({ permisos: ['VerBitacora'] }))

    expect(await screen.findByRole('heading', { name: 'Bitácora' })).toBeInTheDocument()
    expect(leer).not.toHaveBeenCalled()
  })

  it('sin VerBitacora, ir directo a la Bitácora no la lee', async () => {
    renderEn('/configuracion/bitacora', conSesion({ permisos: ['AdministrarUsuarios'] }))

    expect(await screen.findByRole('heading', { name: 'Usuarios' })).toBeInTheDocument()
    expect(listarBitacora).not.toHaveBeenCalled()
  })
})
