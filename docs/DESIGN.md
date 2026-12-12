# Café-restaurante · Sistema visual

Paleta chalk-tomato y Nunito. El fondo claro recuerda al papel de una carta y el rojo tomate destaca la palabra Love. El nombre en texto sustituye al logotipo hasta recibir material aprobado.

Inicio presenta la oferta de mañana, mediodía y tarde. La segunda línea del título retoma la cursiva de Love para destacar el paso de la mañana a la tarde. Dos filetes separan la presentación de la navegación y el pie. El párrafo se limita a 48ch para facilitar la lectura. No se publican precios, fotografías ni horarios supuestos.

La marca y Nuestra carta comparten la cabecera. Café-restaurante identifica la presentación. El pie permite que el enlace salte de línea cuando falta espacio. Las anclas conservan el foco visible y el salto al contenido aparece al recibirlo.

## Criterios

- ENERGY 2 / RHYTHM 2 / MOTION 1. Un título dominante, bordes iguales, espacio amplio entre líneas de información y una única entrada de 200 ms por opacidad. Con movimiento reducido el texto aparece directamente.
- Fondo fijo claro #f8f5ef. Contrastes calculados por luminancia relativa sobre ese fondo para tinta #1f1b18 (15,71 a 1) y acento #b8381f (5,33 a 1). Usar el acento también para el foco de 3 px.
- Nunito local por sus curvas suaves. Cuerpo de 1 rem con interlínea 1,5, título fluido y cursiva para diferenciar el cierre del nombre. Márgenes fluidos desde 1 rem y ancho máximo de 75 rem para mantener los ejes de lectura.
- Los controles futuros tendrán al menos 44 px por lado y 8 px de separación. Para las fotos se fijará la misma proporción en el contenedor, el skeleton y el medio final antes de iniciar la carga.

## Procedencia

ui-ux-pro-max sugirió tonos cálidos en la segunda consulta (cafe bakery), contraste AA, foco y semántica nativa en React. Descartamos su embudo de conversión porque el objetivo es consultar la carta. design-taste-frontend aportó la primera paleta y familia para place/cafe, el fondo plano y los márgenes simétricos. La muestra prescinde del kit visual, sus scripts y fotos por el alcance del Sprint 1. El color y la familia quedan sujetos a revisión de marca.

## Carta del Sprint 3

Las tres capturas proporcionadas guían el título, el selector horizontal, las divisiones finas y las cajas 4:3. Se mantiene ENERGY 2 / RHYTHM 2 / MOTION 1. Los colores principales del Sprint 1 se conservan. Se añadieron neutros para bordes, texto secundario y fotografías pendientes.

- El servicio se comunica con texto, la selección con relleno tomate y mayor peso, y el foco con un contorno. Seguir horario devuelve el control al reloj.
- El selector conserva cuatro columnas y objetivos de al menos 46 px de alto. La cuadrícula pasa de una a dos columnas desde 38rem y a tres desde 64rem. El límite es 1200 px. El espacio entre fichas separa productos sin añadir sombras.
- La entrada de los resultados y las fotos dura 200 ms. Con movimiento reducido se omite la entrada y las transiciones duran 0 ms. La imagen de sustitución se superpone a la misma caja que el marcador.
- La demo indica que los precios y categorías son provisionales. Se conserva el nombre visible en lugar de simular texto desconocido. El contador de grupo refleja los productos del filtro.
