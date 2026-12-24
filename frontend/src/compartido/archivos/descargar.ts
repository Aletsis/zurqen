/** Le entrega a la persona un archivo que ya llegó, con ese nombre. */
export function descargar(archivo: Blob, nombre: string): void {
  const url = URL.createObjectURL(archivo)
  const enlace = document.createElement('a')
  enlace.href = url
  enlace.download = nombre
  enlace.click()
  // Safari lee el archivo después del clic: sin este margen lo encontraría ya liberado.
  setTimeout(() => URL.revokeObjectURL(url), 60_000)
}
