# Deuda técnica para la demo

Inventario de T1 sobre aa0973f. Las prioridades expresan el riesgo para la demostración o para el salto a datos comerciales.

| ID | Prioridad | Evidencia y riesgo | Revisión y salida |
|---|---|---|---|
| DT-01 | Alta | S3 dejó límites, excepciones y selección manual sin cobertura permanente del reloj. | Resuelta localmente en [S6 T2](SPRINT-06.md) con Vitest y Playwright. |
| DT-02 | Alta | El YAML de partida compilaba y ejecutaba Playwright sin Vitest. | Paso añadido en S6 T2 para PR y merge_group. Ejecución remota por confirmar. |
| DT-03 | Alta | Los ensayos del visor de S4 fueron temporales. | Resuelta en T3 con 16 ejecuciones de galería. |
| DT-04 | Media | S4 registró 28 observaciones de diseño. | Revisadas y clasificadas en [T4](SPRINT-06.md). El informe automático histórico sigue abierto. |
| DT-05 | Alta | CLS medido puntualmente en S4. | T5 añadió controles permanentes para carta y galería a cuatro anchos. |
| DT-06 | Media | Las pruebas locales simulan tamaños, no teléfonos físicos ni lectores de pantalla. | S6 T4 y T7, registrar dispositivos realmente probados. |
| DT-07 | Media | Dependencia del número de controles en Inicio y conversión duplicada de hora. | Resuelta en T5 con tabulación inversa y una única conversión. |
| DT-08 | Alta | Datos de muestra separados, pero la carta aún no consume el contrato público. | S6 T6, definir visibilidad y separación del DTO de publicación. |
| DT-09 | Alta | Solo existe /api/health. Falta definir autoridad para excepciones, conflictos y lotes. | S6 T6, decisiones y casos de aceptación para S7–S10. |
| DT-10 | Media | El YAML define las comprobaciones. No se ha verificado el bloqueo de un PR fallido. | S6 T8, distinguir evidencia de ejecución y protección de rama. |
