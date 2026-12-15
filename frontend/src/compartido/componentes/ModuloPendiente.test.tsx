import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import ModuloPendiente from './ModuloPendiente.tsx'

describe('ModuloPendiente', () => {
  it('explica en qué versión y sprints llega el módulo', () => {
    render(<ModuloPendiente nombre="Impuestos" descripcion="ISR e IVA." version="V1" sprints="S5 y S6" />)

    expect(screen.getByRole('heading', { name: 'Impuestos' })).toBeInTheDocument()
    expect(screen.getByText('ISR e IVA.')).toHaveClass('subtitle')
    expect(screen.getByText('Este módulo llega en la V1, en los sprints S5 y S6.')).toBeInTheDocument()
  })
})
