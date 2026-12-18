export let spanish = localStorage.getItem("language") === "es";
document.documentElement.lang = spanish ? "es" : "en";
export const tr = (en: string, es: string) => (spanish ? es : en);
export function Language() {
  return (
    <select
      className="language"
      aria-label={tr("Language", "Idioma")}
      value={document.documentElement.lang}
      onChange={(e) => {
        localStorage.setItem("language", e.target.value);
        spanish = e.target.value === "es";
        document.documentElement.lang = e.target.value;
        window.dispatchEvent(new Event("languagechange"));
      }}
    >
      <option value="en">EN</option>
      <option value="es">ES</option>
    </select>
  );
}
export function types(): Record<string, string> {
  return {
    "order.created": tr("Orders / New order", "Pedidos / Nuevo pedido"),
    "order.cancelled": tr("Orders / Cancellation", "Pedidos / Cancelación"),
    "invoice.requested": tr(
      "Billing / Invoice request",
      "Facturación / Solicitud de factura",
    ),
    "inventory.updated": tr(
      "Inventory / Stock update",
      "Inventario / Actualización de stock",
    ),
    "shipment.requested": tr(
      "Logistics / Shipment request",
      "Logística / Solicitud de envío",
    ),
  };
}
export function TypeOptions() {
  return Object.entries(types()).map(([value, name]) => (
    <option key={value} value={value}>
      {name} ({value})
    </option>
  ));
}
const translations: Record<string, string> = {
  Overview: "Resumen",
  Events: "Eventos",
  Integrations: "Integraciones",
  Queues: "Colas",
  "Dead Letter": "Entregas fallidas",
  Sandbox: "Simulador",
  "Audit Logs": "Auditoría",
  Settings: "Configuración",
  "Event detail": "Detalle del evento",
  "Not found": "No encontrado",
  "Operations console": "Consola de operaciones",
  "Toggle navigation": "Alternar navegación",
  Logout: "Cerrar sesión",
  Account: "Cuenta",
  "Event ID": "ID del evento",
  "Event type": "Tipo de evento",
  Source: "Origen",
  Priority: "Prioridad",
  Status: "Estado",
  Received: "Recibido",
  Completed: "Completado",
  Pending: "Pendiente",
  Retrying: "En reintento",
  Processing: "Procesando",
  "Dead letter": "Fallido",
  Enabled: "Habilitado",
  Paused: "En pausa",
  Active: "Activo",
  Duplicates: "Duplicados",
  "Events received": "Eventos recibidos",
  "No events": "Sin eventos",
  "In progress": "En curso",
  "Review failed deliveries": "Revisar entregas fallidas",
  Throughput: "Flujo de eventos",
  "Event status": "Estado de los eventos",
  "Recent events": "Eventos recientes",
  "View all": "Ver todos",
  "Run simulation": "Ejecutar simulación",
  "All events": "Todos los eventos",
  "All priorities": "Todas las prioridades",
  "Search events": "Buscar eventos",
  "Search event ID, type or correlation": "Buscar ID, tipo o correlación",
  "Reprocess page": "Reprocesar página",
  Previous: "Anterior",
  Next: "Siguiente",
  "Unable to load data. Retrying…":
    "No se pudieron cargar los datos. Reintentando…",
  "Loading…": "Cargando…",
  "No records found.": "No se encontraron registros.",
  "Confirm this operation in NeivoFlow.":
    "Confirma esta operación en NeivoFlow.",
  Confirm: "Confirmar",
  "Operation failed": "Error en la operación",
  Destination: "Destino",
  Attempts: "Intentos",
  Replay: "Reenvío",
  Reprocess: "Reprocesar",
  "Delivery attempts": "Intentos de entrega",
  Time: "Hora",
  Duration: "Duración",
  "Event payload": "Contenido del evento",
  Accepted: "Aceptados",
  Rejected: "Rechazados",
  Elapsed: "Tiempo transcurrido",
  "P50 latency": "Latencia P50",
  "P95 latency": "Latencia P95",
  "P99 latency": "Latencia P99",
  "Events / s": "Eventos / s",
  "Average latency": "Latencia media",
  Requests: "Solicitudes",
  Operations: "Operaciones",
  "Latest 100 events": "Últimos 100 eventos",
  "Run events": "Eventos de la simulación",
  "Generation stopped": "Generación detenida",
  "Stop generating events? Accepted events will continue processing.":
    "¿Detener la generación? Los eventos aceptados se seguirán procesando.",
  "Stop generation": "Detener generación",
  Scenario: "Escenario",
  "Events per second": "Eventos por segundo",
  "Event count": "Cantidad de eventos",
  "Start simulation": "Iniciar simulación",
  "Simulation history": "Historial de simulaciones",
  Started: "Inicio",
  "Broker and outbox": "Colas y bandeja de salida",
  "Recent activity": "Actividad reciente",
  "Console sign-in": "Acceso a la consola",
  Username: "Usuario",
  Password: "Contraseña",
  "Sign in": "Iniciar sesión",
  "Try the console": "Prueba la consola",
  "Explore as guest": "Entrar como invitado",
  "20-minute session": "Sesión de 20 minutos",
  "Guest access lasts 20 minutes": "El acceso dura 20 minutos",
  "One order, three destinations.": "Un pedido, tres destinos.",
  "Route events to inventory, billing and logistics from a single request.":
    "Conecta inventario, facturación y logística con una sola solicitud.",
  "Every delivery in view.": "Cada entrega a la vista.",
  "Follow each event through the queue and inspect its delivery history.":
    "Sigue cada evento en la cola y revisa su historial de entregas.",
  "Recover missed deliveries.": "Recupera entregas fallidas.",
  "Retry only the steps that failed while preserving successful operations.":
    "Reintenta solo los pasos fallidos y conserva las operaciones exitosas.",
  "Edit integration": "Editar integración",
  "New integration": "Nueva integración",
  "Select at least one event type.": "Selecciona al menos un tipo de evento.",
  Name: "Nombre",
  Service: "Servicio",
  "Timeout (ms)": "Tiempo límite (ms)",
  "Subscribed events": "Eventos suscritos",
  "Save integration": "Guardar integración",
  Cancel: "Cancelar",
  "Connection successful": "Conexión correcta",
  "Deliveries will retry and may reach dead letter while paused.":
    "Durante la pausa se reintentarán las entregas y podrían terminar como fallidas.",
  "Future deliveries will resume.": "Se reanudarán las entregas futuras.",
  Pause: "Pausar",
  Enable: "Habilitar",
  "Unable to load integrations. Retrying…":
    "Error al cargar integraciones. Reintentando…",
  "Service destinations": "Servicios de destino",
  Edit: "Editar",
  "Test connection": "Probar conexión",
  "Access limit reached. Guest visits have a 24-hour cooldown.":
    "Límite de acceso alcanzado. Los invitados deben esperar 24 horas.",
  "The service is temporarily unavailable. Please try again shortly.":
    "Servicio no disponible. Inténtalo en unos minutos.",
  "Check your username and password.": "Revisa tu usuario y contraseña.",
  ready: "Listos",
  waiting: "En espera",
  published: "Publicados",
  handled: "Procesados",
  Unavailable: "No disponible",
  priority: "Prioridad",
  action: "Acción",
  at: "Fecha",
  depth: "En cola",
  high: "Alta",
  normal: "Normal",
  mixed: "Mixta",
};
export function translate(key: string) {
  return spanish
    ? Object.hasOwn(translations, key)
      ? translations[key]
      : key
    : key;
}
