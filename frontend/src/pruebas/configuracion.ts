// Se carga antes de cada archivo de pruebas: agrega los matchers de jest-dom (toBeInTheDocument, etc.)
// y desmonta lo renderizado entre pruebas.
import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'

afterEach(cleanup)
