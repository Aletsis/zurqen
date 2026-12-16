# Documentación de ZURQEN

Documento de diseño del 15 de diciembre de 2026, en Markdown para leerlo y revisarlo junto al código.

| Documento | Contenido |
| --- | --- |
| [Diseño](diseno.md) | Resumen y alcance, stack, arquitectura, módulos funcionales, modelo de datos, seguridad, roadmap y decisiones abiertas |
| [Arquitectura y sprints](arquitectura-y-sprints.md) | Monolito modular, reglas de dependencia, eventos, estructura de la solución, convenciones, proceso de trabajo y plan de sprints |
| [PRD](prd.md) | Requisitos de producto: problema, usuarios, objetivos, alcance por versión e historias de usuario (`HU-*`) |
| [SRS](srs.md) | Requisitos de software verificables (ISO/IEC/IEEE 29148): funcionales (`RF-*`), interfaces externas y no funcionales (`RNF-*`) |
| [S1 · Acceso seguro](sprints/s1-acceso-seguro.md) | Plan de trabajo del sprint 1 (15 al 23 de diciembre de 2026): decisiones, plan por día, PRs y demo |
| [S2 · Datos para facturar](sprints/s2-datos-para-facturar.md) | Plan de trabajo del sprint 2 (28 de diciembre de 2026 al 11 de enero de 2027): decisiones, plan por día, PRs y demo |

Los requisitos se citan por su ID en PRs, commits y pruebas (por ejemplo `RF-NUC-04` o `RNF-SEG-02`).

## Cómo se mantienen

- Un cambio de alcance, de requisito o de convención se hace en el mismo PR que el código que lo implementa,
  para que la documentación y el código no se separen.
- Los diagramas están en [Mermaid](https://mermaid.js.org/), que GitHub dibuja directamente.
