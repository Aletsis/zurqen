/** Lo que la pantalla de Empresa revisa del logotipo (RF-NUC-10), sin React para probarlo aparte. */

export const BYTES_MAXIMOS_DEL_LOGOTIPO = 1024 * 1024

/** Por qué no conviene ni enviar ese archivo, o null; el servidor revisa además el contenido (RF-NUC-10). */
export function problemaDelLogotipo(archivo: { type: string; size: number }): string | null {
  if (archivo.type !== 'image/png' && archivo.type !== 'image/jpeg') return 'El logotipo debe ser una imagen PNG o JPEG.'
  return archivo.size > BYTES_MAXIMOS_DEL_LOGOTIPO ? 'El logotipo no puede pesar más de 1 MB.' : null
}
