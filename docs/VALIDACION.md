# Revisión de la muestra del Sprint 1

El alcance es el montaje estático de React. El [sistema editorial](DESIGN.md) explica las decisiones. PASS indica conformidad dentro de este alcance. La validación de la web comercial corresponde a entregas posteriores.

## Antislop · Requisitos básicos

- R-02 PASS. Texto breve sin rayas largas.
- R-03 PASS. El ancho de documento coincide con 320, 390, 768, 820, 1024 y 1440 px en Chrome.
- R-17 PASS. La vista carece de estadísticas.
- R-18 PASS. Se omitieron testimonios.
- R-23 PASS. Nombre en texto provisional sin logotipo ni activos inventados.
- R-24 PASS. Cero enlaces sin destino.
- R-25 PASS. Contraste mínimo calculado de 5,33 a 1 en reposo.
- R-26 PASS. El DOM contiene cero controles.
- R-27 N/A. La muestra no consume datos.
- R-28 N/A. Sin preguntas frecuentes.
- R-32 PASS. Tab mostró un contorno de 3 px en un botón temporal de prueba, retirado del DOM.
- R-33 PASS. Estilos escritos directamente en los archivos fuente.
- R-34 N/A. Tema claro fijo.
- R-35 PASS. Build ejecutado y consola final sin errores. Recorrido de clics vacío por ausencia de controles.
- R-36 PASS. Sin afirmaciones de cumplimiento o rendimiento.
- R-37 PASS. Dirección editorial declarada antes de maquetar.
- R-38 PASS. Nombre y categoría del encargo, pie provisional explícito.
- R-39 PASS. Español, título, header, main, h1 único, footer y zoom libre. Sin destinos para nav. Chrome confirmó animación desactivada con reduce.
- R-40 PASS. Sin medios ni scripts de terceros. Las fuentes viajan en el build. Sin medición de Core Web Vitals.

## Técnicas visuales

- R-01 PASS. Fondo plano marfil.
- R-04 N/A. Sin iconos.
- R-06 PASS. Nunito local de formas suaves, cuerpo base de 1 rem.
- R-07 PASS. Los dos filetes separan cabecera y pie.
- R-08 N/A. Sin flechas.
- R-09 N/A. Sin insignias.
- R-10 N/A. Sin transparencias de cristal.
- R-12 N/A. Sin sombras.
- R-13 N/A. Sin resplandores.
- R-14 N/A. Sin tarjetas.
- R-19 PASS. Solo el nombre aparece por opacidad durante 200 ms.
- R-22 N/A. Sin ilustraciones.

## Identidad

- PASS. ENERGY 2 / RHYTHM 2 / MOTION 1 en DESIGN.md.
- PASS. Título grande, composición de tres alturas y una entrada breve.
- PASS. El nombre ocupa el centro de la muestra.
- PASS. Márgenes iguales y espacio central flexible.
- PASS. Love concentra el acento tomate.
- PASS. Cursiva compartida por Love y la nota provisional.
- PASS. Dirección de cafetería definida antes del código.

## Calidad, textos y comentarios

- C-1 PASS. Motivos de color, tipo y composición en DESIGN.md.
- C-2 N/A. Ningún control publicado.
- C-3 PASS. Solo identidad, categoría y aviso provisional.
- C-4 PASS. Seis anchos y dos preferencias de movimiento.
- C-5 PASS. El texto comercial procede del encargo.
- R-05 PASS. Una muestra de letra sin secciones de relleno.
- R-11 N/A. Sin elementos redondeados.
- R-15 N/A. Sin llamadas a la acción.
- R-16 PASS. Se revisó el texto visible sin promesas publicitarias.
- R-20 PASS. El remate cursivo distingue Love dentro del nombre unido.
- R-21 PASS. El tema claro conserva el aspecto de carta impresa.
- R-29 PASS. Papel, tinta y un acento.
- R-30 PASS. Composición propia sin copiar otro sitio.
- R-31 PASS. Razones en DESIGN.md y en esta revisión.

La revisión de copy se hizo sobre el texto de App.tsx. El HTML de Vite por sí solo no incluye el contenido renderizado. JSDoc y XML explican la independencia de datos y servicios en una línea por función, sin comentarios decorativos.
