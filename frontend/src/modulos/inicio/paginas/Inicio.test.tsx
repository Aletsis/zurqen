import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { obtenerCertificados } from '../../../compartido/certificados/api.ts'
import type { DefinicionDeModulo } from '../../../compartido/modulos/definicion.ts'
import type { EstadoDeSesion } from '../../../compartido/sesion/contexto.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { certificadoDePrueba } from '../../../pruebas/certificados.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import Inicio from './Inicio.tsx'

vi.mock('../../../compartido/certificados/api.ts', () => ({
  CONSULTA_DE_CERTIFICADOS: ['certificados'],
  obtenerCertificados: vi.fn(),
}))
const certificados = vi.mocked(obtenerCertificados)

const pagina = () => null
const MODULOS: readonly DefinicionDeModulo[] = [
  { clave: 'ventas', ruta: '/ventas', nombre: 'Ventas', descripcion: 'Clientes y precios.', pagina },
  { clave: 'cobros', ruta: '/cobros', nombre: 'Cobros', descripcion: 'Lo que te deben.', pagina, contador: () => <b>3</b> },
]

const renderizar = (modulos = MODULOS, estado: EstadoDeSesion = conSesion()) =>
  render(
    <ConContexto valor={contextoFalso(estado)}>
      <MemoryRouter>
        <Inicio modulos={modulos} />
      </MemoryRouter>
    </ConContexto>,
  )

describe('Inicio', () => {
  beforeEach(() => void certificados.mockReset().mockResolvedValue({ csd: null, eFirma: null }))

  it('dice en qué empresa se trabaja y lleva a cada módulo, con lo que espera atención', () => {
    renderizar()

    expect(screen.getByRole('heading', { level: 1, name: 'Inicio' })).toBeInTheDocument()
    expect(screen.getByText('Hola, Ana López. Estás trabajando en ABC SA DE CV.')).toBeInTheDocument()
    const accesos = within(screen.getByRole('list', { name: 'Tus módulos' })).getAllByRole('listitem')
    expect(accesos.map((a) => a.textContent)).toEqual(['VentasClientes y precios.', 'Cobros3Lo que te deben.'])
    expect(within(accesos[1]).getByRole('link', { name: 'Cobros' })).toHaveAttribute('href', '/cobros')
    expect(screen.queryByText(/ningún módulo/)).not.toBeInTheDocument()
  })

  it('a quien no puede abrir ninguno le dice a quién pedirlo', () => {
    renderizar([])

    expect(
      screen.getByText('Tus funciones todavía no te dan acceso a ningún módulo. Pídelo a alguien de Dirección.'),
    ).toBeInTheDocument()
    expect(screen.queryByRole('list')).not.toBeInTheDocument()
  })

  it('sin sesión no muestra nada', () => {
    const { container } = renderizar(MODULOS, { tipo: 'cargando' })

    expect(container).toBeEmptyDOMElement()
  })

  it('avisa si el CSD está por vencer (RF-NUC-07)', async () => {
    certificados.mockResolvedValue({
      csd: certificadoDePrueba({ estado: 'PorVencer', diasParaVencer: 0 }),
      eFirma: null,
    })

    renderizar()

    expect(await screen.findByRole('status')).toHaveTextContent('El CSD vence hoy.')
  })
})
