## Qué cambia

<!-- Resumen breve y requisitos que cubre: HU-*, RF-*, RNF-*. -->

## Lista de autorrevisión (Definition of Done)

- [ ] Pruebas de la regla nueva: dominio con unitarias, persistencia contra PostgreSQL real.
- [ ] Cobertura y puntaje de mutación de al menos 80 % en backend y frontend (RNF-MAN-02), sin bajar umbrales ni excluir código escrito a mano.
- [ ] Cada tabla nueva tiene `empresa_id`, RLS con `FORCE`, permisos a `zurqen_app` y prueba de aislamiento.
- [ ] Migraciones creadas y aplicadas; ninguna edita un CFDI timbrado ni una póliza contabilizada.
- [ ] Endpoints en `/api/v1/<modulo>/...` con `Produces*`; `backend/openapi/v1.json` y los tipos del frontend regenerados.
- [ ] Errores esperados como `Resultado` (400/404/409/422 con ProblemDetails), no como excepciones.
- [ ] Dinero en `decimal`/`numeric`, montos como texto en JSON; ningún `double`/`float`.
- [ ] Sin secretos en el código ni en `appsettings`.
- [ ] Textos, mensajes y comentarios en español de México.
- [ ] Probado en el navegador.

## Cómo probarlo

<!-- Pasos para la demo o la revisión. -->
