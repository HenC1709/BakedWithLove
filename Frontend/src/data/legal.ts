/** Textos de demostración. Daniel y su asesor deben revisar cada documento antes de publicarlo. */
export const legalDocuments = [
  {
    slug: 'privacidad',
    title: 'Política de Privacidad',
    sections: [
      ['Quién gestiona el sitio', 'BakedWithLove prepara esta web para presentar su carta y su historia. La identificación legal definitiva del responsable y el canal para solicitudes de privacidad están pendientes de confirmación.'],
      ['Qué información utiliza la demo', 'Puedes consultar la carta sin crear una cuenta ni rellenar formularios. El navegador calcula la franja de servicio según la hora de Colombia. La selección de productos y los filtros de la galería se mantienen en memoria durante la visita.'],
      ['Alojamiento y registros', 'Antes de publicar la web debemos confirmar qué datos técnicos registra el alojamiento, quién puede consultarlos y durante cuánto tiempo se conservan.'],
      ['Consultas sobre tus datos', 'Puedes solicitar conocer, actualizar y rectificar tus datos personales. El procedimiento y el canal de atención se incluirán tras la revisión profesional. Los datos provisionales de la demo no sirven para enviar solicitudes.'],
    ],
  },
  {
    slug: 'cookies',
    title: 'Política de Cookies',
    sections: [
      ['Configuración actual', 'La demo no tiene servicios de publicidad ni de estadísticas. Las fotos y las fuentes se sirven desde la propia web. Mientras no haya servicios opcionales, el sitio no muestra el aviso ni guarda preferencias de consentimiento.'],
      ['Si habilitamos servicios opcionales', 'El aviso mostrará sus nombres y finalidades. Podrás aceptar o rechazar y seguir consultando la web. Solo se activarán con tu aceptación.'],
      ['Dónde se guarda la decisión', 'El navegador utiliza almacenamiento local (localStorage), distinto de las cookies. Guarda tu elección junto con la lista de servicios y finalidades. Se conserva entre visitas en ese navegador hasta que la cambies o borres los datos del sitio. Si cambia la lista, volveremos a preguntar.'],
      ['Cómo cambiarla', 'Cuando haya servicios opcionales, abre Configurar cookies en el pie para cambiar tu decisión o retirar el permiso. Si el navegador impide guardar la elección, esos servicios permanecerán desactivados durante la visita.'],
    ],
  },
  {
    slug: 'terminos',
    title: 'Términos y Condiciones',
    sections: [
      ['Uso de esta demostración', 'Esta versión sirve para consultar la carta, la galería y la historia de BakedWithLove. No permite hacer pedidos, reservar mesas ni efectuar pagos.'],
      ['Carta e imágenes', 'Las fotografías, los precios y la disponibilidad de muestra son ilustrativos. La carta definitiva está pendiente de aprobación. Los horarios corresponden a la hora de Colombia.'],
      ['Información alimentaria', 'La información de ingredientes y alérgenos está pendiente de revisión por el establecimiento. La ausencia de una advertencia en la demo no confirma que el producto esté libre de alérgenos.'],
      ['Ubicación y contacto', 'La dirección y los canales de contacto están pendientes de confirmación. La ubicación provisional no sirve para obtener indicaciones de llegada.'],
    ],
  },
] as const
