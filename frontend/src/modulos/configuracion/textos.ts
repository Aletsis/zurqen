/** Datos del módulo que usan su definición y sus páginas (separados para no importarse en círculo). */
export const CONFIGURACION = {
  ruta: '/configuracion',
  nombre: 'Configuración',
  descripcion: 'Datos fiscales de la empresa, sucursales, usuarios y funciones, series de folios, CSD, e.firma, PAC, textos del PDF y logotipo.',
} as const

/** Ayuda de una casilla con candado en Funciones y permisos (S1, D5). */
export const CANDADO = 'Con candado: Dirección siempre lo conserva para que nadie quede fuera de ZURQEN.'

/**
 * Cómo se lee cada acción de la bitácora (RF-NUC-05). Una acción que no está aquí (por ejemplo, de un módulo nuevo) se
 * muestra con su clave, así que agregarla al backend no rompe la pantalla.
 */
export const ACCIONES_DE_BITACORA: Readonly<Record<string, string>> = {
  'sesion.iniciada': 'Inicio de sesión',
  'sesion.cerrada': 'Cierre de sesión',
  'sesion.cuenta-bloqueada': 'Cuenta bloqueada',
  'segundo-factor.activacion-iniciada': 'Activación del segundo factor iniciada',
  'segundo-factor.activado': 'Segundo factor activado',
  'segundo-factor.restablecido': 'Segundo factor restablecido',
  'permisos.cambiados': 'Permisos cambiados',
  'funcion.creada': 'Función agregada',
  'funcion.renombrada': 'Función renombrada',
  'funcion.eliminada': 'Función eliminada',
  'usuario.creado': 'Persona dada de alta',
  'usuario.editado': 'Datos de la persona cambiados',
  // Antes del PR 10 del S1 las funciones se registraban aparte; esos registros se conservan.
  'usuario.funciones-cambiadas': 'Funciones cambiadas',
  'usuario.desactivado': 'Persona desactivada',
  'usuario.contrasena-restablecida': 'Contraseña restablecida',
  'usuario.contrasena-cambiada': 'Contraseña cambiada',
  'empresa.creada': 'Empresa dada de alta',
  'empresa.ajustes-cambiados': 'Ajustes de la empresa cambiados',
  'empresa.datos-fiscales-cambiados': 'Datos fiscales cambiados',
  'empresa.logotipo-cambiado': 'Logotipo cambiado',
  'sucursal.creada': 'Sucursal agregada',
  'sucursal.editada': 'Datos de la sucursal cambiados',
  'sucursal.activada': 'Sucursal activada',
  'sucursal.desactivada': 'Sucursal desactivada',
  'csd.registrado': 'CSD registrado',
  'csd.reemplazado': 'CSD reemplazado',
  'efirma.registrada': 'e.firma registrada',
  'efirma.reemplazada': 'e.firma reemplazada',
  'serie.creada': 'Serie de folios creada',
  'serie.editada': 'Prefijo de la serie cambiado',
  'serie.activada': 'Serie de folios activada',
  'serie.desactivada': 'Serie de folios desactivada',
  'serie.predeterminada-elegida': 'Serie predeterminada cambiada',
  'cliente.creado': 'Cliente dado de alta',
  'cliente.editado': 'Datos del cliente cambiados',
  'cliente.desactivado': 'Cliente dado de baja',
  'direccion_de_cliente.creada': 'Dirección de cliente agregada',
  'direccion_de_cliente.editada': 'Dirección de cliente cambiada',
  'direccion_de_cliente.predeterminada': 'Dirección predeterminada de cliente cambiada',
  'direccion_de_cliente.desactivada': 'Dirección de cliente dada de baja',
  'producto.creado': 'Producto o servicio dado de alta',
  'producto.editado': 'Datos del producto o servicio cambiados',
  'producto.precio-cambiado': 'Precio del producto o servicio cambiado',
  'producto.desactivado': 'Producto o servicio dado de baja',
  'factura.creada': 'Factura capturada',
  'factura.editada': 'Factura cambiada',
  'factura.eliminada': 'Borrador de factura eliminado',
  'factura.emitida': 'Factura enviada a timbrar',
  'factura.timbrada': 'Factura timbrada',
  'factura.rechazada': 'Factura rechazada por el PAC',
  'factura.vencida': 'Factura vencida sin timbrar',
  'factura.sin-timbre': 'Factura vencida: se confirmó que no se timbró',
  'factura.reintentada': 'Timbrado reintentado',
  'factura.descartada': 'Factura descartada',
  'pac.configurado': 'PAC configurado',
  'pac.detenido': 'Timbrado detenido',
  'pac.reanudado': 'Timbrado reanudado',
  'pac.credenciales-borradas': 'Credenciales del PAC anterior borradas',
  'textos-del-pdf.cambiados': 'Textos del PDF cambiados',
  'modulo.activado': 'Módulo activado',
  'modulo.desactivado': 'Módulo desactivado',
}

export const nombreDeAccion = (accion: string) => ACCIONES_DE_BITACORA[accion] ?? accion
