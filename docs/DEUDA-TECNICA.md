# Deuda técnica para la demo

Inventario de T1 sobre aa0973f. Las prioridades expresan el riesgo para la demostración o para el salto a datos comerciales.

| ID | Prioridad | Evidencia y riesgo | Revisión y salida |
|---|---|---|---|
| DT-01 | Alta | S3 dejó límites, excepciones y selección manual sin cobertura permanente del reloj. | Resuelta localmente en [S6 T2](SPRINT-06.md) con Vitest y Playwright. |
| DT-02 | Alta | El YAML de partida compilaba y ejecutaba Playwright sin Vitest. | Paso añadido en S6 T2 para PR y merge_group. Ejecución remota por confirmar. |
| DT-03 | Alta | Los ensayos del visor de S4 fueron temporales. | Resuelta en T3 con 16 ejecuciones de galería. |
| DT-04 | Media | S4 registró 28 observaciones de diseño. | Revisadas y clasificadas en [T4](SPRINT-06.md). El informe automático histórico sigue abierto. |
| DT-05 | Alta | CLS medido puntualmente en S4. | T5 añadió controles permanentes para carta y galería a cuatro anchos. |
| DT-06 | Media | Las pruebas locales simulan tamaños, no teléfonos físicos ni lectores de pantalla. | T4 y T7 cubrieron Chromium emulado. Probar en equipos físicos y con lector real antes de S12. |
| DT-07 | Media | Dependencia del número de controles en Inicio y conversión duplicada de hora. | Resuelta en T5 con tabulación inversa y una única conversión. |
| DT-08 | Alta | La carta aún utiliza datos de muestra. | [Contrato de lectura](API-CONTRACTS.md) definido en T6. Integración y retirada de muestras en S9–S10. |
| DT-09 | Alta | Solo existe /api/health. | [Modelo](MODELO-DATOS.md) y [pruebas previstas](ARQUITECTURA.md) documentados en T6. Implementación y verificación desde S7. |
| DT-10 | Media | El YAML define las comprobaciones. No se ha verificado el bloqueo de un PR fallido. | T8 verificó el flujo local. Comprobar CI y protección de main en el próximo PR. |
