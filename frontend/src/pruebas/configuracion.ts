// Se carga antes de cada archivo de pruebas: agrega los matchers de jest-dom (toBeInTheDocument, etc.)
// y desmonta lo renderizado entre pruebas.
import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'

afterEach(cleanup)

// jsdom no implementa los diálogos modales del navegador. Este sustituto solo abre y cierra; el foco atrapado, el
// fondo inerte y Esc son del navegador y se revisan en la prueba en el navegador (Esc se simula con el evento cancel).
// Las pruebas con `@vitest-environment node` no tienen DOM.
if (typeof HTMLDialogElement !== 'undefined' && !HTMLDialogElement.prototype.showModal) {
  HTMLDialogElement.prototype.showModal = function (this: HTMLDialogElement) {
    this.setAttribute('open', '')
  }
  HTMLDialogElement.prototype.close = function (this: HTMLDialogElement) {
    this.removeAttribute('open')
  }
}
